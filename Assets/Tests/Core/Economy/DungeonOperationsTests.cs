using System;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Economy;

namespace DBV.Core.Tests.Economy
{
    /// <summary>여러 던전의 시간 번갈아 정산(docs/specs/multi-dungeon-economy.md §4.1).</summary>
    [TestFixture]
    public class DungeonOperationsTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly Resources Upkeep15 = new Resources(0, 15, 0);
        private static readonly Resources Income10 = new Resources(0, 0, 10);

        private sealed class Rig
        {
            public ManualClock Clock = new ManualClock(T0);
            public Ledger Ledger;
            public DungeonOperations Ops;

            public Rig(Resources start)
            {
                Ledger = new Ledger(Clock, start);
                Ops = new DungeonOperations(Ledger, Clock);
            }
        }

        // ---- 던전 1개일 때 기존 Settle과 같다 ----

        [TestCase(10000, 3, TestName = "single_sufficient")]
        [TestCase(40, 5, TestName = "single_runs_out_dormant")]
        [TestCase(10000, 100, TestName = "single_over_cap_drops_rest")]
        [TestCase(0, 2, TestName = "single_cannot_pay_first_hour")]
        public void SingleDungeon_SettleAllEqualsSettle(long stone, int hours)
        {
            var a = new Rig(new Resources(0, stone, 0));
            var b = new Rig(new Resources(0, stone, 0));
            DungeonOperation viaAll = a.Ops.Add("d", Upkeep15, Income10);
            var direct = new DungeonOperation(b.Ledger, b.Clock, Upkeep15, Income10);
            a.Clock.Advance(TimeSpan.FromHours(hours));
            b.Clock.Advance(TimeSpan.FromHours(hours));

            a.Ops.SettleAll();
            direct.Settle();

            Assert.AreEqual(b.Ledger.Balances, a.Ledger.Balances);
            Assert.AreEqual(direct.State, viaAll.State);
            Assert.AreEqual(direct.LastSettle, viaAll.LastSettle);
            Assert.AreEqual(direct.DormantDuration(), viaAll.DormantDuration());
            Assert.IsTrue(a.Ledger.VerifyConservation());
        }

        [Test]
        public void TrySettleHour_StepsOneHourAtATime_AndEqualsSettle()
        {
            var a = new Rig(new Resources(0, 10000, 0));
            var b = new Rig(new Resources(0, 10000, 0));
            var stepped = new DungeonOperation(a.Ledger, a.Clock, Upkeep15, Income10);
            var whole = new DungeonOperation(b.Ledger, b.Clock, Upkeep15, Income10);
            a.Clock.Advance(TimeSpan.FromHours(3));
            b.Clock.Advance(TimeSpan.FromHours(3));

            Assert.IsTrue(stepped.TrySettleHour());
            Assert.AreEqual(new Resources(0, 10000 - 15, 10), a.Ledger.Balances, "exactly one hour");
            Assert.IsTrue(stepped.TrySettleHour());
            Assert.IsTrue(stepped.TrySettleHour());
            Assert.IsFalse(stepped.TrySettleHour(), "nothing left");
            whole.Settle();

            Assert.AreEqual(b.Ledger.Balances, a.Ledger.Balances);
            Assert.AreEqual(whole.LastSettle, stepped.LastSettle);
        }

        // ---- 우선순위와 번갈아 정산 ----

