using System.Collections.Generic;
using System.Linq;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>docs/specs/_archive/m4-unity-view.md §5 조건 5: 실시간 이동은 칸 규칙을 정확히 호출하고 결정적이다.</summary>
    public class PlayerMotionTests
    {
        private static DungeonSession NewSession(DungeonData d)
        {
            return DungeonSession.Create(d).Session;
        }

        private static DungeonSession NewFirst()
        {
            return NewSession(PlayFiles.LoadContent(PlayFiles.FirstDungeon));
        }

        [Test]
        public void OneCell_TakesTicksPerCell()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            Assert.AreEqual(0, m.Tick(MoveDirection.Right).Count);
            Assert.IsTrue(m.IsMoving);
            Assert.AreEqual(2, s.X); // 칸 규칙은 이동을 시작할 때 확정된다
            for (int i = 1; i < PlayerMotion.TicksPerCell; i++)
            {
                Assert.AreEqual(0, m.Tick(null).Count, "tick " + i);
                Assert.IsTrue(m.IsMoving);
            }

            List<MotionEvent> events = m.Tick(null);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(MotionEventType.Arrived, events[0].Type);
            Assert.IsFalse(m.IsMoving);
            Assert.AreEqual(1, s.MoveCount);
        }

        [Test]
        public void HeldKey_ChainsWithoutPause_AndKeyPickedAtArrival()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            int arrived = 0;
            int bumped = 0;
            int firstArrivalTick = -1;
            int keyArrivalTick = -1;
            for (int t = 1; t <= 100; t++)
            {
                foreach (MotionEvent e in m.Tick(MoveDirection.Right))
                {
                    if (e.Type == MotionEventType.Arrived)
                    {
                        arrived++;
                        if (firstArrivalTick < 0)
                        {
                            firstArrivalTick = t;
                        }

                        if (e.Move.Events.Any(x => x.Type == SessionEventType.EntityGone && x.EntityId == "r1_key"))
                        {
                            keyArrivalTick = t;
                        }
                    }
                    else
                    {
                        bumped++;
                    }
                }
            }

            Assert.AreEqual(PlayerMotion.TicksPerCell + 1, firstArrivalTick);
            Assert.AreEqual(6, arrived); // (1,1) -> (7,1)
            Assert.AreEqual(1 + 6 * PlayerMotion.TicksPerCell, keyArrivalTick);
            Assert.Greater(bumped, 0);
            Assert.AreEqual(7, s.X);
            Assert.AreEqual(1, s.SmallKeys);
        }

        [Test]
        public void Direction_CannotChangeMidMove()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            m.Tick(MoveDirection.Right);
            for (int i = 0; i < PlayerMotion.TicksPerCell - 1; i++)
            {
                m.Tick(MoveDirection.Left);
                Assert.AreEqual(MoveDirection.Right, m.Facing);
                Assert.AreEqual(1, s.MoveCount);
                Assert.AreEqual(2, s.X);
            }
        }

        [Test]
        public void Blocked_BumpsAndOnlyFacingChanges()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            List<MotionEvent> events = m.Tick(MoveDirection.Up);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(MotionEventType.Bumped, events[0].Type);
            Assert.AreEqual(MoveDirection.Up, m.Facing);
            Assert.IsFalse(m.IsMoving);
            Assert.AreEqual(0, s.MoveCount);
            Assert.AreEqual(1, s.X);
            Assert.AreEqual(1, s.Y);
        }

        [Test]
        public void MovingCells_ExposeFromAndTarget()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            Assert.AreEqual(new CellRef("r1", 1, 1), m.VisualCell);
            m.Tick(MoveDirection.Right);
            Assert.AreEqual(new CellRef("r1", 1, 1), m.VisualCell);
            Assert.AreEqual(new CellRef("r1", 2, 1), m.TargetCell);
            for (int i = 0; i < PlayerMotion.TicksPerCell; i++)
            {
                m.Tick(null);
            }

            Assert.AreEqual(new CellRef("r1", 2, 1), m.VisualCell);
        }

        [Test]
        public void SameInputs_GiveSameTrace()
        {
            string a = Trace(NewFirst());
            string b = Trace(NewFirst());
            Assert.AreEqual(a, b);
            Assert.That(a.Contains("A"), "trace should include at least one arrival");
        }

        private static string Trace(DungeonSession s)
        {
            var m = new PlayerMotion(s);
            var sb = new StringBuilder();
            int i = 0;
            foreach (MoveDirection d in PlayFiles.RandomMoves(99, 400))
            {
                // 입력이 세 틱쯤 이어지게 한다
                MoveDirection? held = (i / 3) % 5 == 4 ? (MoveDirection?)null : d;
                i++;
                foreach (MotionEvent e in m.Tick(held))
                {
                    sb.Append(e.Type == MotionEventType.Arrived ? 'A' : 'B');
                }

                sb.Append(s.Position).Append(m.Progress).Append(';');
            }

            return sb.ToString();
        }

        public static IEnumerable<string> ReplayFiles()
        {
            foreach (string f in PlayFiles.SolvableSolverSamples())
            {
                yield return "solver:" + f;
            }

            yield return "content:" + PlayFiles.FirstDungeon;
        }

        [TestCaseSource(nameof(ReplayFiles))]
        public void SolverPath_AsHeldKey_ClearsDungeon(string key)
        {
            string[] parts = key.Split(':');
            DungeonData d = parts[0] == "solver" ? PlayFiles.LoadSolverSample(parts[1]) : PlayFiles.LoadContent(parts[1]);
            List<PlayAction> path = PlayFiles.Solve(d).Path;
            DungeonSession s = NewSession(d);
            var m = new PlayerMotion(s);
            int total = path.Count * PlayerMotion.TicksPerCell + 1;
            for (int t = 1; t <= total; t++)
            {
                int step = (t - 1) / PlayerMotion.TicksPerCell;
                MoveDirection? held = step < path.Count ? (MoveDirection?)path[step].ToDirection() : null;
                m.Tick(held);
            }

            Assert.IsTrue(s.IsCleared);
            Assert.IsFalse(m.IsMoving);
            Assert.AreEqual(path.Count, s.MoveCount);
        }

        [Test]
        public void Reset_ReturnsToIdle()
        {
            DungeonSession s = NewFirst();
            var m = new PlayerMotion(s);
            m.Tick(MoveDirection.Right);
            Assert.IsTrue(m.IsMoving);
            s.Restart();
            m.Reset();
            Assert.IsFalse(m.IsMoving);
            Assert.AreEqual(0, m.Progress);
            Assert.AreEqual(new CellRef("r1", 1, 1), m.VisualCell);
        }
    }
}
