using System;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Tests.Village
{
    /// <summary>마을 건설 시간(docs/specs/_archive/village-build-time.md §4.1, §4.2, §6 T1~T11).</summary>
    [TestFixture]
    public class BuildTimeTests
    {
        /// <summary>거꾸로 갈 수 있는 시험용 시계(ManualClock은 뒤로 못 간다).</summary>
        private sealed class SettableClock : IClock
        {
            public DateTime UtcNow { get; set; }
        }

        private static readonly DateTime T0 = EconomyTable.SimulationStartUtc;

        private static VillageModel NewVillage(ManualClock clock, out Ledger ledger, Resources? start = null)
        {
            ledger = new Ledger(clock, start ?? new Resources(1000000, 1000000, 0));
            return new VillageModel(ledger, clock); // 기본 건설 시간 표
        }

        // T1
        [Test]
        public void Table_MatchesEconomyDoc()
        {
            long[] expected = { 60, 300, 900, 1800, 3600, 7200, 14400, 28800, 43200, 86400 };
            Assert.AreEqual(EconomyTable.MaxBuildingLevel, EconomyTable.BuildSeconds.Length);
            Assert.AreEqual(expected, EconomyTable.BuildSeconds);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Greater(EconomyTable.BuildSeconds[i], 0);
                if (i > 0) Assert.GreaterOrEqual(EconomyTable.BuildSeconds[i], EconomyTable.BuildSeconds[i - 1]);
            }

            Assert.AreEqual(2, EconomyTable.MaxConcurrentBuilds);
            Assert.AreEqual(60, VillageModel.BuildSeconds(BuildingType.LumberYard, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => VillageModel.BuildSeconds(BuildingType.Quarry, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => VillageModel.BuildSeconds(BuildingType.Quarry, 11));
        }

        // T2
        [Test]
        public void Start_PaysUpFront_AndKeepsLevel()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger, EconomyTable.StartBalances);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(30, ledger.Balance(ResourceType.Wood));
            Assert.AreEqual(0, v.Level(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(T0.AddSeconds(60), v.BuildEndUtc(BuildingType.LumberYard));
            Assert.AreEqual(TimeSpan.FromSeconds(60), v.BuildRemaining(BuildingType.LumberYard));
            Assert.AreEqual(Reasons.VillageBuild, ledger.Transactions[ledger.Transactions.Count - 1].Reason);
        }

        [Test]
        public void Upgrade_UsesUpgradeReason_AndLevelTimes()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryStartBuild(BuildingType.Quarry));
            clock.Advance(TimeSpan.FromSeconds(60));
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.Quarry, out got));
            Assert.IsTrue(v.TryStartBuild(BuildingType.Quarry));
            Assert.AreEqual(Reasons.VillageUpgrade, ledger.Transactions[ledger.Transactions.Count - 1].Reason);
            Assert.AreEqual(clock.UtcNow.AddSeconds(300), v.BuildEndUtc(BuildingType.Quarry));
        }

        // T3
        [Test]
        public void Start_Rejected_LeavesEverythingUnchanged()
        {
            var clock = new ManualClock(T0);
            Ledger poor;
            VillageModel v = NewVillage(clock, out poor, new Resources(10, 0, 0));
            Assert.IsFalse(v.TryStartBuild(BuildingType.LumberYard), "Wood 10 < 20");
            Assert.AreEqual(0, poor.Transactions.Count);
            Assert.AreEqual(BuildPhase.None, v.Phase(BuildingType.LumberYard));

            Ledger ledger;
            VillageModel w = NewVillage(clock, out ledger);
            Assert.IsTrue(w.TryStartBuild(BuildingType.LumberYard));
            int tx = ledger.Transactions.Count;
            Resources balance = ledger.Balances;
            clock.Advance(TimeSpan.FromHours(1));

            // 같은 건물은 Ready여도(Building이어도) 다시 시작할 수 없다: 비용을 또 내거나 종료 시각을 덮어쓰지 않는다
            Assert.AreEqual(BuildPhase.Ready, w.Phase(BuildingType.LumberYard));
            Assert.IsFalse(w.CanStartBuild(BuildingType.LumberYard));
            Assert.IsFalse(w.TryStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(tx, ledger.Transactions.Count);
            Assert.AreEqual(balance, ledger.Balances);

            Ledger l2;
            var clock2 = new ManualClock(T0);
            VillageModel x = NewVillage(clock2, out l2);
            Assert.IsTrue(x.TryStartBuild(BuildingType.LumberYard));
            DateTime end = x.BuildEndUtc(BuildingType.LumberYard).Value;
            int tx2 = l2.Transactions.Count;
            clock2.Advance(TimeSpan.FromSeconds(10));
            Assert.IsFalse(x.TryStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(tx2, l2.Transactions.Count);
            Assert.AreEqual(end, x.BuildEndUtc(BuildingType.LumberYard));
        }

        // 동시 건설 한도(EconomyTable.MaxConcurrentBuilds = 2): 건물이 2종이라 둘이 동시에 건설 중일 수 있다
        [Test]
        public void TwoBuildings_CanBuildAtTheSameTime()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.AreEqual(2, EconomyTable.MaxConcurrentBuilds);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            Assert.IsTrue(v.CanStartBuild(BuildingType.Quarry));
            Assert.IsTrue(v.TryStartBuild(BuildingType.Quarry));
            Assert.IsTrue(v.IsBuildSlotBusy);
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.Quarry));
            clock.Advance(TimeSpan.FromSeconds(60));
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.Quarry, out got));
            Assert.IsFalse(v.IsBuildSlotBusy, "하나만 끝나도 슬롯이 하나 남는다");
            Assert.AreEqual(BuildPhase.Ready, v.Phase(BuildingType.LumberYard));
        }

        [Test]
        public void Start_Rejected_AtMaxLevel()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger, new Resources(long.MaxValue / 4, 0, 0));
            for (int i = 0; i < EconomyTable.MaxBuildingLevel; i++)
            {
                Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
                clock.Advance(TimeSpan.FromSeconds(EconomyTable.BuildSeconds[i]));
                Resources got;
                Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            }

            Assert.AreEqual(EconomyTable.MaxBuildingLevel, v.Level(BuildingType.LumberYard));
            Assert.IsFalse(v.CanStartBuild(BuildingType.LumberYard));
            Assert.IsFalse(v.TryStartBuild(BuildingType.LumberYard));
        }

        // T4
        [Test]
        public void Complete_NeedsReady_AndReadyAtExactEnd()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            Resources got;
            Assert.IsFalse(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            clock.Advance(TimeSpan.FromSeconds(59));
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.LumberYard));
            Assert.IsFalse(v.CanCompleteBuild(BuildingType.LumberYard));
            Assert.IsFalse(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(BuildPhase.Ready, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(TimeSpan.Zero, v.BuildRemaining(BuildingType.LumberYard));
            Assert.IsFalse(v.TryCompleteBuild(BuildingType.Quarry, out got), "다른 건물은 건설 중이 아니다");
        }

        // T5
        [Test]
        public void Complete_CollectsAtOldLevel_ThenLevelsUp_AndFreesSlot()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromSeconds(60));
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            Assert.AreEqual(1, v.Level(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.None, v.Phase(BuildingType.LumberYard));
            Assert.IsFalse(v.IsBuildSlotBusy);

            // 레벨 1로 올리는 중에는 생산 0이었으므로 수령 0. 완료 뒤 한 시간 생산은 새 레벨(75).
            Assert.AreEqual(Resources.Zero, got);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard)); // L2: 비용 36, 300초
            clock.Advance(TimeSpan.FromSeconds(300));
            Resources before = ledger.Balances;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            Assert.AreEqual(2, v.Level(BuildingType.LumberYard));
            Assert.AreEqual(75L * 300 / 3600, got.Wood, "L1 생산률로 300초분");
            Assert.AreEqual(before + got, ledger.Balances);
            Assert.IsTrue(v.TryStartBuild(BuildingType.Quarry), "슬롯이 풀렸다");
        }

        // T6
        [Test]
        public void Production_StaysAtOldLevel_WhileBuildingOrReady()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromHours(2)); // Ready 상태로 방치
            Assert.AreEqual(Resources.Zero, v.PendingProduction(), "새 건물은 완료 전까지 생산 0");
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard)); // L2
            clock.Advance(TimeSpan.FromHours(1)); // 건설 300초 + 완료 대기
            Assert.AreEqual(new Resources(75, 0, 0), v.PendingProduction(), "한 시간 동안 L1 생산률(75/시간)");
            Assert.AreEqual(75, v.CurrentProductionPerHour(BuildingType.LumberYard));
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            clock.Advance(TimeSpan.FromHours(1));
            Assert.AreEqual(new Resources(112, 0, 0), v.PendingProduction());
        }

        // T7
        [Test]
        public void Offline_BuildIsNotCapped_ProductionIs()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromSeconds(60));
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));

            // L10까지 올리는 대신 L2(300초)를 시작하고 30시간 방치: 건설은 그대로 Ready, 생산은 24시간 상한
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromHours(30));
            Assert.AreEqual(BuildPhase.Ready, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(75L * EconomyTable.OfflineCapHours, v.PendingProduction().Wood);
        }

        [Test]
        public void LongestBuild_FinishesAfterExactly24Hours()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger, new Resources(long.MaxValue / 4, 0, 0));
            for (int i = 0; i < EconomyTable.MaxBuildingLevel - 1; i++)
            {
                Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
                clock.Advance(TimeSpan.FromSeconds(EconomyTable.BuildSeconds[i]));
                Resources got;
                Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            }

            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard)); // L10, 24시간
            clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1));
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.AreEqual(BuildPhase.Ready, v.Phase(BuildingType.LumberYard));
        }

        // T8
        [Test]
        public void ClockGoingBack_DoesNotComplete_AndProgressStaysAtZero()
        {
            var clock = new SettableClock { UtcNow = T0 };
            var ledger = new Ledger(clock, new Resources(1000000, 1000000, 0));
            var v = new VillageModel(ledger, clock);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            clock.UtcNow = T0.AddSeconds(30);
            clock.UtcNow = T0.AddHours(-1);
            Assert.AreEqual(BuildPhase.Building, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(0.0, v.BuildProgress(BuildingType.LumberYard));
            Resources got;
            Assert.IsFalse(v.TryCompleteBuild(BuildingType.LumberYard, out got));
        }

        // T9
        [Test]
        public void Progress_GoesFromZeroToOne()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.AreEqual(0.0, v.BuildProgress(BuildingType.LumberYard), "건설 안 함");
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(0.0, v.BuildProgress(BuildingType.LumberYard), 1e-9);
            clock.Advance(TimeSpan.FromSeconds(30));
            Assert.AreEqual(0.5, v.BuildProgress(BuildingType.LumberYard), 1e-9);
            clock.Advance(TimeSpan.FromSeconds(30));
            Assert.AreEqual(1.0, v.BuildProgress(BuildingType.LumberYard), 1e-9);
            clock.Advance(TimeSpan.FromHours(5));
            Assert.AreEqual(1.0, v.BuildProgress(BuildingType.LumberYard), 1e-9);
        }

        // T10
        [Test]
        public void RandomSequence_ConservesAndStaysNonNegative_AndIsDeterministic()
        {
            Resources first = Play();
            Resources second = Play();
            Assert.AreEqual(first, second);
        }

        private static Resources Play()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(500, 500, 0));
            var v = new VillageModel(ledger, clock);
            var rng = new SplitMixRandom(12345UL);
            for (int step = 0; step < 400; step++)
            {
                clock.Advance(TimeSpan.FromMinutes(rng.NextInt(0, 90)));
                var type = (BuildingType)rng.NextInt(0, VillageModel.BuildingCount);
                int action = rng.NextInt(0, 3);
                Resources got;
                if (action == 0) v.TryStartBuild(type);
                else if (action == 1) v.TryCompleteBuild(type, out got);
                else v.Collect();
                Assert.IsFalse(ledger.Balances.HasNegative);
                Assert.IsTrue(v.Snapshot().IsValid());
            }

            Assert.IsTrue(ledger.VerifyConservation());
            return ledger.Balances;
        }

        // T11
        [Test]
        public void InstantTable_ReadyAtOnce_SameAsOldImmediateBuild()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            Assert.IsTrue(v.TryStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.Ready, v.Phase(BuildingType.LumberYard));
            Assert.AreEqual(1.0, v.BuildProgress(BuildingType.LumberYard));
            Resources got;
            Assert.IsTrue(v.TryCompleteBuild(BuildingType.LumberYard, out got));
            Assert.AreEqual(1, v.Level(BuildingType.LumberYard));
            Assert.AreEqual(30, ledger.Balance(ResourceType.Wood));
        }

        [Test]
        public void BuildTimeTable_RejectsBadInput()
        {
            Assert.Throws<ArgumentNullException>(() => new BuildTimeTable(null));
            Assert.Throws<ArgumentException>(() => new BuildTimeTable(new long[3]));
            var negative = new long[EconomyTable.MaxBuildingLevel];
            negative[2] = -1;
            Assert.Throws<ArgumentException>(() => new BuildTimeTable(negative));
        }
    }
}