        [Test]
        public void Contended_FirstInOrderPaysFirst_LaterGoesDormantFirst()
        {
            // 돌 45 = 15 x 3시간분. 4시간 경과. 시간 번갈아: A0 B0 A1 (B1 실패) (A2 실패).
            var r = new Rig(new Resources(0, 45, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            DungeonOperation b = r.Ops.Add("b", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(4));

            r.Ops.SettleAll();

            Assert.AreEqual(OperationState.Dormant, a.State);
            Assert.AreEqual(OperationState.Dormant, b.State);
            Assert.AreEqual(TimeSpan.FromHours(2), a.DormantDuration(), "a: paid hours 0,1; dormant since hour 2");
            Assert.AreEqual(TimeSpan.FromHours(3), b.DormantDuration(), "b: paid hour 0; dormant since hour 1");
            Assert.AreEqual(new Resources(0, 0, 30), r.Ledger.Balances, "a earned 2 hours, b 1 hour");
            Assert.IsTrue(r.Ledger.VerifyConservation());
        }

        [Test]
        public void Contended_OrderIsThePriority()
        {
            var r = new Rig(new Resources(0, 45, 0));
            DungeonOperation b = r.Ops.Add("b", Upkeep15, Income10);
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(4));

            r.Ops.SettleAll();

            Assert.AreEqual(TimeSpan.FromHours(2), b.DormantDuration(), "added first, so it gets the second paid hour");
            Assert.AreEqual(TimeSpan.FromHours(3), a.DormantDuration());
            CollectionAssert.AreEqual(new[] { "b", "a" }, r.Ops.Order);
        }

        [Test]
        public void Contended_CheaperLaterDungeonKeepsRunning()
        {
            // 돌 25. a는 15/h, b는 5/h. 2시간 경과: A0(10) B0(5) A1 실패->휴면, B1(0).
            var r = new Rig(new Resources(0, 25, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            DungeonOperation b = r.Ops.Add("b", new Resources(0, 5, 0), Income10);
            r.Clock.Advance(TimeSpan.FromHours(2));

            r.Ops.SettleAll();

            Assert.AreEqual(OperationState.Dormant, a.State);
            Assert.AreEqual(OperationState.Active, b.State, "b could still pay its own hour 1");
            Assert.AreEqual(new Resources(0, 0, 10 + 20), r.Ledger.Balances);
            Assert.IsTrue(r.Ledger.VerifyConservation());
        }

        [Test]
        public void StaggeredStarts_AreOrderedByTimeThenPriority()
        {
            // a는 T0, b는 T0+30분에 시작. 3.5시간 뒤 각자 3시간분. 시각 순서: A0 B0 A1 B1 A2 B2.
            var r = new Rig(new Resources(0, 45, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromMinutes(30));
            DungeonOperation b = r.Ops.Add("b", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(3));

            r.Ops.SettleAll();

            // 돈: A0(30) B0(15) A1(0) B1 실패(b 휴면, 시작+1시간 = T0+1.5h) A2 실패(a 휴면, T0+2h)
            Assert.AreEqual(OperationState.Dormant, a.State);
            Assert.AreEqual(OperationState.Dormant, b.State);
            Assert.AreEqual(TimeSpan.FromHours(1.5), a.DormantDuration(), "a dormant since T0+2h, now T0+3.5h");
            Assert.AreEqual(TimeSpan.FromHours(2), b.DormantDuration(), "b dormant since T0+1.5h");
            Assert.IsTrue(r.Ledger.VerifyConservation());
        }

        [Test]
        public void OverCap_EachDungeonDropsItsOwnExcess()
        {
            var r = new Rig(new Resources(0, 100000, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            DungeonOperation b = r.Ops.Add("b", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(100));

            r.Ops.SettleAll();

            Assert.AreEqual(EconomyTable.OfflineCapHours * 10 * 2, r.Ledger.Balance(ResourceType.Gold));
            Assert.AreEqual(T0.AddHours(100), a.LastSettle);
            Assert.AreEqual(T0.AddHours(100), b.LastSettle);
            long gold = r.Ledger.Balance(ResourceType.Gold);
            r.Ops.SettleAll();
            Assert.AreEqual(gold, r.Ledger.Balance(ResourceType.Gold), "nothing left to settle");
        }

        // ---- 불변식 ----

        /// <summary>상한(24시간) 이내에서는 중간에 몇 번 정산하든 마지막에 한 번 정산한 것과 같다.</summary>
        [Test]
        public void SplitSettle_WithinCap_EqualsSingleSettle()
        {
            var random = new SplitMixRandom(20261220);
            for (int n = 0; n < 2000; n++)
            {
                var start = new Resources(random.NextInt(0, 60), random.NextInt(0, 600), 0);
                var once = new Rig(start);
                var split = new Rig(start);

                int count = random.NextInt(1, 5);
                for (int d = 0; d < count; d++)
                {
                    var upkeep = new Resources(random.NextInt(0, 4), random.NextInt(0, 21), 0);
                    var income = new Resources(0, 0, random.NextInt(0, 11));
                    once.Ops.Add("d" + d, upkeep, income);
                    split.Ops.Add("d" + d, upkeep, income);
                    TimeSpan stagger = TimeSpan.FromMinutes(random.NextInt(0, 61));
                    once.Clock.Advance(stagger);
                    split.Clock.Advance(stagger);
                }

                int left = random.NextInt(0, 20 * 60 + 1); // 시작 어긋남(최대 4시간)을 더해도 24시간 이내
                while (left > 0)
                {
                    int step = random.NextInt(1, Math.Min(left, 300) + 1);
                    left -= step;
                    once.Clock.Advance(TimeSpan.FromMinutes(step));
                    split.Clock.Advance(TimeSpan.FromMinutes(step));
                    split.Ops.SettleAll();
                }

                once.Ops.SettleAll();
                split.Ops.SettleAll();

                string at = "case " + n;
                Assert.AreEqual(once.Ledger.Balances, split.Ledger.Balances, at);
                foreach (string key in once.Ops.Order)
                {
                    DungeonOperation a = once.Ops.Get(key);
                    DungeonOperation b = split.Ops.Get(key);
                    Assert.AreEqual(a.State, b.State, at);
                    Assert.AreEqual(a.DormantDuration(), b.DormantDuration(), at);
                    // 휴면이면 lastSettle은 휴면을 알아챈 정산 시각에 따라 다르고, 재개할 때 덮어쓴다.
                    if (a.State == OperationState.Active) Assert.AreEqual(a.LastSettle, b.LastSettle, at);
                }

                Assert.IsTrue(split.Ledger.VerifyConservation(), at);
            }
        }

        [Test]
        public void Deterministic_SameInputSameResult()
        {
            Resources first = RunScenario();
            Resources second = RunScenario();
            Assert.AreEqual(first, second);
        }

        private static Resources RunScenario()
        {
            var r = new Rig(new Resources(100, 200, 0));
            r.Ops.Add("a", new Resources(1, 15, 0), Income10);
            r.Ops.Add("b", new Resources(2, 9, 0), Income10);
            r.Ops.Add("c", new Resources(0, 30, 0), Income10);
            r.Clock.Advance(TimeSpan.FromHours(40));
            r.Ops.SettleAll();
            Assert.IsTrue(r.Ledger.VerifyConservation());
            return r.Ledger.Balances;
        }

        [Test]
        public void BackwardsClock_SettlesNothing()
        {
            var clock = new RewindableClock(T0.AddHours(10));
            var ledger = new Ledger(clock, new Resources(0, 1000, 0));
            var ops = new DungeonOperations(ledger, clock);
            ops.Add("a", Upkeep15, Income10);
            clock.UtcNow = T0;

            ops.SettleAll();

            Assert.AreEqual(new Resources(0, 1000, 0), ledger.Balances);
            Assert.IsTrue(ledger.VerifyConservation());
        }

        [Test]
        public void NeverNegative_WhenManyDungeonsDrain()
        {
            var r = new Rig(new Resources(5, 20, 0));
            for (int i = 0; i < 5; i++) r.Ops.Add("d" + i, new Resources(1, 15, 0), Income10);
            r.Clock.Advance(TimeSpan.FromHours(10));

            r.Ops.SettleAll();

            Assert.IsFalse(r.Ledger.Balances.HasNegative);
            Assert.IsTrue(r.Ledger.VerifyConservation());
        }

        // ---- 관리 ----

        [Test]
        public void Resume_Dormant_PaysOneHour_AndMissingKeyIsFalse()
        {
            var r = new Rig(new Resources(0, 15, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(3));
            r.Ops.SettleAll();
            Assert.AreEqual(OperationState.Dormant, a.State);

            Assert.IsFalse(r.Ops.Resume("a"), "stone 0 < 15");
            r.Ledger.Credit(new Resources(0, 15, 0), "gift");
            Assert.IsTrue(r.Ops.Resume("a"));
            Assert.AreEqual(OperationState.Active, a.State);
            Assert.IsFalse(r.Ops.Resume("nope"));
            Assert.IsTrue(r.Ledger.VerifyConservation());
        }

        [Test]
        public void AddRemove_KeysAreUniqueAndOrderFollows()
        {
            var r = new Rig(Resources.Zero);
            r.Ops.Add("a", Upkeep15, Income10);
            r.Ops.Add("b", Upkeep15, Income10);
            Assert.Throws<ArgumentException>(() => r.Ops.Add("a", Upkeep15, Income10));
            Assert.Throws<ArgumentException>(() => r.Ops.Add("", Upkeep15, Income10));
            Assert.IsTrue(r.Ops.Remove("a"));
            Assert.IsFalse(r.Ops.Remove("a"));
            CollectionAssert.AreEqual(new[] { "b" }, r.Ops.Order);
            Assert.IsNull(r.Ops.Get("a"));
            Assert.AreEqual(1, r.Ops.Count);
        }

        [Test]
        public void SetRates_NotRetroactive_AndRefusedWhileHoursPending()
        {
            var r = new Rig(new Resources(0, 100000, 0));
            DungeonOperation a = r.Ops.Add("a", Upkeep15, Income10);
            r.Clock.Advance(TimeSpan.FromHours(2));

            // 한 시간만 처리한 채로는 바꿀 수 없다
            Assert.IsTrue(a.TrySettleHour());
            Assert.Throws<InvalidOperationException>(() => r.Ops.SetRates("a", new Resources(0, 100, 0), Income10));
            r.Ops.SettleAll();

            Assert.IsTrue(r.Ops.SetRates("a", new Resources(0, 100, 0), new Resources(0, 0, 50)));
            Assert.AreEqual(new Resources(0, 100000 - 30, 20), r.Ledger.Balances, "past hours kept the old rates");
            r.Clock.Advance(TimeSpan.FromHours(1));
            r.Ops.SettleAll();
            Assert.AreEqual(new Resources(0, 100000 - 30 - 100, 20 + 50), r.Ledger.Balances, "new hour uses new rates");
            Assert.IsFalse(r.Ops.SetRates("nope", Upkeep15, Income10));
            Assert.Throws<ArgumentException>(() => r.Ops.SetRates("a", new Resources(0, -1, 0), Income10));
        }
    }
}
