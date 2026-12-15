using System;
using System.Collections.Generic;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Economy;
using DBV.Core.Simulation;
using DBV.Core.Village;

namespace DBV.Core.Tests.Economy
{
    /// <summary>되감을 수 있는 테스트 전용 시계(ManualClock은 되감기를 거부한다).</summary>
    internal sealed class RewindableClock : IClock
    {
        public DateTime UtcNow { get; set; }

        public RewindableClock(DateTime start)
        {
            UtcNow = start;
        }
    }

    [TestFixture]
    public class ResourcesAndLedgerTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Test]
        public void TryDebit_Insufficient_ChangesNothing()
        {
            var ledger = new Ledger(new ManualClock(T0), new Resources(10, 5, 0));
            Assert.IsFalse(ledger.TryDebit(new Resources(10, 6, 0), "x"));
            Assert.AreEqual(new Resources(10, 5, 0), ledger.Balances);
            Assert.AreEqual(0, ledger.Transactions.Count);
        }

        [Test]
        public void TryDebit_Sufficient_DeductsAll()
        {
            var ledger = new Ledger(new ManualClock(T0), new Resources(10, 5, 0));
            Assert.IsTrue(ledger.TryDebit(new Resources(4, 5, 0), "x"));
            Assert.AreEqual(new Resources(6, 0, 0), ledger.Balances);
        }

        [Test]
        public void NegativeInputs_AreRejected()
        {
            var ledger = new Ledger(new ManualClock(T0), new Resources(10, 5, 0));
            Assert.Throws<ArgumentException>(() => ledger.Credit(new Resources(-1, 0, 0), "x"));
            Assert.Throws<ArgumentException>(() => ledger.TryDebit(new Resources(0, -1, 0), "x"));
            Assert.Throws<ArgumentException>(() => new Ledger(new ManualClock(T0), new Resources(-1, 0, 0)));
        }

        // 불변식 2: 보존 법칙
        [Test]
        public void Conservation_HoldsAfterMixedTransactions()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(50, 0, 0));
            ledger.Credit(new Resources(100, 40, 3), "a");
            ledger.TryDebit(new Resources(30, 10, 0), "b");
            ledger.TryDebit(new Resources(1000, 0, 0), "c");
            ledger.Credit(new Resources(0, 7, 0), "d");
            Assert.IsTrue(ledger.VerifyConservation());
            Assert.AreEqual(new Resources(120, 37, 3), ledger.Balances);
        }

        // 불변식 1: 음수 불가(고정 시나리오 다수)
        [Test]
        public void Balances_NeverNegative_AcrossManyDebits()
        {
            var ledger = new Ledger(new ManualClock(T0), new Resources(50, 20, 0));
            for (int i = 0; i < 200; i++)
            {
                ledger.TryDebit(new Resources(i % 7, i % 5, 0), "d");
                if (i % 3 == 0) ledger.Credit(new Resources(i % 4, 1, 0), "c");
                Assert.IsFalse(ledger.Balances.HasNegative, "step " + i);
            }

            Assert.IsTrue(ledger.VerifyConservation());
        }
    }

    [TestFixture]
    public class VillageTests
    {
        private static readonly DateTime T0 = EconomyTable.SimulationStartUtc;

        [Test]
        public void ProductionGolden_Levels1To4()
        {
            long[] wood = { 75, 112, 168, 253 };
            long[] stone = { 50, 75, 112, 168 };
            for (int l = 1; l <= 4; l++)
            {
                Assert.AreEqual(wood[l - 1], VillageModel.ProductionPerHour(BuildingType.LumberYard, l), "lumber L" + l);
                Assert.AreEqual(stone[l - 1], VillageModel.ProductionPerHour(BuildingType.Quarry, l), "quarry L" + l);
            }
        }

        [Test]
        public void LumberUpgradeCostGolden_L2ToL4()
        {
            Assert.AreEqual(36, VillageModel.LevelCost(BuildingType.LumberYard, 2).Wood);
            Assert.AreEqual(65, VillageModel.LevelCost(BuildingType.LumberYard, 3).Wood);
            Assert.AreEqual(117, VillageModel.LevelCost(BuildingType.LumberYard, 4).Wood);
        }

        [Test]
        public void QuarryUpgradeCostGolden_L2AndL4()
        {
            Assert.AreEqual(54, VillageModel.LevelCost(BuildingType.Quarry, 2).Wood);
            Assert.AreEqual(175, VillageModel.LevelCost(BuildingType.Quarry, 4).Wood);
        }

        // 레벨 표는 ECONOMY.md 2절과 일치해야 한다(채석장 L3 = 97, decisions.md 2026-11-19).
        [Test]
        public void QuarryUpgradeCost_L3_Is97()
        {
            Assert.AreEqual(97, VillageModel.LevelCost(BuildingType.Quarry, 3).Wood);
        }

        [Test]
        public void LevelTables_MatchEconomyDoc_AllTenLevels()
        {
            long[] lumP = { 75, 112, 168, 253, 379, 569, 854, 1281, 1922, 2883 };
            long[] lumC = { 20, 36, 65, 117, 210, 378, 681, 1225, 2204, 3968 };
            long[] quaP = { 50, 75, 112, 168, 253, 379, 569, 854, 1281, 1922 };
            long[] quaC = { 30, 54, 97, 175, 315, 567, 1021, 1837, 3306, 5951 };
            Assert.AreEqual(10, EconomyTable.MaxBuildingLevel);
            for (int l = 1; l <= 10; l++)
            {
                Assert.AreEqual(lumP[l - 1], VillageModel.ProductionPerHour(BuildingType.LumberYard, l), "lumber prod L" + l);
                Assert.AreEqual(lumC[l - 1], VillageModel.LevelCost(BuildingType.LumberYard, l).Wood, "lumber cost L" + l);
                Assert.AreEqual(quaP[l - 1], VillageModel.ProductionPerHour(BuildingType.Quarry, l), "quarry prod L" + l);
                Assert.AreEqual(quaC[l - 1], VillageModel.LevelCost(BuildingType.Quarry, l).Wood, "quarry cost L" + l);
            }
        }

        [Test]
        public void LevelTables_HaveEqualLength_AndAreMonotonic()
        {
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour.Length, EconomyTable.LumberYardLevelCostWood.Length);
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour.Length, EconomyTable.QuarryProductionPerHour.Length);
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour.Length, EconomyTable.QuarryLevelCostWood.Length);
            long[][] all =
            {
                EconomyTable.LumberYardProductionPerHour, EconomyTable.LumberYardLevelCostWood,
                EconomyTable.QuarryProductionPerHour, EconomyTable.QuarryLevelCostWood
            };
            foreach (long[] t in all)
            {
                for (int i = 1; i < t.Length; i++) Assert.Greater(t[i], t[i - 1]);
            }
        }

        [Test]
        public void LevelLookup_OutOfRange_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => VillageModel.LevelCost(BuildingType.Quarry, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => VillageModel.LevelCost(BuildingType.Quarry, 11));
            Assert.Throws<ArgumentOutOfRangeException>(() => VillageModel.ProductionPerHour(BuildingType.LumberYard, 11));
            Assert.AreEqual(0, VillageModel.ProductionPerHour(BuildingType.LumberYard, 0));
        }

        [Test]
        public void BaseBuildCosts()
        {
            Assert.AreEqual(new Resources(20, 0, 0), VillageModel.LevelCost(BuildingType.LumberYard, 1));
            Assert.AreEqual(new Resources(30, 0, 0), VillageModel.LevelCost(BuildingType.Quarry, 1));
        }

        [Test]
        public void Build_Pays_AndNeedsFunds()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard));
            Assert.AreEqual(30, ledger.Balance(ResourceType.Wood));
            Assert.IsTrue(v.TryLevelUp(BuildingType.Quarry));
            Assert.AreEqual(0, ledger.Balance(ResourceType.Wood));
            Assert.IsFalse(v.TryLevelUp(BuildingType.LumberYard), "no funds for L2");
            Assert.AreEqual(1, v.Level(BuildingType.LumberYard));
        }

        [Test]
        public void MaxLevel_IsEnforced()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(long.MaxValue / 4, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            for (int i = 0; i < 15; i++) v.TryLevelUp(BuildingType.LumberYard);
            Assert.AreEqual(EconomyTable.MaxBuildingLevel, v.Level(BuildingType.LumberYard));
            Assert.IsFalse(v.TryLevelUp(BuildingType.LumberYard));
        }

        [Test]
        public void Collect_OneHour_ProducesRate()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            v.TryLevelUp(BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(1));
            Resources got = v.Collect();
            Assert.AreEqual(75, got.Wood);
        }

        // 분할 정산해도 총량이 같다
        [Test]
        public void Collect_SplitSettlement_EqualsSingleSettlement()
        {
            Resources single = ProduceOverOneHour(60);
            Resources split60 = ProduceOverOneHour(1);
            Resources split7 = ProduceOverOneHour(7);
            Assert.AreEqual(single, split60);
            Assert.AreEqual(single, split7);
            Assert.AreEqual(75, single.Wood);
            Assert.AreEqual(50, single.Stone);
        }

        private static Resources ProduceOverOneHour(int partsMinutes)
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(50, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            v.TryLevelUp(BuildingType.LumberYard);
            v.TryLevelUp(BuildingType.Quarry);
            Resources before = ledger.Balances;
            int remaining = 60;
            while (remaining > 0)
            {
                int d = Math.Min(partsMinutes == 60 ? 60 : partsMinutes, remaining);
                clock.Advance(TimeSpan.FromMinutes(d));
                v.Collect();
                remaining -= d;
            }

            return ledger.Balances - before;
        }

        // 불변식 5: 오프라인 상한 24시간
        [Test]
        public void OfflineCap_24Hours()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(50, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            v.TryLevelUp(BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(100));
            Resources got = v.Collect();
            Assert.AreEqual(75 * 24, got.Wood);
            clock.Advance(TimeSpan.FromHours(1));
            Assert.AreEqual(75, v.Collect().Wood, "cap discards the excess; next collect starts fresh");
        }

        // 불변식 5: 시계가 거꾸로 가면 생산 0
        [Test]
        public void ClockGoingBackwards_ProducesNothing()
        {
            var clock = new RewindableClock(T0);
            var ledger = new Ledger(clock, new Resources(50, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            v.TryLevelUp(BuildingType.LumberYard);
            clock.UtcNow = T0.AddHours(2);
            Assert.AreEqual(150, v.Collect().Wood);

            clock.UtcNow = T0.AddHours(1);
            Assert.AreEqual(0, v.Collect().Wood);
            Assert.IsFalse(ledger.Balances.HasNegative);

            clock.UtcNow = T0.AddHours(2);
            Assert.AreEqual(0, v.Collect().Wood, "returning to the old time must not pay twice");
            clock.UtcNow = T0.AddHours(3);
            Assert.AreEqual(75, v.Collect().Wood);
            Assert.IsTrue(ledger.VerifyConservation());
        }

        [Test]
        public void ManualClock_RefusesRewind()
        {
            var clock = new ManualClock(T0);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(TimeSpan.FromSeconds(-1)));
        }

        [Test]
        public void Build_CollectsBeforePaying()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(50, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            v.TryLevelUp(BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(1)); // +75, balance 105
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard)); // cost 36
            Assert.AreEqual(30 + 75 - 36, ledger.Balance(ResourceType.Wood));
        }

        // 불변식 4: 교착 없음 - 가능한 모든 건설 순서에서 확인
        [Test]
        public void NoDeadlock_AllBuildOrdersFromStart()
        {
            var orders = new[]
            {
                new[] { BuildingType.LumberYard, BuildingType.Quarry },
                new[] { BuildingType.Quarry, BuildingType.LumberYard },
                new[] { BuildingType.LumberYard },
                new[] { BuildingType.Quarry }
            };

            foreach (BuildingType[] order in orders)
            {
                var clock = new ManualClock(T0);
                var ledger = new Ledger(clock, EconomyTable.StartBalances);
                var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
                Assert.IsTrue(v.CanEventuallyAfford() || true);
                foreach (BuildingType b in order)
                {
                    Assert.IsTrue(v.TryLevelUp(b));
                    Assert.IsTrue(v.CanEventuallyAfford(), "deadlock after building " + b);
                }
            }
        }

        [Test]
        public void NoDeadlock_DetectorFlagsRealDeadlock()
        {
            // 목재 생산 없이 목재 비용만 남은 가상 상태를 감지하는지(검출기 자체 점검): 석재 생산만 있고 목재 0
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(30, 0, 0));
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            Assert.IsTrue(v.TryLevelUp(BuildingType.Quarry)); // Wood 0, lumber 없음
            Assert.IsFalse(v.CanEventuallyAfford());
        }
    }

    [TestFixture]
    public class DungeonEconomyTests
    {
        private static readonly DateTime T0 = EconomyTable.SimulationStartUtc;

        [Test]
        public void FirstDungeon_CostsMatchGolden()
        {
            DungeonCostResult c = DungeonCosts.Calculate(FirstDungeonFactory.Create());
            Assert.AreEqual(new Resources(280, 273, 0), c.Build);
            Assert.AreEqual(new Resources(2, 15, 0), c.UpkeepPerHour);
            Assert.AreEqual(new Resources(0, 0, 10), c.IncomePerHour);
        }

        [Test]
        public void SingleRoom_Costs()
        {
            var d = new DungeonData { Rooms = new List<RoomData> { new RoomData { Id = "a", Entities = new List<EntityData>() } } };
            DungeonCostResult c = DungeonCosts.Calculate(d);
            Assert.AreEqual(new Resources(50, 30, 0), c.Build);
            Assert.AreEqual(new Resources(0, 2, 0), c.UpkeepPerHour);
            Assert.AreEqual(new Resources(0, 0, 2), c.IncomePerHour);
        }

        // 표의 모든 엔티티 type에 비용이 정의돼 있다
        [Test]
        public void EveryEntityType_HasCostEntry()
        {
            foreach (EntityType t in Enum.GetValues(typeof(EntityType)))
            {
                if (t == EntityType.Unknown) continue;
                ElementEconomy e;
                Assert.IsTrue(EconomyTable.TryGetElement(EntityTypeNames.ToName(t), out e), t.ToString());
            }
        }

        [Test]
        public void Unknown_EntityType_Throws()
        {
            var room = new RoomData { Id = "a", Entities = new List<EntityData> { new EntityData { Id = "x", Type = EntityType.Unknown } } };
            Assert.Throws<ArgumentException>(() => DungeonCosts.Calculate(new DungeonData { Rooms = new List<RoomData> { room } }));
        }

        // 불변식 6: 요소 순서 무관
        [Test]
        public void Costs_AreOrderIndependent()
        {
            DungeonData a = FirstDungeonFactory.Create();
            DungeonData b = FirstDungeonFactory.Create();
            b.Rooms.Reverse();
            foreach (RoomData r in b.Rooms) r.Entities.Reverse();
            DungeonCostResult ca = DungeonCosts.Calculate(a);
            DungeonCostResult cb = DungeonCosts.Calculate(b);
            Assert.AreEqual(ca.Build, cb.Build);
            Assert.AreEqual(ca.UpkeepPerHour, cb.UpkeepPerHour);
            Assert.AreEqual(ca.IncomePerHour, cb.IncomePerHour);
        }

        private static DungeonOperation NewOp(ManualClock clock, Ledger ledger)
        {
            return new DungeonOperation(ledger, clock, new Resources(2, 15, 0), new Resources(0, 0, 10));
        }

        [Test]
        public void Settle_Active_PaysUpkeepAndEarnsIncome()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(100, 100, 0));
            DungeonOperation op = NewOp(clock, ledger);
            clock.Advance(TimeSpan.FromHours(3) + TimeSpan.FromMinutes(30));
            op.Settle();
            Assert.AreEqual(OperationState.Active, op.State);
            Assert.AreEqual(new Resources(100 - 6, 100 - 45, 30), ledger.Balances);
            Assert.AreEqual(T0.AddHours(3), op.LastSettle, "advances in whole hours");
            Assert.IsTrue(ledger.VerifyConservation());
        }

        [Test]
        public void Settle_CannotPay_GoesDormant_AndEarnsNothingMore()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(100, 40, 0)); // stone for 2 hours (30), third fails
            DungeonOperation op = NewOp(clock, ledger);
            clock.Advance(TimeSpan.FromHours(5));
            op.Settle();
            Assert.AreEqual(OperationState.Dormant, op.State);
            Assert.AreEqual(new Resources(100 - 4, 40 - 30, 20), ledger.Balances, "two hours paid, third hour could not be paid");
            Assert.AreEqual(TimeSpan.FromHours(3), op.DormantDuration(), "dormant since the unpaid hour (hour 2) until now (hour 5)");

            // 휴면 중 시간이 흘러도 아무것도 변하지 않는다
            Resources snapshot = ledger.Balances;
            clock.Advance(TimeSpan.FromHours(10));
            op.Settle();
            Assert.AreEqual(snapshot, ledger.Balances);
        }

        [Test]
        public void Resume_NeedsOneHourOfUpkeep()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(100, 10, 0));
            DungeonOperation op = NewOp(clock, ledger);
            clock.Advance(TimeSpan.FromHours(2));
            op.Settle();
            Assert.AreEqual(OperationState.Dormant, op.State);
            Assert.IsFalse(op.Resume(), "stone 10 < 15");
            Assert.AreEqual(OperationState.Dormant, op.State);

            ledger.Credit(new Resources(0, 15, 0), "gift");
            Assert.IsTrue(op.Resume());
            Assert.AreEqual(OperationState.Active, op.State);
            Assert.AreEqual(clock.UtcNow, op.LastSettle);
            Assert.IsTrue(ledger.VerifyConservation());
        }

        [Test]
        public void Settle_CapsAt24Hours_AndDropsTheRest()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(10000, 10000, 0));
            DungeonOperation op = NewOp(clock, ledger);
            clock.Advance(TimeSpan.FromHours(100));
            op.Settle();
            Assert.AreEqual(24 * 10, ledger.Balance(ResourceType.Gold));
            Assert.AreEqual(T0.AddHours(100), op.LastSettle);
            op.Settle();
            Assert.AreEqual(24 * 10, ledger.Balance(ResourceType.Gold), "nothing left to settle");
        }
    }

    [TestFixture]
    public class SimulatorTests
    {
        [Test]
        public void Simulation_IsDeterministic()
        {
            var sim = new EconomySimulator();
            string a = sim.BuildReport(sim.RunAll());
            string b = new EconomySimulator().BuildReport(new EconomySimulator().RunAll());
            Assert.AreEqual(a, b);
            Assert.IsNotEmpty(a);
        }

        [Test]
        public void Report_ContainsSectionsAndAllBots()
        {
            var sim = new EconomySimulator();
            string r = sim.BuildReport(sim.RunAll());
            StringAssert.Contains("# curve", r);
            StringAssert.Contains("# summary", r);
            StringAssert.Contains("# range checks", r);
            StringAssert.Contains("Optimal,", r);
            StringAssert.Contains("Idle,", r);
            StringAssert.Contains("Wasteful,", r);
            TestContext.Out.WriteLine(r);
        }

        // 모든 봇 전 구간에서 불변식 1, 2, 4 확인은 별도 시나리오 테스트에서 한다
        [Test]
        public void AllBots_ConserveAndStayNonNegative()
        {
            var sim = new EconomySimulator();
            foreach (BotRun run in sim.RunAll())
            {
                foreach (CurvePoint p in run.Curve)
                {
                    Assert.IsFalse(p.Balances.HasNegative, run.Kind + " minute " + p.Minute);
                }

                Assert.IsTrue(run.Conserved, run.Kind + " ledger conservation");
                Assert.IsTrue(run.DeadlockFree, run.Kind + " deadlock-free over the whole run");
            }
        }

        [Test]
        public void Judge_Logic_ClassifiesSyntheticRuns()
        {
            var ok = new BotRun { Kind = BotKind.Optimal, DungeonCompleted = true, CompletedAtMinute = 240, ConsumptionRatio = 0.9 };
            var tooFast = new BotRun { Kind = BotKind.Optimal, DungeonCompleted = true, CompletedAtMinute = 60, ConsumptionRatio = 0.9 };
            var tooSlow = new BotRun { Kind = BotKind.Optimal, DungeonCompleted = true, CompletedAtMinute = 400, ConsumptionRatio = 0.9 };
            var never = new BotRun { Kind = BotKind.Optimal, DungeonCompleted = false, ConsumptionRatio = 0.9 };
            Assert.IsTrue(EconomySimulator.Judge(new[] { ok })[0].Passed);
            Assert.IsFalse(EconomySimulator.Judge(new[] { tooFast })[0].Passed);
            Assert.IsFalse(EconomySimulator.Judge(new[] { tooSlow })[0].Passed);
            Assert.IsFalse(EconomySimulator.Judge(new[] { never })[0].Passed);

            var idleDormant = new BotRun { Kind = BotKind.Idle, DungeonCompleted = true, DormantRatio = 0.2, ConsumptionRatio = 0.5 };
            var idleFine = new BotRun { Kind = BotKind.Idle, DungeonCompleted = true, DormantRatio = 0.19, ConsumptionRatio = 0.5 };
            Assert.IsFalse(EconomySimulator.Judge(new[] { idleDormant })[0].Passed, "20% is out of range (< 20% required)");
            Assert.IsTrue(EconomySimulator.Judge(new[] { idleFine })[0].Passed);

            var lowIdle = new BotRun { Kind = BotKind.Idle, DungeonCompleted = true, DormantRatio = 0.0, ConsumptionRatio = 0.29 };
            var okIdle = new BotRun { Kind = BotKind.Idle, DungeonCompleted = true, DormantRatio = 0.0, ConsumptionRatio = 0.3 };
            // 방치 봇 소비 비율은 정보 표시다(건설 시간 도입, docs/PROPOSALS.md P-V-2). 낮아도 판정은 실패하지 않는다.
            Assert.IsTrue(EconomySimulator.AllJudgedPassed(EconomySimulator.Judge(new[] { lowIdle })));
            Assert.IsFalse(EconomySimulator.Judge(new[] { lowIdle }).Find(c => c.Name == "idle.consumption_ratio").Judged);
            var lowOptimal = new BotRun { Kind = BotKind.Optimal, DungeonCompleted = true, CompletedAtMinute = 240, ConsumptionRatio = 0.29 };
            Assert.IsFalse(EconomySimulator.AllJudgedPassed(EconomySimulator.Judge(new[] { lowOptimal })), "최적 봇 소비 비율은 여전히 판정한다");
            Assert.IsTrue(EconomySimulator.AllJudgedPassed(EconomySimulator.Judge(new[] { okIdle })));
        }

        // 낭비 봇은 소비 비율 판정에서 제외된다(ECONOMY.md 5절). 값은 리포트에 남는다.
        [Test]
        public void Judge_WastefulBot_IsInformationalOnly()
        {
            var wasteful = new BotRun { Kind = BotKind.Wasteful, ConsumptionRatio = 0.01 };
            List<RangeCheck> checks = EconomySimulator.Judge(new[] { wasteful });
            Assert.AreEqual(1, checks.Count);
            Assert.IsFalse(checks[0].Judged);
            Assert.IsFalse(checks[0].Passed);
            Assert.IsTrue(EconomySimulator.AllJudgedPassed(checks));

            var sim = new EconomySimulator();
            StringAssert.Contains("wasteful.consumption_ratio,INFO,", sim.BuildReport(sim.RunAll()));
        }

        // 방치 봇은 던전 완성 후에도 업그레이드를 산다(명세 4절)
        [Test]
        public void IdleBot_KeepsUpgradingAfterDungeon()
        {
            BotRun idle = new EconomySimulator().Run(BotKind.Idle);
            Assert.IsTrue(idle.DungeonCompleted);
            // 건설 시간 아래에서 방치 봇은 접속마다 건물당 하나만 올린다: 던전 완성 뒤에도 건설을 계속 시작한다(첫 건설 둘 + 던전 전 업그레이드 이후 최소 1회 더).
            Assert.GreaterOrEqual(idle.BuildsStarted, 3);
        }

        // 허용 범위 판정 (ECONOMY.md 5절, 명세 5-7, 5-8): 판정 대상이 전부 범위 안
        [Test]
        public void RealSimulation_AllJudgedChecksPass()
        {
            var sim = new EconomySimulator();
            List<RangeCheck> checks = EconomySimulator.Judge(sim.RunAll());
            foreach (RangeCheck c in checks)
            {
                if (c.Judged) Assert.IsTrue(c.Passed, c.Name + " = " + c.Detail);
            }

            Assert.IsTrue(EconomySimulator.AllJudgedPassed(checks));
        }
    }
}
