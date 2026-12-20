using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Solver
{
    /// <summary>
    /// 작은 무작위 던전에서 솔버를 독립 전수 탐색과 비교한다. 아래 규칙은 PuzzleModel을 쓰지 않고 명세
    /// (docs/specs/_archive/m2-solver.md §4, m4-1-play-ux.md §4.2, combat-and-look.md §8-1)를 따로 옮긴 것이다.
    /// 둘이 다르면 어느 쪽이 명세와 다른지 먼저 확인한다.
    /// </summary>
    public class SolverBruteForceTests
    {
        private const int Cases = 30000;
        private const ulong Seed = 20261220;

        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { -1, 0, 1, 0 };

        [Test]
        public void RandomSmallDungeons_SolverMatchesBruteForce()
        {
            var random = new SplitMixRandom(Seed);
            var options = new SolverOptions();
            var clock = new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var used = new Dictionary<string, int>();
            foreach (string name in new[] { "link", "push", "reset", "unlock", "bomb", "switch", "boss" }) used[name] = 0;
            int solvable = 0, deadlock = 0, unreachable = 0;

            for (int n = 0; n < Cases;)
            {
                DungeonData d = n % 3 == 2 ? RandomBlockRoom(random) : RandomDungeon(random);
                if (DungeonValidator.Validate(d).Count > 0) continue;
                string at = "seed " + Seed + " case " + n++;

                var brute = new Brute(d);
                List<PlayAction> expected = brute.ShortestPath();
                SolveResult actual = DungeonSolver.Solve(d, options, clock);

                if (expected == null)
                {
                    Assert.AreEqual(SolveStatus.Unsolvable, actual.Status, at + "\n" + Describe(d));
                    UnsolvableReason reason = brute.RelaxedReachable()
                        ? UnsolvableReason.PuzzleDeadlock
                        : UnsolvableReason.UnreachableGoal;
                    Assert.AreEqual(reason, actual.UnsolvableReason, at + "\n" + Describe(d));
                    if (reason == UnsolvableReason.PuzzleDeadlock) deadlock++;
                    else unreachable++;
                    continue;
                }

                solvable++;
                Assert.AreEqual(SolveStatus.Solvable, actual.Status, at + "\n" + Describe(d));
                Assert.AreEqual(expected.Count, actual.Path.Count, at + "\n" + Describe(d));
                Assert.IsTrue(brute.Replay(actual.Path), at + " solver path is not valid\n" + Describe(d));
                foreach (string name in brute.UsedBy(actual.Path)) used[name]++;
            }

            // 생성기가 한쪽으로 쏠리면 비교가 의미 없어지므로, 각 결과와 기믹이 실제로 나왔는지 본다.
            Assert.Greater(solvable, Cases / 10, "solvable");
            Assert.Greater(deadlock, 0, "deadlock");
            Assert.Greater(unreachable, Cases / 10, "unreachable");
            foreach (KeyValuePair<string, int> pair in used) Assert.Greater(pair.Value, 0, "never used: " + pair.Key);
        }

        // ---- 생성기 ----

        private static DungeonData RandomDungeon(IRandom random)
        {
            var d = new DungeonData
            {
                SchemaVersion = DungeonLimits.SupportedSchemaVersion,
                Id = "random",
                Name = "random",
                Author = new AuthorData { Id = "test", Name = "test" },
                Rooms = new List<RoomData>(),
                Links = new List<LinkData>()
            };

            int roomCount = random.NextInt(1, 4);
            var free = new List<List<GridPos>>(); // 방마다 아직 엔티티가 없는 바닥 칸
            for (int r = 0; r < roomCount; r++)
            {
                int w = random.NextInt(3, 7);
                int h = random.NextInt(1, 5);
                var tiles = new List<string>();
                var floor = new List<GridPos>();
                for (int y = 0; y < h; y++)
                {
                    var row = new char[w];
                    for (int x = 0; x < w; x++)
                    {
                        int roll = random.NextInt(0, 20);
                        row[x] = roll == 0 ? TileLegend.Pit : roll <= 2 ? TileLegend.Wall : TileLegend.Floor;
                        if (row[x] == TileLegend.Floor) floor.Add(new GridPos(x, y));
                    }

                    tiles.Add(new string(row));
                }

                if (floor.Count == 0) floor.Add(new GridPos(0, 0)); // 벽 위라 검증에서 걸러지거나 그대로 막힌다
                free.Add(floor);
                d.Rooms.Add(new RoomData { Id = "r" + r, Size = new GridSize(w, h), Tiles = tiles, Entities = new List<EntityData>() });
            }

            int startRoom = random.NextInt(0, roomCount);
            d.Start = new EndpointData { Room = "r" + startRoom, Pos = Pick(random, free[startRoom]) };
            int goalRoom = random.NextInt(0, roomCount);
            d.Goal = new GoalData
            {
                Room = "r" + goalRoom,
                Pos = Pick(random, free[goalRoom]),
                Type = random.NextInt(0, 4) == 0 ? GoalType.Boss : GoalType.Exit
            };

            int linkCount = roomCount == 1 ? random.NextInt(0, 2) : random.NextInt(1, 4);
            for (int i = 0; i < linkCount; i++)
            {
                int a = random.NextInt(0, roomCount);
                int b = random.NextInt(0, roomCount);
                d.Links.Add(new LinkData
                {
                    From = new EndpointData { Room = "r" + a, Pos = Pick(random, free[a]) },
                    To = new EndpointData { Room = "r" + b, Pos = Pick(random, free[b]) },
                    OneWay = random.NextInt(0, 3) == 0
                });
            }

            var switchDoors = new List<string>();
            var switches = new List<EntityData>();
            EntityType[] types =
            {
                EntityType.KeySmall, EntityType.KeySmall, EntityType.KeyBoss, EntityType.DoorLocked, EntityType.DoorLocked,
                EntityType.Switch, EntityType.DoorSwitch, EntityType.PushBlock, EntityType.PushBlock, EntityType.PushBlock,
                EntityType.BlockReset, EntityType.ItemBomb, EntityType.BombWall, EntityType.EnemyBasic, EntityType.Boss
            };
            int entityCount = random.NextInt(1, 9);
            for (int i = 0; i < entityCount; i++)
            {
                int r = random.NextInt(0, roomCount);
                if (free[r].Count == 0) continue;
                int slot = random.NextInt(0, free[r].Count);
                var e = new EntityData { Id = "e" + i, Type = types[random.NextInt(0, types.Length)], Pos = free[r][slot] };
                free[r].RemoveAt(slot);
                if (e.Type == EntityType.DoorLocked)
                {
                    e.Params = new EntityParams { Lock = random.NextInt(0, 3) == 0 ? LockNames.KeyBoss : LockNames.KeySmall };
                }

                if (e.Type == EntityType.Switch) switches.Add(e);
                if (e.Type == EntityType.DoorSwitch) switchDoors.Add(e.Id);
                d.Rooms[r].Entities.Add(e);
            }

            foreach (EntityData s in switches)
            {
                var targets = new List<string>();
                if (switchDoors.Count > 0) targets.Add(switchDoors[random.NextInt(0, switchDoors.Count)]);
                s.Params = new EntityParams { Targets = targets };
            }

            return d;
        }

        /// <summary>블록 리셋이 필요한 경우가 나오도록, 방 하나에 블록과 리셋 기둥만 둔다.</summary>
        private static DungeonData RandomBlockRoom(IRandom random)
        {
            int w = random.NextInt(4, 7);
            int h = random.NextInt(2, 5);
            var tiles = new List<string>();
            var free = new List<GridPos>();
            for (int y = 0; y < h; y++)
            {
                var row = new char[w];
                for (int x = 0; x < w; x++)
                {
                    row[x] = random.NextInt(0, 5) == 0 ? TileLegend.Wall : TileLegend.Floor;
                    if (row[x] == TileLegend.Floor) free.Add(new GridPos(x, y));
                }

                tiles.Add(new string(row));
            }

            var entities = new List<EntityData>();
            var room = new RoomData { Id = "r0", Size = new GridSize(w, h), Tiles = tiles, Entities = entities };
            GridPos start = Take(random, free);
            GridPos goal = Take(random, free);
            entities.Add(new EntityData { Id = "reset", Type = EntityType.BlockReset, Pos = Take(random, free) });
            int blocks = random.NextInt(1, 5);
            for (int i = 0; i < blocks; i++)
            {
                entities.Add(new EntityData { Id = "b" + i, Type = EntityType.PushBlock, Pos = Take(random, free) });
            }

            return new DungeonData
            {
                SchemaVersion = DungeonLimits.SupportedSchemaVersion,
                Id = "random",
                Name = "random",
                Author = new AuthorData { Id = "test", Name = "test" },
                Rooms = new List<RoomData> { room },
                Links = new List<LinkData>(),
                Start = new EndpointData { Room = "r0", Pos = start },
                Goal = new GoalData { Room = "r0", Pos = goal, Type = GoalType.Exit }
            };
        }

        private static GridPos Take(IRandom random, List<GridPos> cells)
        {
            if (cells.Count == 0) return new GridPos(0, 0); // 겹치면 검증에서 걸러진다
            int i = random.NextInt(0, cells.Count);
            GridPos p = cells[i];
            cells.RemoveAt(i);
            return p;
        }

        private static GridPos Pick(IRandom random, List<GridPos> cells)
        {
            return cells.Count == 0 ? new GridPos(0, 0) : cells[random.NextInt(0, cells.Count)];
        }

        private static string Describe(DungeonData d)
        {
            return DungeonWriter.Write(d);
        }

        // ---- 독립 전수 탐색 ----

        private struct Cell : IEquatable<Cell>
        {
            public string Room;
            public int X;
            public int Y;

            public Cell(string room, GridPos p) : this(room, p.X, p.Y) { }

            public Cell(string room, int x, int y)
            {
                Room = room;
                X = x;
                Y = y;
            }

            public bool Equals(Cell o) { return Room == o.Room && X == o.X && Y == o.Y; }
            public override bool Equals(object o) { return o is Cell && Equals((Cell)o); }
            public override int GetHashCode() { return ((Room.GetHashCode() * 31) + X) * 31 + Y; }
            public override string ToString() { return Room + ":" + X + "," + Y; }
        }

        private sealed class World
        {
            public Cell Player;
            public int SmallKeys;
            public bool BossKey;
            public bool Bomb;
            public SortedSet<string> Gone = new SortedSet<string>(StringComparer.Ordinal); // 주운 것, 연 문, 부순 벽, 처치한 적, 누른 스위치
            public SortedDictionary<string, Cell> Blocks = new SortedDictionary<string, Cell>(StringComparer.Ordinal);

            public World Copy()
            {
                return new World
                {
                    Player = Player,
                    SmallKeys = SmallKeys,
                    BossKey = BossKey,
                    Bomb = Bomb,
                    Gone = new SortedSet<string>(Gone, StringComparer.Ordinal),
                    Blocks = new SortedDictionary<string, Cell>(Blocks, StringComparer.Ordinal)
                };
            }

            public string Key()
            {
                return Player + "|" + SmallKeys + BossKey + Bomb + "|" + string.Join(";", Gone) + "|" + string.Join(";", Blocks.Values);
            }
        }

        private sealed class Brute
        {
            private readonly DungeonData _d;
            private readonly Dictionary<string, RoomData> _rooms = new Dictionary<string, RoomData>();
            private readonly Dictionary<Cell, EntityData> _fixed = new Dictionary<Cell, EntityData>(); // 블록 이외
            private readonly Dictionary<string, Cell> _blockHome = new Dictionary<string, Cell>();
            private readonly Cell _start;
            private readonly Cell _goal;

            public Brute(DungeonData d)
            {
                _d = d;
                foreach (RoomData room in d.Rooms)
                {
                    _rooms[room.Id] = room;
                    foreach (EntityData e in room.Entities)
                    {
                        if (e.Type == EntityType.PushBlock) _blockHome[e.Id] = new Cell(room.Id, e.Pos);
                        else _fixed[new Cell(room.Id, e.Pos)] = e;
                    }
                }

                _start = new Cell(d.Start.Room, d.Start.Pos);
                _goal = new Cell(d.Goal.Room, d.Goal.Pos);
            }

            private World Initial()
            {
                var w = new World { Player = _start };
                foreach (KeyValuePair<string, Cell> b in _blockHome) w.Blocks[b.Key] = b.Value;
                EntityData e;
                if (_fixed.TryGetValue(_start, out e)) Touch(w, e, null);
                return w;
            }

            /// <summary>상태 수는 작은 던전이라 유한하고 작다. 너비 우선으로 처음 닿는 목표가 최단이다.</summary>
            public List<PlayAction> ShortestPath()
            {
                var first = Initial();
                var queue = new Queue<KeyValuePair<World, List<PlayAction>>>();
                var seen = new HashSet<string> { first.Key() };
                queue.Enqueue(new KeyValuePair<World, List<PlayAction>>(first, new List<PlayAction>()));
                while (queue.Count > 0)
                {
                    KeyValuePair<World, List<PlayAction>> item = queue.Dequeue();
                    if (IsGoal(item.Key)) return item.Value;
                    for (int a = 0; a <= (int)PlayAction.Interact; a++)
                    {
                        World next = Act(item.Key, (PlayAction)a, null);
                        if (next == null || !seen.Add(next.Key())) continue;
                        var path = new List<PlayAction>(item.Value) { (PlayAction)a };
                        queue.Enqueue(new KeyValuePair<World, List<PlayAction>>(next, path));
                    }
                }

                return null;
            }

            public bool Replay(IList<PlayAction> path)
            {
                World w = Initial();
                foreach (PlayAction a in path)
                {
                    w = Act(w, a, null);
                    if (w == null) return false;
                }

                return IsGoal(w);
            }

            /// <summary>경로가 실제로 거친 기믹 이름.</summary>
            public HashSet<string> UsedBy(IList<PlayAction> path)
            {
                var used = new HashSet<string>();
                World w = Initial();
                foreach (PlayAction a in path) w = Act(w, a, used);
                if (_d.Goal.Type == GoalType.Boss) used.Add("boss");
                return used;
            }

            private bool IsGoal(World w)
            {
                if (!w.Player.Equals(_goal)) return false;
                if (_d.Goal.Type != GoalType.Boss) return true;
                foreach (EntityData e in _fixed.Values)
                {
                    if (e.Type == EntityType.Boss && !w.Gone.Contains(e.Id)) return false;
                }

                return true;
            }

            private bool IsFloor(Cell c)
            {
                RoomData room = _rooms[c.Room];
                return c.X >= 0 && c.Y >= 0 && c.X < room.Size.W && c.Y < room.Size.H && room.Tiles[c.Y][c.X] == TileLegend.Floor;
            }

            private static string BlockAt(World w, Cell c)
            {
                foreach (KeyValuePair<string, Cell> b in w.Blocks)
                {
                    if (b.Value.Equals(c)) return b.Key;
                }

                return null;
            }

            /// <summary>줍기, 스위치, 적 처치. 그 밖의 엔티티는 바꾸지 않는다.</summary>
            private static void Touch(World w, EntityData e, HashSet<string> used)
            {
                if (w.Gone.Contains(e.Id)) return;
                switch (e.Type)
                {
                    case EntityType.KeySmall: w.SmallKeys++; break;
                    case EntityType.KeyBoss: w.BossKey = true; break;
                    case EntityType.ItemBomb: w.Bomb = true; break;
                    case EntityType.EnemyBasic:
                    case EntityType.Boss: break;
                    case EntityType.Switch:
                        foreach (string target in e.Params.Targets) w.Gone.Add(target);
                        if (e.Params.Targets.Count > 0 && used != null) used.Add("switch");
                        break;
                    default: return;
                }

                w.Gone.Add(e.Id);
            }

            private World Act(World from, PlayAction action, HashSet<string> used)
            {
                World w = from.Copy();
                if (action == PlayAction.Interact) return Reset(w, used);

                int dx = Dx[(int)action], dy = Dy[(int)action];
                var to = new Cell(w.Player.Room, w.Player.X + dx, w.Player.Y + dy);
                if (!IsFloor(to)) return null;

                EntityData e;
                if (_fixed.TryGetValue(to, out e) && !w.Gone.Contains(e.Id))
                {
                    if (e.Type == EntityType.DoorSwitch || e.Type == EntityType.BlockReset) return null;
                    if (e.Type == EntityType.DoorLocked)
                    {
                        if (e.Params.Lock == LockNames.KeyBoss)
                        {
                            if (!w.BossKey) return null;
                        }
                        else
                        {
                            if (w.SmallKeys == 0) return null;
                            w.SmallKeys--;
                        }

                        w.Gone.Add(e.Id);
                        if (used != null) used.Add("unlock");
                    }
                    else if (e.Type == EntityType.BombWall)
                    {
                        if (!w.Bomb) return null;
                        w.Gone.Add(e.Id);
                        if (used != null) used.Add("bomb");
                    }
                    else
                    {
                        Touch(w, e, used);
                    }
                }

                string block = BlockAt(w, to);
                if (block != null)
                {
                    var beyond = new Cell(to.Room, to.X + dx, to.Y + dy);
                    if (!CanHoldBlock(w, beyond)) return null;
                    w.Blocks[block] = beyond;
                    if (used != null) used.Add("push");
                }

                w.Player = to;
                Cell destination;
                if (!TryLink(to, out destination)) return w;

                // 도착: 닫힌 것과 블록은 열거나 밀 수 없다. 줍기와 스위치는 적용된다. 다시 링크를 타지 않는다.
                if (!IsFloor(destination) || BlockAt(w, destination) != null) return null;
                if (_fixed.TryGetValue(destination, out e) && !w.Gone.Contains(e.Id))
                {
                    if (e.Type == EntityType.DoorSwitch || e.Type == EntityType.BlockReset
                        || e.Type == EntityType.DoorLocked || e.Type == EntityType.BombWall) return null;
                    Touch(w, e, used);
                }

                w.Player = destination;
                if (used != null) used.Add("link");
                return w;
            }

            private bool TryLink(Cell at, out Cell destination)
            {
                foreach (LinkData l in _d.Links)
                {
                    var a = new Cell(l.From.Room, l.From.Pos);
                    var b = new Cell(l.To.Room, l.To.Pos);
                    if (a.Equals(at))
                    {
                        destination = b;
                        return true;
                    }

                    if (!l.OneWay && b.Equals(at))
                    {
                        destination = a;
                        return true;
                    }
                }

                destination = default(Cell);
                return false;
            }

            private bool CanHoldBlock(World w, Cell c)
            {
                if (!IsFloor(c) || BlockAt(w, c) != null || c.Equals(_start) || c.Equals(_goal)) return false;
                foreach (LinkData l in _d.Links)
                {
                    if (c.Equals(new Cell(l.From.Room, l.From.Pos)) || c.Equals(new Cell(l.To.Room, l.To.Pos))) return false;
                }

                EntityData e;
                return !_fixed.TryGetValue(c, out e) || w.Gone.Contains(e.Id)
                    || e.Type == EntityType.EnemyBasic || e.Type == EntityType.Boss;
            }

            private World Reset(World w, HashSet<string> used)
            {
                bool touching = false;
                foreach (KeyValuePair<Cell, EntityData> f in _fixed)
                {
                    if (f.Value.Type == EntityType.BlockReset && f.Key.Room == w.Player.Room
                        && Math.Abs(f.Key.X - w.Player.X) + Math.Abs(f.Key.Y - w.Player.Y) == 1) touching = true;
                }

                if (!touching) return null;
                bool changed = false;
                foreach (KeyValuePair<string, Cell> home in _blockHome)
                {
                    if (home.Value.Room != w.Player.Room) continue;
                    if (home.Value.Equals(w.Player)) return null;
                    if (w.Blocks[home.Key].Equals(home.Value)) continue;
                    w.Blocks[home.Key] = home.Value;
                    changed = true;
                }

                if (!changed) return null;
                if (used != null) used.Add("reset");
                return w;
            }

            /// <summary>문, 블록, 부서지는 벽, 적을 모두 바닥으로 본 완화 문제(기둥은 그대로 막힌다).</summary>
            public bool RelaxedReachable()
            {
                var seen = new HashSet<Cell> { _start };
                var stack = new Stack<Cell>();
                stack.Push(_start);
                while (stack.Count > 0)
                {
                    Cell c = stack.Pop();
                    if (c.Equals(_goal)) return true;
                    for (int i = 0; i < 4; i++)
                    {
                        var n = new Cell(c.Room, c.X + Dx[i], c.Y + Dy[i]);
                        EntityData e;
                        if (!IsFloor(n) || (_fixed.TryGetValue(n, out e) && e.Type == EntityType.BlockReset)) continue;
                        Cell destination;
                        if (TryLink(n, out destination))
                        {
                            if (!IsFloor(destination)) continue;
                            n = destination;
                        }

                        if (seen.Add(n)) stack.Push(n);
                    }
                }

                return false;
            }
        }
    }
}
