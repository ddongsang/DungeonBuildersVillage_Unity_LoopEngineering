using System.Collections.Generic;
using System.Linq;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>
    /// docs/specs/_archive/combat-and-look.md §6 이동, §5 조건 1과 2. 칸 이동(PlayerMotion 옛 시험)은 이 명세로 대체됐다.
    /// </summary>
    public class PlayerMotionTests
    {
        internal static DungeonData Room(string[] tiles, int sx, int sy, int gx, int gy, params string[] entities)
        {
            var sb = new StringBuilder();
            sb.Append("{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[{\"id\":\"r1\",");
            sb.Append("\"size\":{\"w\":").Append(tiles[0].Length).Append(",\"h\":").Append(tiles.Length).Append("},\"tiles\":[");
            sb.Append(string.Join(",", tiles.Select(t => "\"" + t + "\"")));
            sb.Append("],\"entities\":[").Append(string.Join(",", entities)).Append("]}],\"links\":[],");
            sb.Append("\"start\":{\"room\":\"r1\",\"pos\":[").Append(sx).Append(',').Append(sy).Append("]},");
            sb.Append("\"goal\":{\"room\":\"r1\",\"pos\":[").Append(gx).Append(',').Append(gy).Append("],\"type\":\"exit\"}}");
            DungeonLoadResult r = DungeonLoader.Load(sb.ToString());
            Assert.IsTrue(r.Success, string.Join("; ", r.ReadErrors.Select(e => e.ToString())) + string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        internal static string Entity(string id, string type, int x, int y, string extra = "")
        {
            return "{\"id\":\"" + id + "\",\"type\":\"" + type + "\",\"pos\":[" + x + "," + y + "]" + extra + "}";
        }

        internal static DungeonSession Session(DungeonData d)
        {
            SessionCreateResult r = DungeonSession.Create(d);
            Assert.IsNotNull(r.Session, r.Error.ToString());
            return r.Session;
        }

        /// <summary>불변식(§6): 몸의 네 모서리는 바닥 타일 위에 있고, 중심의 칸은 효과 없이 겹칠 수 있는 칸이거나 플레이어의 칸이다.</summary>
        internal static void AssertInvariant(DungeonSession s, PlayerMotion m, string where)
        {
            RoomData room = s.Dungeon.Rooms.First(r => r.Id == s.RoomId);
            int rad = PlayTuning.PlayerRadius;
            foreach (int ox in new[] { -rad, rad })
            {
                foreach (int oy in new[] { -rad, rad })
                {
                    int cx = PlayTuning.CellOf(m.X + ox), cy = PlayTuning.CellOf(m.Y + oy);
                    Assert.IsTrue(cx >= 0 && cy >= 0 && cx < room.Size.W && cy < room.Size.H, where + ": body outside the room");
                    Assert.AreEqual(TileLegend.Floor, room.Tiles[cy][cx], where + ": body overlaps a wall/pit at " + cx + "," + cy);
                }
            }

            int px = m.CenterCellX, py = m.CenterCellY;
            Assert.IsTrue((px == s.X && py == s.Y) || s.IsOpenCell(px, py), where + ": center in a blocked cell " + px + "," + py);
            Assert.LessOrEqual(System.Math.Abs(px - s.X) + System.Math.Abs(py - s.Y), 1, where + ": center far from the player's cell");
        }

        private static int Hold(DungeonSession s, PlayerMotion m, int ix, int iy, int ticks)
        {
            int events = 0;
            for (int t = 0; t < ticks; t++)
            {
                events += m.Tick(ix, iy).Count;
                AssertInvariant(s, m, "tick " + t);
            }

            return events;
        }

        private static readonly string[] Corridor = { "#########", "#.......#", "#########" };

        [Test]
        public void WallsAndPits_BodyNeverOverlaps_AndSameInputGivesSameResult()
        {
            string[] tiles = { "#########", "#.......#", "#..~....#", "#....#..#", "#.......#", "#########" };
            string a = RandomWalk(tiles, 7);
            string b = RandomWalk(tiles, 7);
            Assert.AreEqual(a, b, "deterministic");
            Assert.AreNotEqual(a, RandomWalk(tiles, 8));
        }

        private static string RandomWalk(string[] tiles, int seed)
        {
            DungeonSession s = Session(Room(tiles, 1, 1, 7, 4));
            var m = new PlayerMotion(s);
            uint state = (uint)seed;
            int ix = 0, iy = 0;
            var trace = new StringBuilder();
            for (int t = 0; t < 4000; t++)
            {
                if (t % 9 == 0)
                {
                    state = state * 1664525u + 1013904223u;
                    ix = (int)((state >> 16) % 3) - 1;
                    iy = (int)((state >> 20) % 3) - 1;
                }

                m.Tick(ix, iy);
                AssertInvariant(s, m, "tick " + t);
                trace.Append(m.X).Append(',').Append(m.Y).Append(';');
            }

            Assert.Greater(s.MoveCount, 10, "the walk actually moved around");
            return trace.ToString();
        }

        [Test]
        public void DiagonalCornerGap_CannotBePassed()
        {
            // (1,1)과 (2,2)는 모서리로만 맞닿아 있다.
            DungeonSession s = Session(Room(new[] { "#####", "#.###", "##..#", "#####" }, 1, 1, 3, 2));
            var m = new PlayerMotion(s);
            for (int dir = 0; dir < 9; dir++)
            {
                Hold(s, m, dir % 3 - 1, dir / 3 - 1, 80);
            }

            Hold(s, m, 1, 1, 300);
            Assert.AreEqual(new CellRef("r1", 1, 1), s.Position);
            Assert.AreEqual(0, s.MoveCount);
        }

        [Test]
        public void SlidingAlongAWall_WhenPushingDiagonally()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1));
            var m = new PlayerMotion(s);
            Hold(s, m, 1, -1, 150);
            Assert.AreEqual(7, s.X, "slid right along the top wall");
        }

        [Test]
        public void LockedDoor_ConsumesOneKey_WhenPassed()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1,
                Entity("k", "key_small", 3, 1), Entity("d", "door_locked", 5, 1, ",\"params\":{\"lock\":\"key_small\"}")));
            var m = new PlayerMotion(s);
            int keysMax = 0;
            for (int t = 0; t < 150; t++)
            {
                m.Tick(1, 0);
                AssertInvariant(s, m, "tick " + t);
                keysMax = System.Math.Max(keysMax, s.SmallKeys);
                if (s.X < 5)
                {
                    Assert.IsFalse(s.IsDoorOpen("d"), "the door opens only when entered");
                }
            }

            Assert.AreEqual(1, keysMax);
            Assert.AreEqual(0, s.SmallKeys, "one key used");
            Assert.IsTrue(s.IsDoorOpen("d"));
            Assert.AreEqual(7, s.X);
        }

        [Test]
        public void LockedDoor_WithoutKey_BlocksTheBody()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1, Entity("d", "door_locked", 5, 1, ",\"params\":{\"lock\":\"key_small\"}")));
            var m = new PlayerMotion(s);
            Hold(s, m, 1, 0, 150);
            Assert.AreEqual(4, s.X);
            Assert.IsFalse(s.IsDoorOpen("d"));
            Assert.Less(m.X + PlayTuning.PlayerRadius, 5 * PlayTuning.CellUnits);
        }

        [Test]
        public void PushBlock_MovesOnlyAfterTheDelay_AndThePlayerFollows()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1, Entity("b", "push_block", 3, 1)));
            var m = new PlayerMotion(s);
            int pushedAt = -1, contactAt = -1;
            for (int t = 0; t < 100 && pushedAt < 0; t++)
            {
                m.Tick(1, 0);
                AssertInvariant(s, m, "tick " + t);
                if (contactAt < 0 && m.PushTicks == 1)
                {
                    contactAt = t;
                }

                if (s.BlockPosition("b").X != 3)
                {
                    pushedAt = t;
                }
                else if (contactAt >= 0)
                {
                    Assert.Less(t - contactAt, PlayTuning.PushDelayTicks - 1, "not pushed yet at tick " + t);
                }
            }

            Assert.GreaterOrEqual(contactAt, 0);
            Assert.AreEqual(contactAt + PlayTuning.PushDelayTicks - 1, pushedAt, "pushed exactly after the delay");
            Assert.AreEqual(new CellRef("r1", 4, 1), s.BlockPosition("b"));
            Assert.AreEqual(3, s.X, "the player enters the freed cell");
            Assert.IsTrue(m.IsFollowing);
            Hold(s, m, 0, 0, 20);
            Assert.IsFalse(m.IsFollowing);
            Assert.AreEqual(3, m.CenterCellX);
        }

        [Test]
        public void PushBlock_ReleasingResetsTheCount()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1, Entity("b", "push_block", 3, 1)));
            var m = new PlayerMotion(s);
            for (int t = 0; t < 100 && m.PushTicks < PlayTuning.PushDelayTicks - 2; t++)
            {
                m.Tick(1, 0);
            }

            m.Tick(0, 0);
            Assert.AreEqual(0, m.PushTicks);
            m.Tick(1, 0);
            m.Tick(1, 0);
            Assert.AreEqual(3, s.BlockPosition("b").X, "the count started over");
        }

        [Test]
        public void Link_DoesNotRetriggerAtTheArrivalCell()
        {
            DungeonData d = PlayFiles.LoadSolverSample("multi_room_boss.json");
            DungeonSession s = Session(d);
            var m = new PlayerMotion(s);
            int teleports = 0;
            for (int t = 0; t < 200 && s.RoomId == "r1"; t++)
            {
                teleports += m.Tick(1, 0).Count(e => !e.Move.Entered.Equals(e.Move.Arrived));
                AssertInvariant(s, m, "tick " + t);
            }

            Assert.AreEqual("r2", s.RoomId);
            Assert.AreEqual(1, teleports);
            Assert.AreEqual(PlayTuning.CenterOf(1), m.X, "placed at the arrival cell's center");
            Assert.AreEqual(PlayTuning.CenterOf(1), m.Y);
            int moves = s.MoveCount;
            Hold(s, m, 0, 0, 10);
            Hold(s, m, -1, 0, 60);
            Hold(s, m, 0, -1, 30);
            Hold(s, m, 0, 1, 30);
            Assert.AreEqual("r2", s.RoomId);
            Assert.AreEqual(new CellRef("r2", 1, 1), s.Position);
            Assert.AreEqual(moves, s.MoveCount, "no new rule calls inside the arrival cell");
        }

        [Test]
        public void JitterAtABoundary_DoesNotGrowTheRecord()
        {
            DungeonSession s = Session(Room(Corridor, 1, 1, 7, 1));
            var m = new PlayerMotion(s);
            for (int t = 0; t < 100 && s.MoveCount == 0; t++)
            {
                m.Tick(1, 0);
            }

            Assert.AreEqual(1, s.MoveCount);
            for (int t = 0; t < 400; t++)
            {
                m.Tick(t % 2 == 0 ? -1 : 1, 0);
                AssertInvariant(s, m, "tick " + t);
            }

            Assert.AreEqual(1, s.MoveCount, "wiggling at the line does not add moves");
            Hold(s, m, -1, 0, 30);
            Assert.AreEqual(2, s.MoveCount, "walking back for real does");
            Assert.AreEqual(1, s.X);
        }

        [Test]
        public void Compact_RemovesRoundTrips_AndReplaysToTheSameState()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            SolveResult solved = PlayFiles.Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            DungeonSession s = Session(d);
            foreach (PlayAction a in solved.Path)
            {
                if (a.IsMove())
                {
                    PlayAction back = Reverse(a);
                    if (s.TryAct(back))
                    {
                        Assert.IsTrue(s.TryAct(a), "returning is always possible here");
                    }
                }

                Assert.IsTrue(s.TryAct(a));
            }

            Assert.IsTrue(s.IsCleared);
            List<PlayAction> compact = ClearProof.Compact(d, s.History.ToList());
            Assert.Less(compact.Count, s.History.Count);

            DungeonSession replay = Session(d);
            foreach (PlayAction a in compact)
            {
                Assert.IsTrue(replay.TryAct(a));
            }

            Assert.AreEqual(Fingerprint(s), Fingerprint(replay));
            Assert.IsTrue(ClearProofVerifier.Verify(d, ClearProof.FromMoves(compact)).Valid);
        }

        private static PlayAction Reverse(PlayAction a)
        {
            switch (a)
            {
                case PlayAction.Up: return PlayAction.Down;
                case PlayAction.Down: return PlayAction.Up;
                case PlayAction.Left: return PlayAction.Right;
                default: return PlayAction.Left;
            }
        }

        internal static string Fingerprint(DungeonSession s)
        {
            var sb = new StringBuilder();
            sb.Append(s.Position).Append('|').Append(s.SmallKeys).Append(s.HasBossKey).Append(s.HasBomb).Append(s.IsCleared).Append('|');
            foreach (RoomData room in s.Dungeon.Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    sb.Append(e.Id).Append(e.Type == EntityType.PushBlock ? s.BlockPosition(e.Id).ToString() : s.IsEntityGone(e.Id).ToString()).Append(';');
                }
            }

            return sb.ToString();
        }

        /// <summary>조건 2: 솔버 경로를 자유 이동 입력으로 따라가 깬 기록을 압축하면 기존 검증기를 통과한다(해결 가능 샘플 전부).</summary>
        [TestCaseSource(nameof(SolvableDungeons))]
        public void FreeMotionClear_PassesTheExistingVerifier(string file)
        {
            DungeonData d = file == PlayFiles.FirstDungeon ? PlayFiles.LoadContent(file) : PlayFiles.LoadSolverSample(file);
            SolveResult solved = PlayFiles.Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            DungeonSession s = Session(d);
            var m = new PlayerMotion(s);
            List<PlayAction> history = DrivePath(s, m, solved.Path);
            Assert.IsTrue(s.IsCleared, file + " cleared with free motion");
            List<PlayAction> compact = ClearProof.Compact(d, history);
            Assert.LessOrEqual(compact.Count, ClearProof.MaxMoves);
            ProofResult verdict = ClearProofVerifier.Verify(d, ClearProof.FromMoves(compact));
            Assert.IsTrue(verdict.Valid, file + ": " + verdict.Reason + " at " + verdict.Index);
        }

        internal static List<PlayAction> DrivePath(DungeonSession s, PlayerMotion m, IList<PlayAction> path)
        {
            var follower = new PathFollower(s, path);
            int limit = 200 * (path.Count + 1);
            for (int t = 0; t < limit && !s.IsCleared && !follower.Done; t++)
            {
                int ix, iy;
                bool interact;
                follower.Next(out ix, out iy, out interact);
                if (interact)
                {
                    Assert.IsTrue(s.TryInteract().Performed, "interact at tick " + t);
                    continue;
                }

                m.Tick(ix, iy);
                AssertInvariant(s, m, "tick " + t);
            }

            return s.History.ToList();
        }

        public static IEnumerable<string> SolvableDungeons()
        {
            foreach (string f in PlayFiles.SolvableSolverSamples())
            {
                yield return f;
            }

            yield return PlayFiles.FirstDungeon;
        }
    }
}
