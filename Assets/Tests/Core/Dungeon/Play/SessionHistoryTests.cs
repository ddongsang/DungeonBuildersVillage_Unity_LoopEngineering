using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>docs/specs/_archive/m5-editor.md §4.3, §5 조건 7: DungeonSession.History는 클리어 증명의 원본이다.</summary>
    public class SessionHistoryTests
    {
        private static DungeonSession NewSession(DungeonData d)
        {
            SessionCreateResult r = DungeonSession.Create(d);
            Assert.AreEqual(SessionError.None, r.Error);
            return r.Session;
        }

        [Test]
        public void History_StartsEmpty()
        {
            DungeonSession s = NewSession(PlayFiles.LoadContent(PlayFiles.FirstDungeon));
            Assert.AreEqual(0, s.History.Count);
        }

        [Test]
        public void History_RecordsOnlyMovedStepsInOrder()
        {
            DungeonSession s = NewSession(PlayFiles.LoadSolverSample("basic_key.json"));
            var expected = new List<MoveDirection>();
            foreach (MoveDirection d in PlayFiles.RandomMoves(7, 200))
            {
                if (s.TryMove(d).Moved)
                {
                    expected.Add(d);
                }
            }

            Assert.Greater(expected.Count, 0);
            CollectionAssert.AreEqual(expected, new List<MoveDirection>(s.History));
            Assert.AreEqual(s.MoveCount, s.History.Count);
        }

        [Test]
        public void History_BlockedMoveIsNotRecorded()
        {
            DungeonSession s = NewSession(PlayFiles.LoadContent(PlayFiles.FirstDungeon));
            // first_dungeon 시작 칸(1,1)의 위쪽은 벽이다.
            Assert.IsFalse(s.TryMove(MoveDirection.Up).Moved);
            Assert.AreEqual(0, s.History.Count);
            Assert.AreEqual(0, s.MoveCount);
        }

        [Test]
        public void History_RestartClears()
        {
            DungeonSession s = NewSession(PlayFiles.LoadContent(PlayFiles.FirstDungeon));
            Assert.IsTrue(s.TryMove(MoveDirection.Right).Moved);
            Assert.AreEqual(1, s.History.Count);
            s.Restart();
            Assert.AreEqual(0, s.History.Count);
            Assert.AreEqual(0, s.MoveCount);
        }

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void History_AfterSolverPath_EqualsPathAndCountEqualsMoveCount(string key)
        {
            string[] parts = key.Split(':');
            DungeonData d = parts[0] == "solver" ? PlayFiles.LoadSolverSample(parts[1]) : PlayFiles.LoadContent(parts[1]);
            SolveResult solved = PlayFiles.Solve(d);
            DungeonSession s = NewSession(d);
            foreach (MoveDirection m in solved.Path)
            {
                Assert.IsTrue(s.TryMove(m).Moved);
                Assert.AreEqual(s.MoveCount, s.History.Count);
            }

            CollectionAssert.AreEqual(solved.Path, new List<MoveDirection>(s.History));
        }
    }
}
