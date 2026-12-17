using System;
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
        private readonly HashSet<int> _pillars = new HashSet<int>(); // block_reset 기둥 칸(지나갈 수 없다)
        private readonly int[] _resetCell; // 방 번호 -> 그 방의 block_reset 칸 키(없으면 -1)
        private readonly int[] _blockInitial; // 블록 번호 -> 파일에 적힌 초기 칸 키
        private readonly int[] _blockRoom; // 블록 번호 -> 방 번호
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
            _resetCell = new int[roomCount];
            for (int r = 0; r < roomCount; r++)
            {
                _resetCell[r] = -1;
            }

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
                if (e.Type == EntityType.BlockReset)
                {
                    _pillars.Add(key);
                    _resetCell[_allRoom[i]] = key;
                }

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
            _blockInitial = new int[_blockEntity.Length];
            _blockRoom = new int[_blockEntity.Length];
            for (int b = 0; b < _blockEntity.Length; b++)
            {
                EntityData be = _all[_blockEntity[b]];
                _blockRoom[b] = _allRoom[_blockEntity[b]];
                _blockInitial[b] = Key(_blockRoom[b], be.Pos.X, be.Pos.Y);
            }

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
                s[_blockStart + b] = _blockInitial[b];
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

        /// <summary>행동 하나(이동 4방향 또는 상호작용)를 적용한다. 불가능하거나 상태가 바뀌지 않으면 null.</summary>
        public int[] Apply(int[] s, PlayAction action)
        {
            if (action == PlayAction.Interact)
            {
                return TryInteract(s);
            }

            return action.IsMove() ? TryStep(s, action.ToDirection()) : null;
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
                    if (_pillars.Contains(nc))
                    {
                        continue; // block_reset 기둥은 완화 문제에서도 지나갈 수 없다.
                    }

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

        public int BlockInitialCell(int block) { return _blockInitial[block]; }

        public int BlockRoomIndex(int block) { return _blockRoom[block]; }

        /// <summary>지금 방의 block_reset 칸 키. 없으면 -1.</summary>
        public int ResetCellOf(int[] s) { return _resetCell[s[HRoom]]; }

        // --- 상호작용: block_reset (docs/specs/_archive/m4-1-play-ux.md §4.2) ---

        /// <summary>
        /// 접촉 판정: 플레이어가 같은 방의 block_reset 기둥과 상하좌우로 인접해 있는가(대각선은 아니다).
        /// 세션, 솔버, 화면 안내가 모두 이 함수 하나를 쓴다.
        /// </summary>
        public bool CanInteract(int[] s)
        {
            int rc = _resetCell[s[HRoom]];
            if (rc < 0)
            {
                return false;
            }

            return Math.Abs(XOf(rc) - s[HX]) + Math.Abs(YOf(rc) - s[HY]) == 1;
        }

        /// <summary>
        /// 상호작용(F). 접촉 중이 아니거나 바뀌는 것이 없으면(블록이 모두 초기 위치) null.
        /// 효과: 그 방의 모든 밀기 블록이 초기 칸으로 무조건 돌아간다(동시에). 플레이어는 움직이지 않는다.
        /// 검증을 통과한 던전에서는 기둥이 블록의 초기 칸과 인접할 수 없고 F는 기둥과 인접할 때만 되므로 플레이어가
        /// 돌아올 블록의 초기 칸에 서 있는 일이 없다. 검증을 거치지 않은 데이터에서 그런 경우가 오면 리셋하지 않는다(방어).
        /// 블록 말고 움직이는 오브젝트는 퍼즐 레이어에 없다(명세 docs/specs/_archive/m4-1-play-ux.md §4.2).
        /// </summary>
        public int[] TryInteract(int[] s)
        {
            if (!CanInteract(s))
            {
                return null;
            }

            int room = s[HRoom];
            int playerCell = Key(room, s[HX], s[HY]);
            var next = (int[])s.Clone();
            bool changed = false;
            for (int b = 0; b < _blockEntity.Length; b++)
            {
                if (_blockRoom[b] != room)
                {
                    continue;
                }

                if (_blockInitial[b] == playerCell)
                {
                    return null;
                }

                if (next[_blockStart + b] != _blockInitial[b])
                {
                    next[_blockStart + b] = _blockInitial[b];
                    changed = true;
                }
            }

            return changed ? next : null;
        }
        // --- 자유 이동용 조회 (docs/specs/_archive/combat-and-look.md §4.1). 상태를 바꾸지 않는다 ---

        /// <summary>한 칸 이동이 가능한가(TryStep과 같은 규칙, 상태는 그대로).</summary>
        public bool CanStep(int[] s, MoveDirection dir)
        {
            return TryStep(s, dir) != null;
        }

        /// <summary>
        /// 지금 상태에서 아무 효과 없이 몸이 겹쳐도 되는 칸인가: 바닥 타일이고 닫힌 문/스위치 문/폭탄벽/기둥/블록이 없다.
        /// 열쇠로 열 수 있는 문, 폭탄으로 부술 수 있는 벽은 여기서는 막힌 칸이다(옆 칸이면 CanStep으로 따로 본다).
        /// </summary>
        public bool IsOpenCell(int[] s, int room, int x, int y)
        {
            if (!IsFloor(room, x, y))
            {
                return false;
            }

            int cell = Key(room, x, y);
            if (_pillars.Contains(cell) || BlockAt(s, cell) >= 0)
            {
                return false;
            }

            int[] list;
            if (_cellEntities.TryGetValue(cell, out list))
            {
                foreach (int e in list)
                {
                    if (IsGone(s, e))
                    {
                        continue;
                    }

                    EntityType t = _types[e];
                    if (t == EntityType.DoorLocked || t == EntityType.DoorSwitch || t == EntityType.BombWall || t == EntityType.HookPoint)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>들어가면 링크가 발동하는 칸인가.</summary>
        public bool IsLinkTrigger(int room, int x, int y)
        {
            return x >= 0 && y >= 0 && x < 256 && y < 256 && _linkDest.ContainsKey(Key(room, x, y));
        }

        /// <summary>그 칸에 밀기 블록이 있는가.</summary>
        public bool HasBlockAt(int[] s, int room, int x, int y)
        {
            return x >= 0 && y >= 0 && x < 256 && y < 256 && BlockAt(s, Key(room, x, y)) >= 0;
        }

        public int RoomWidth(int room) { return _roomW[room]; }

        public int RoomHeight(int room) { return _roomH[room]; }

        /// <summary>상태의 정확한 사본 키(증명 압축이 같은 퍼즐 상태를 찾을 때 쓴다).</summary>
        public static string StateKey(int[] s)
        {
            var sb = new System.Text.StringBuilder(s.Length * 4);
            for (int i = 0; i < s.Length; i++)
            {
                sb.Append(s[i]).Append(',');
            }

            return sb.ToString();
        }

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
                            // 적은 링크 도착을 막지 않는다(docs/specs/_archive/combat-and-look.md §8-1): 걸어 들어갈 때처럼 처치한 것으로 본다.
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
                        case EntityType.BlockReset:
                            return false; // 기둥은 지나갈 수 없고 블록도 들어갈 수 없다.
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
                    // 적은 블록 밀기를 막지 않는다(docs/specs/_archive/combat-and-look.md §8-1). 블록이 올라가도 적은 그대로 남는다.
                    if (!IsGone(s, e) && _types[e] != EntityType.EnemyBasic && _types[e] != EntityType.Boss)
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
