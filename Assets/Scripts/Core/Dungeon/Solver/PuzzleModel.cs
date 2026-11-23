using System.Collections.Generic;

namespace DBV.Core.Dungeon.Solver
{
    /// <summary>
    /// 던전을 솔버용으로 컴파일한 퍼즐 모델과 이동 규칙의 단일 정의 (docs/specs/_archive/m2-solver.md §4).
    /// 상태는 int[] 한 개: [0]방 [1]x [2]y [3]소형 열쇠 [4]보스 열쇠 [5]폭탄, 이어서 블록 위치들, 마지막에 엔티티 해제 비트.
    /// 입력은 DungeonValidator를 통과한 데이터여야 한다.
    /// </summary>
    internal sealed class PuzzleModel
    {
        private const int HRoom = 0, HX = 1, HY = 2, HSmall = 3, HBoss = 4, HBomb = 5, Header = 6;
        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { -1, 0, 1, 0 };

        private enum Mode { Step, Arrival, Start }

        private readonly char[][][] _tiles; // [room][y][x]
        private readonly EntityType[] _types;
        private readonly int[][] _targets; // switch가 여는 door 엔티티 인덱스
        private readonly int[] _blockEntity; // 블록 번호 -> 엔티티 인덱스
        private readonly Dictionary<int, int[]> _cellEntities = new Dictionary<int, int[]>();
        private readonly HashSet<int> _special = new HashSet<int>(); // 블록이 못 들어가는 칸(링크 끝점, 시작, 목표)
        private readonly Dictionary<int, int> _linkDest = new Dictionary<int, int>();
        private readonly int[] _bosses;
        private readonly int _blockStart;
        private readonly int _goneStart;
        private readonly int _stateLength;
        private readonly int _startKey;
        private readonly int _goalKey;
        private readonly bool _goalIsBoss;
        private readonly int[] _roomW, _roomH;
        private readonly List<EntityData> _all = new List<EntityData>();
        private readonly List<int> _allRoom = new List<int>();

        public bool HasUnsupported { get; private set; }

        public static int Key(int room, int x, int y)
        {
            return (room * 256 + y) * 256 + x;
        }

        private static int RoomOf(int key) { return key / 65536; }
        private static int YOf(int key) { return (key / 256) % 256; }
        private static int XOf(int key) { return key % 256; }

        public PuzzleModel(DungeonData d)
        {
            int roomCount = d.Rooms.Count;
            var roomIndex = new Dictionary<string, int>();
            _tiles = new char[roomCount][][];
            _roomW = new int[roomCount];
            _roomH = new int[roomCount];
            for (int r = 0; r < roomCount; r++)
            {
                RoomData room = d.Rooms[r];
                roomIndex[room.Id] = r;
                _roomW[r] = room.Size.W;
                _roomH[r] = room.Size.H;
                _tiles[r] = new char[room.Size.H][];
                for (int y = 0; y < room.Size.H; y++)
                {
                    _tiles[r][y] = room.Tiles[y].ToCharArray();
                }

                foreach (EntityData e in room.Entities)
                {
                    _all.Add(e);
                    _allRoom.Add(r);
                }
            }

            int n = _all.Count;
            _types = new EntityType[n];
            _targets = new int[n][];
            var idIndex = new Dictionary<string, int>();
            var blocks = new List<int>();
            var bosses = new List<int>();
            var perCell = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                EntityData e = _all[i];
                idIndex[e.Id] = i;
                _types[i] = e.Type;
                if (e.Type == EntityType.HookPoint)
                {
                    HasUnsupported = true;
                }

                if (e.Type == EntityType.PushBlock)
                {
                    blocks.Add(i);
                    continue;
                }

                int key = Key(_allRoom[i], e.Pos.X, e.Pos.Y);
                List<int> list;
                if (!perCell.TryGetValue(key, out list))
                {
                    list = new List<int>();
                    perCell[key] = list;
                }

                list.Add(i);
                if (e.Type == EntityType.Boss)
                {
                    bosses.Add(i);
                }
            }

            foreach (KeyValuePair<int, List<int>> kv in perCell)
            {
                _cellEntities[kv.Key] = kv.Value.ToArray();
            }

            for (int i = 0; i < n; i++)
            {
                if (_all[i].Type == EntityType.Switch && _all[i].Params != null && _all[i].Params.Targets != null)
                {
                    var t = new List<int>();
                    foreach (string id in _all[i].Params.Targets)
                    {
                        int idx;
                        if (idIndex.TryGetValue(id, out idx))
                        {
                            t.Add(idx);
                        }
                    }

                    _targets[i] = t.ToArray();
                }
            }

            _blockEntity = blocks.ToArray();
            _bosses = bosses.ToArray();

