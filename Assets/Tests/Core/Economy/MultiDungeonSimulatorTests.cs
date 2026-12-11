using System;
using System.Collections.Generic;
using NUnit.Framework;
using DBV.Core.Economy;
using DBV.Core.Simulation;

namespace DBV.Core.Tests.Economy
{
    /// <summary>다중 던전 측정 시뮬레이터(docs/specs/multi-dungeon-economy.md §4.2~4.3). 이 단계는 측정만 하고 범위 판정은 하지 않는다.</summary>
    [TestFixture]
    public class MultiDungeonSimulatorTests
    {
        [Test]
        public void OneDungeon_MatchesExistingBots_FirstCompletionTime()
        {
            var sim = new EconomySimulator();
            BotRun optimal = sim.Run(BotKind.Optimal);
            BotRun idle = sim.Run(BotKind.Idle);
            var multi = new MultiDungeonSimulator();

            MultiBotRun mo = multi.Run(MultiBotKind.Optimal, 1);
            MultiBotRun mi = multi.Run(MultiBotKind.Idle, 1);

            Assert.IsTrue(optimal.DungeonCompleted);
            Assert.AreEqual(1, mo.Built);
            Assert.AreEqual(optimal.CompletedAtMinute, mo.CompletedMinutes[0]);
            Assert.IsTrue(idle.DungeonCompleted);
            Assert.AreEqual(1, mi.Built);
            Assert.AreEqual(idle.CompletedAtMinute, mi.CompletedMinutes[0]);
        }

        [Test]
        public void AllRuns_ConserveResources_AndNeverDeadlock()
        {
            var multi = new MultiDungeonSimulator();
            for (int n = 1; n <= MultiDungeonSimulator.MeasureMaxDungeons; n++)
            {
                foreach (MultiBotKind kind in new[] { MultiBotKind.Optimal, MultiBotKind.Idle })
                {
                    MultiBotRun r = multi.Run(kind, n);
                    string label = kind + " n=" + n;
                    Assert.IsTrue(r.Conserved, label + " conservation");
                    Assert.IsTrue(r.DeadlockFree, label + " deadlock");
                    Assert.LessOrEqual(r.Built, n, label);
                    Assert.AreEqual(r.Built, r.CompletedMinutes.Count, label);
                    Assert.AreEqual(r.Built, r.DormantRatios.Count, label);
                    for (int i = 1; i < r.CompletedMinutes.Count; i++)
                    {
                        Assert.GreaterOrEqual(r.CompletedMinutes[i], r.CompletedMinutes[i - 1], label + " completion order");
                    }

                    Assert.GreaterOrEqual(r.DormantRatio, 0.0, label);
                    Assert.LessOrEqual(r.DormantRatio, 1.0, label);
                }
            }
        }

        [Test]
        public void Report_IsDeterministic_AndListsEveryBotAndCount()
        {
            string a = new MultiDungeonSimulator().BuildReport();
            string b = new MultiDungeonSimulator().BuildReport();
            Assert.AreEqual(a, b);

            StringAssert.Contains("bot,n,built,end_hours,completed_hours_each,dormant_ratio,dormant_ratio_each,consumption_ratio", a);
            for (int n = 1; n <= MultiDungeonSimulator.MeasureMaxDungeons; n++)
            {
                StringAssert.Contains("\nOptimal," + n + ",", a);
                StringAssert.Contains("\nIdle," + n + ",", a);
            }

            TestContext.Out.WriteLine(a);
        }

        [Test]
        public void RealMultiSimulation_AllJudgedChecksPass()
        {
            var multi = new MultiDungeonSimulator();
            List<RangeCheck> checks = MultiDungeonSimulator.Judge(multi.RunAtLimit());

            foreach (RangeCheck c in checks)
            {
                TestContext.Out.WriteLine(c.Name + (c.Judged ? (c.Passed ? " PASS " : " FAIL ") : " INFO ") + c.Detail);
            }

            Assert.AreEqual(4, checks.Count, "two judged rows (optimal, idle) + two consumption INFO rows");
            Assert.IsTrue(EconomySimulator.AllJudgedPassed(checks));
            StringAssert.Contains("# range checks at MaxDungeons=" + EconomyTable.MaxDungeons, multi.BuildReport());
        }

        [Test]
        public void Limit_IsCoveredByTheMeasuredRange()
        {
            Assert.GreaterOrEqual(EconomyTable.MaxDungeons, 1);
            Assert.LessOrEqual(EconomyTable.MaxDungeons, MultiDungeonSimulator.MeasureMaxDungeons);
        }

        private static MultiBotRun FakeOptimal(int target, int built, params int[] minutes)
        {
            var r = new MultiBotRun { Kind = MultiBotKind.Optimal, Target = target, Built = built };
            r.CompletedMinutes.AddRange(minutes);
            return r;
        }

        [TestCase(3, 360, true, TestName = "judge_optimal_at_lower_edge")]
        [TestCase(3, 1080, true, TestName = "judge_optimal_at_upper_edge")]
        [TestCase(3, 359, false, TestName = "judge_optimal_too_fast")]
        [TestCase(3, 1081, false, TestName = "judge_optimal_too_slow")]
        public void Judge_Optimal_UsesRangeScaledByCount(int n, int lastMinute, bool expected)
        {
            MultiBotRun run = FakeOptimal(n, n, 100, 200, lastMinute);
            RangeCheck c = MultiDungeonSimulator.Judge(new[] { run })[0];
            Assert.AreEqual(expected, c.Passed);
            Assert.IsTrue(c.Judged);
        }

        [Test]
        public void Judge_Optimal_FailsWhenNotAllBuilt()
        {
            MultiBotRun run = FakeOptimal(3, 2, 100, 200);
            Assert.IsFalse(MultiDungeonSimulator.Judge(new[] { run })[0].Passed);
        }

        [TestCase(0.1999, true, TestName = "judge_idle_just_under")]
        [TestCase(0.20, false, TestName = "judge_idle_at_limit_fails")]
        public void Judge_Idle_DormantRatioBelowLimit(double ratio, bool expected)
        {
            var run = new MultiBotRun { Kind = MultiBotKind.Idle, Target = 3, Built = 3, DormantRatio = ratio };
            Assert.AreEqual(expected, MultiDungeonSimulator.Judge(new[] { run })[0].Passed);
        }

        [Test]
        public void Judge_ConsumptionRatio_IsInfoOnly()
        {
            var run = new MultiBotRun { Kind = MultiBotKind.Idle, Target = 3, Built = 3, ConsumptionRatio = 0.01 };
            List<RangeCheck> checks = MultiDungeonSimulator.Judge(new[] { run });
            RangeCheck info = checks.Find(c => c.Name.EndsWith("consumption_ratio"));
            Assert.IsNotNull(info);
            Assert.IsFalse(info.Judged);
            Assert.IsTrue(EconomySimulator.AllJudgedPassed(checks), "a low consumption ratio alone must not fail");
        }

        [Test]
        public void ZeroDungeons_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new MultiDungeonSimulator().Run(MultiBotKind.Optimal, 0));
        }
    }
}