            // 링크: 한 칸이 여러 링크의 끝점이면 links 순서의 첫 링크가 발동한다.
            foreach (LinkData l in d.Links)
            {
                int a = Key(roomIndex[l.From.Room], l.From.Pos.X, l.From.Pos.Y);
                int b = Key(roomIndex[l.To.Room], l.To.Pos.X, l.To.Pos.Y);
                _special.Add(a);
                _special.Add(b);
                if (!_linkDest.ContainsKey(a))
                {
                    _linkDest[a] = b;
                }

                if (!l.OneWay && !_linkDest.ContainsKey(b))
                {
                    _linkDest[b] = a;
                }
            }

            _startKey = Key(roomIndex[d.Start.Room], d.Start.Pos.X, d.Start.Pos.Y);
            _goalKey = Key(roomIndex[d.Goal.Room], d.Goal.Pos.X, d.Goal.Pos.Y);
            _goalIsBoss = d.Goal.Type == GoalType.Boss;
            _special.Add(_startKey);
            _special.Add(_goalKey);

            _blockStart = Header;
            _goneStart = Header + _blockEntity.Length;
            _stateLength = _goneStart + (n + 31) / 32;
        }

        public int[] Initial()
        {
            var s = new int[_stateLength];
            s[HRoom] = RoomOf(_startKey);
            s[HY] = YOf(_startKey);
            s[HX] = XOf(_startKey);
            for (int b = 0; b < _blockEntity.Length; b++)
            {
                EntityData e = _all[_blockEntity[b]];
                s[_blockStart + b] = Key(_allRoom[_blockEntity[b]], e.Pos.X, e.Pos.Y);
            }

            Enter(s, _startKey, 0, 0, Mode.Start);
            return s;
        }

        public bool IsGoal(int[] s)
        {
            if (Key(s[HRoom], s[HX], s[HY]) != _goalKey)
            {
                return false;
            }

            if (_goalIsBoss)
            {
                foreach (int b in _bosses)
                {
                    if (!IsGone(s, b))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>한 번의 이동. 불가능하면 null.</summary>
        public int[] TryStep(int[] s, MoveDirection dir)
        {
            int room = s[HRoom];
            int nx = s[HX] + Dx[(int)dir];
            int ny = s[HY] + Dy[(int)dir];
            if (!IsFloor(room, nx, ny))
            {
                return null;
            }

            var next = (int[])s.Clone();
            int cell = Key(room, nx, ny);
            if (!Enter(next, cell, Dx[(int)dir], Dy[(int)dir], Mode.Step))
            {
                return null;
            }

            int dest;
            if (_linkDest.TryGetValue(cell, out dest))
            {
                // 도착 칸이 막혀 있으면(벽, 구덩이, 미해제 문, 블록, 적 등) 이동 불가. 줍기/스위치 효과는 적용된다.
                if (!IsFloor(RoomOf(dest), XOf(dest), YOf(dest)) || !Enter(next, dest, 0, 0, Mode.Arrival))
                {
                    return null;
                }

                cell = dest;
            }

            next[HRoom] = RoomOf(cell);
            next[HY] = YOf(cell);
            next[HX] = XOf(cell);
            return next;
        }

        /// <summary>문/블록/부서지는 벽/적을 모두 바닥으로 본 완화 문제에서 목표에 닿을 수 있는가.</summary>
        public bool RelaxedGoalReachable()
        {
            var seen = new HashSet<int> { _startKey };
            var stack = new Stack<int>();
            stack.Push(_startKey);
            while (stack.Count > 0)
            {
                int c = stack.Pop();
                if (c == _goalKey)
                {
                    return true;
                }

                for (int d = 0; d < 4; d++)
                {
                    int room = RoomOf(c);
                    int nx = XOf(c) + Dx[d], ny = YOf(c) + Dy[d];
                    if (!IsFloor(room, nx, ny))
                    {
                        continue;
                    }

                    int nc = Key(room, nx, ny);
                    int dest;
                    if (_linkDest.TryGetValue(nc, out dest))
                    {
                        // 링크 칸은 머무르지 않고 반대편으로 넘어간다. 도착 칸이 바닥이어야 한다.
                        if (!IsFloor(RoomOf(dest), XOf(dest), YOf(dest)))
                        {
                            continue;
                        }

                        nc = dest;
                    }

                    if (seen.Add(nc))
                    {
                        stack.Push(nc);
                    }
                }
            }

            return false;
        }

        // --- 읽기 전용 접근자 (플레이 세션용, 규칙은 위의 한 곳에만 있다) ---

        public int EntityCount { get { return _all.Count; } }

        public int BlockCount { get { return _blockEntity.Length; } }

        public EntityData EntityAt(int index) { return _all[index]; }

        public int EntityRoom(int index) { return _allRoom[index]; }

        public int BlockEntityIndex(int block) { return _blockEntity[block]; }

        public int RoomIndexOf(int[] s) { return s[HRoom]; }

        public int XOfState(int[] s) { return s[HX]; }

        public int YOfState(int[] s) { return s[HY]; }

        public int SmallKeysOf(int[] s) { return s[HSmall]; }

        public bool HasBossKeyIn(int[] s) { return s[HBoss] != 0; }

        public bool HasBombIn(int[] s) { return s[HBomb] != 0; }

        public bool IsEntityGone(int[] s, int entity) { return IsGone(s, entity); }

        public int BlockCell(int[] s, int block) { return s[_blockStart + block]; }

        public static int CellRoom(int cell) { return RoomOf(cell); }

        public static int CellX(int cell) { return XOf(cell); }

        public static int CellY(int cell) { return YOf(cell); }

        private bool IsFloor(int room, int x, int y)
        {
            return x >= 0 && y >= 0 && x < _roomW[room] && y < _roomH[room] && _tiles[room][y][x] == TileLegend.Floor;
        }

        private bool IsGone(int[] s, int e)
        {
            return (s[_goneStart + (e >> 5)] & (1 << (e & 31))) != 0;
        }

        private void SetGone(int[] s, int e)
        {
            s[_goneStart + (e >> 5)] |= 1 << (e & 31);
        }

        private int BlockAt(int[] s, int cell)
        {
            for (int b = 0; b < _blockEntity.Length; b++)
            {
                if (s[_blockStart + b] == cell)
                {
                    return b;
                }
            }

            return -1;
        }

        /// <summary>칸에 들어갈 때의 효과와 막힘 판정. 막히면 false(s는 버려야 한다).</summary>
        private bool Enter(int[] s, int cell, int dx, int dy, Mode mode)
        {
            int[] list;
            if (_cellEntities.TryGetValue(cell, out list))
            {
                foreach (int e in list)
                {
                    if (IsGone(s, e))
                    {
                        continue;
                    }

                    switch (_types[e])
                    {
                        case EntityType.KeySmall:
                            s[HSmall]++;
                            SetGone(s, e);
                            break;
                        case EntityType.KeyBoss:
                            s[HBoss] = 1;
                            SetGone(s, e);
                            break;
                        case EntityType.ItemBomb:
                            s[HBomb] = 1;
                            SetGone(s, e);
                            break;
                        case EntityType.Switch:
                            SetGone(s, e);
                            if (_targets[e] != null)
                            {
                                foreach (int t in _targets[e])
                                {
                                    SetGone(s, t);
                                }
                            }

                            break;
                        case EntityType.EnemyBasic:
                        case EntityType.Boss:
                            if (mode == Mode.Arrival)
                            {
                                return false;
                            }

                            SetGone(s, e);
                            break;
                        case EntityType.DoorLocked:
                            if (mode == Mode.Start)
                            {
                                break;
                            }

                            if (mode == Mode.Arrival || !TryUnlock(s, e))
                            {
                                return false;
                            }

                            break;
                        case EntityType.BombWall:
                            if (mode == Mode.Start)
                            {
                                break;
                            }

                            if (mode == Mode.Arrival || s[HBomb] == 0)
                            {
                                return false;
                            }

                            SetGone(s, e);
                            break;
                        case EntityType.DoorSwitch:
                            if (mode != Mode.Start)
                            {
                                return false;
                            }

                            break;
                        default:
                            return false; // 미지원 엔티티
                    }
                }
            }

            if (mode == Mode.Start)
            {
                return true;
            }

            int block = BlockAt(s, cell);
            if (block < 0)
            {
                return true;
            }

            if (mode == Mode.Arrival)
            {
                return false;
            }

            int room = RoomOf(cell);
            int tx = XOf(cell) + dx, ty = YOf(cell) + dy;
            if (!IsFloor(room, tx, ty))
            {
                return false;
            }

            int target = Key(room, tx, ty);
            if (_special.Contains(target) || BlockAt(s, target) >= 0)
            {
                return false;
            }

            if (_cellEntities.TryGetValue(target, out list))
            {
                foreach (int e in list)
                {
                    if (!IsGone(s, e))
                    {
                        return false;
                    }
                }
            }

            s[_blockStart + block] = target;
            return true;
        }

        private bool TryUnlock(int[] s, int e)
        {
            string lockName = _all[e].Params != null ? _all[e].Params.Lock : null;
            if (lockName == LockNames.KeySmall)
            {
                if (s[HSmall] < 1)
                {
                    return false;
                }

                s[HSmall]--;
                SetGone(s, e);
                return true;
            }

            if (lockName == LockNames.KeyBoss)
            {
                if (s[HBoss] == 0)
                {
                    return false;
                }

                SetGone(s, e);
                return true;
            }

            return false;
        }
    }
}
