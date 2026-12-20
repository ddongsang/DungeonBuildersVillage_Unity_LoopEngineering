using System;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Tests.Village
{
    /// <summary>마을 미수령 조회, 스냅샷/복원, 저장 파일 (docs/specs/_archive/village-economy.md §4.1, §4.2, §5 조건 2~5, §6).</summary>
    [TestFixture]
    public class VillageSaveTests
    {
        private static readonly DateTime T0 = EconomyTable.SimulationStartUtc;

        private static VillageModel NewVillage(ManualClock clock, out Ledger ledger)
        {
            ledger = new Ledger(clock, EconomyTable.StartBalances);
            return new VillageModel(ledger, clock, BuildTimeTable.Instant);
        }

        private static string Normalize(string s)
        {
            return s.Replace("\r\n", "\n");
        }

        // ---- 미수령 조회 (조건 3) ----

        [Test]
        public void Pending_MatchesCollect_AndHasNoSideEffects()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard));
            Assert.IsTrue(v.TryLevelUp(BuildingType.Quarry));
            clock.Advance(TimeSpan.FromMinutes(137) + TimeSpan.FromSeconds(11));

            int txBefore = ledger.Transactions.Count;
            Resources balanceBefore = ledger.Balances;
            Resources pending = v.PendingProduction();
            Assert.AreEqual(pending, v.PendingProduction(), "두 번 불러도 같다");
            Assert.AreEqual(txBefore, ledger.Transactions.Count);
            Assert.AreEqual(balanceBefore, ledger.Balances);
            Assert.IsFalse(pending.IsZero);

            Assert.AreEqual(pending, v.Collect());
            Assert.AreEqual(Resources.Zero, v.PendingProduction(), "수령 직후에는 0");
        }

        [Test]
        public void Pending_RespectsOfflineCap_AndBackwardClock()
        {
            var clock = new RewindableClockForVillage(T0);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var v = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard));

            clock.UtcNow = T0.AddHours(EconomyTable.OfflineCapHours * 3);
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour[0] * EconomyTable.OfflineCapHours, v.PendingProduction().Wood);

            clock.UtcNow = T0.AddHours(-5);
            Assert.AreEqual(Resources.Zero, v.PendingProduction());
        }

        // ---- 레벨업 가능 판정 (§4.5) ----

        [Test]
        public void CanStartBuild_CountsPending_AndMatchesTryStartBuild()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard)); // 50 - 20 = 30
            Assert.IsTrue(v.CanStartBuild(BuildingType.Quarry));     // 30 >= 30
            Assert.IsTrue(v.TryLevelUp(BuildingType.Quarry));     // 0
            Assert.IsFalse(v.CanStartBuild(BuildingType.LumberYard), "Wood 0 < 36");

            // L1 벌목장 75/h: 36을 모으려면 28.8분. 29분 뒤에는 잔액 0이어도 미수령으로 낼 수 있다.
            clock.Advance(TimeSpan.FromMinutes(28));
            Assert.IsFalse(v.CanStartBuild(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromMinutes(1));
            int txBefore = ledger.Transactions.Count;
            Assert.IsTrue(v.CanStartBuild(BuildingType.LumberYard));
            Assert.AreEqual(txBefore, ledger.Transactions.Count, "판정은 원장을 바꾸지 않는다");
            Assert.AreEqual(0, ledger.Balance(ResourceType.Wood));
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard));
        }

        [Test]
        public void CanStartBuild_FalseAtMaxLevel()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(1000000, 0, 0));
            var snap = new VillageSnapshot(new[] { EconomyTable.MaxBuildingLevel, 0 }, new long[2], T0);
            var v = VillageModel.Restore(ledger, clock, snap, BuildTimeTable.Instant);
            Assert.IsFalse(v.CanStartBuild(BuildingType.LumberYard));
            Assert.IsTrue(v.CanStartBuild(BuildingType.Quarry));
        }

        // ---- 스냅샷/복원과 저장 왕복 (조건 2) ----

        [Test]
        public void SaveRoundTrip_RestoresLevelsCarryTimeAndBalances()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Assert.IsTrue(v.TryLevelUp(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromSeconds(1234));
            v.Collect();

            VillageSnapshot snap = v.Snapshot();
            string json = VillageSave.Write(ledger.Balances, snap);

            Resources balances;
            VillageSnapshot read;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(json, out balances, out read));
            Assert.AreEqual(ledger.Balances, balances);

            var restored = VillageModel.Restore(new Ledger(clock, balances), clock, read, BuildTimeTable.Instant);
            VillageSnapshot again = restored.Snapshot();
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                var type = (BuildingType)i;
                Assert.AreEqual(snap.Level(type), again.Level(type), "level " + type);
                Assert.AreEqual(snap.Carry(type), again.Carry(type), "carry " + type);
            }

            Assert.AreEqual(snap.LastCollectUtc, again.LastCollectUtc);
            Assert.AreEqual(DateTimeKind.Utc, again.LastCollectUtc.Kind);
            Assert.AreEqual(Normalize(json), Normalize(VillageSave.Write(balances, again)), "다시 쓰면 같은 문자열");
        }

        [Test]
        public void SaveRoundTrip_KeepsSubSecondTime()
        {
            var clock = new ManualClock(T0.AddTicks(1234567));
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            Resources balances;
            VillageSnapshot read;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(VillageSave.Write(ledger.Balances, v.Snapshot()), out balances, out read));
            Assert.AreEqual(T0.AddTicks(1234567), read.LastCollectUtc);
        }

        [Test]
        public void Write_NewVillage_MatchesGolden()
        {
            var clock = new ManualClock(T0);
            Ledger ledger;
            VillageModel v = NewVillage(clock, out ledger);
            const string golden =
                "{\n" +
                "  \"schemaVersion\": 3,\n" +
                "  \"balances\": {\n" +
                "    \"wood\": 50,\n" +
                "    \"stone\": 0,\n" +
                "    \"gold\": 0\n" +
                "  },\n" +
                "  \"buildings\": {\n" +
                "    \"lumberYard\": {\n" +
                "      \"level\": 0,\n" +
                "      \"carry\": 0,\n" +
                "      \"buildEndUtc\": null\n" +
                "    },\n" +
                "    \"quarry\": {\n" +
                "      \"level\": 0,\n" +
                "      \"carry\": 0,\n" +
                "      \"buildEndUtc\": null\n" +
                "    }\n" +
                "  },\n" +
                "  \"lastCollectUtc\": \"2026-01-01T00:00:00Z\",\n" +
                "  \"dungeonOrder\": [],\n" +
                "  \"dungeons\": {}\n" +
                "}\n";
            Assert.AreEqual(golden, Normalize(VillageSave.Write(ledger.Balances, v.Snapshot())));
        }

        [Test]
        public void Restore_OutOfRangeSnapshot_Throws()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, Resources.Zero);
            var badLevel = new VillageSnapshot(new[] { EconomyTable.MaxBuildingLevel + 1, 0 }, new long[2], T0);
            var badCarry = new VillageSnapshot(new[] { 1, 0 }, new[] { EconomyTable.SecondsPerHour, 0L }, T0);
            Assert.Throws<ArgumentException>(() => VillageModel.Restore(ledger, clock, badLevel, BuildTimeTable.Instant));
            Assert.Throws<ArgumentException>(() => VillageModel.Restore(ledger, clock, badCarry, BuildTimeTable.Instant));
        }

        [Test]
        public void Snapshot_IsCopy()
        {
            var levels = new[] { 1, 2 };
            var snap = new VillageSnapshot(levels, new long[2], T0);
            levels[0] = 9;
            Assert.AreEqual(1, snap.Level(BuildingType.LumberYard));
        }

        // ---- 결정성: 저장/복원을 낀 분할 수령 (조건 5) ----

        [Test]
        public void SplitCollectWithSaveRestore_EqualsSingleCollect()
        {
            // 한 번에 수령
            var clockA = new ManualClock(T0);
            Ledger ledgerA;
            VillageModel a = NewVillage(clockA, out ledgerA);
            Assert.IsTrue(a.TryLevelUp(BuildingType.LumberYard));
            Assert.IsTrue(a.TryLevelUp(BuildingType.Quarry));
            clockA.Advance(TimeSpan.FromSeconds(7 * 3600 + 1999));
            Resources single = a.Collect();

            // 같은 시작에서 불규칙한 간격으로 수령하고 매번 저장/복원
            var clockB = new ManualClock(T0);
            Ledger ledgerB;
            VillageModel b = NewVillage(clockB, out ledgerB);
            Assert.IsTrue(b.TryLevelUp(BuildingType.LumberYard));
            Assert.IsTrue(b.TryLevelUp(BuildingType.Quarry));
            Resources start = ledgerB.Balances;
            long[] steps = { 1, 59, 61, 3599, 3601, 7 * 3600 + 1999 - (1 + 59 + 61 + 3599 + 3601) };
            Resources balances = ledgerB.Balances;
            VillageModel current = b;
            foreach (long s in steps)
            {
                clockB.Advance(TimeSpan.FromSeconds(s));
                current.Collect();
                string json = VillageSave.Write(ledgerB.Balances, current.Snapshot());
                VillageSnapshot snap;
                Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(json, out balances, out snap));
                ledgerB = new Ledger(clockB, balances);
                current = VillageModel.Restore(ledgerB, clockB, snap, BuildTimeTable.Instant);
            }

            Assert.AreEqual(single, ledgerB.Balances - start);
            Assert.AreEqual(ledgerA.Balances, ledgerB.Balances);
        }

        [Test]
        public void ConservationHoldsWithinSessionAfterRestore()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(500, 0, 0));
            var snap = new VillageSnapshot(new[] { 2, 1 }, new long[] { 100, 3599 }, T0);
            var v = VillageModel.Restore(ledger, clock, snap, BuildTimeTable.Instant);
            clock.Advance(TimeSpan.FromHours(3));
            v.Collect();
            Assert.IsTrue(v.TryLevelUp(BuildingType.Quarry));
            Assert.IsTrue(ledger.VerifyConservation());
            Assert.IsFalse(ledger.Balances.HasNegative);
        }

        // ---- 잘못된 저장 파일 (조건 4, §6) ----

        private static string Valid(string wood = "50", string level = "0", string carry = "0", string version = "1",
            string time = "\"2026-01-01T00:00:00Z\"", bool withBuildings = true)
        {
            string buildings = withBuildings
                ? ", \"buildings\": { \"lumberYard\": { \"level\": " + level + ", \"carry\": " + carry + " }, \"quarry\": { \"level\": 0, \"carry\": 0 } }"
                : string.Empty;
            return "{ \"schemaVersion\": " + version + ", \"balances\": { \"wood\": " + wood + ", \"stone\": 0, \"gold\": 0 }" +
                   buildings + ", \"lastCollectUtc\": " + time + " }";
        }

        [Test]
        public void ValidHandWritten_Reads()
        {
            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Valid(level: "3", carry: "12"), out b, out s));
            Assert.AreEqual(3, s.Level(BuildingType.LumberYard));
            Assert.AreEqual(12, s.Carry(BuildingType.LumberYard));
            Assert.AreEqual(new Resources(50, 0, 0), b);
        }

        [Test]
        public void UnknownFields_AreIgnored()
        {
            string json = Valid().Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"extra\": { \"a\": [1, 2] },");
            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(json, out b, out s));
        }

        [Test]
        public void FutureLastCollect_IsNotAnError()
        {
            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Valid(time: "\"2099-01-01T00:00:00Z\""), out b, out s));
        }

        [TestCase("", VillageSaveError.Malformed, TestName = "Bad_Empty")]
        [TestCase("[]", VillageSaveError.Malformed, TestName = "Bad_Array")]
        [TestCase("{ \"schemaVersion\": 1", VillageSaveError.Malformed, TestName = "Bad_Truncated")]
        [TestCase("not json", VillageSaveError.Malformed, TestName = "Bad_NotJson")]
        public void BadText_IsRejected(string json, VillageSaveError expected)
        {
            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(expected, VillageSave.TryRead(json, out b, out s));
            Assert.IsNull(s);
            Assert.AreEqual(Resources.Zero, b);
        }

        [Test]
        public void Bad_Version4() { AssertRejected(Valid(version: "4"), VillageSaveError.UnsupportedVersion); }

        [Test]
        public void Bad_VersionString() { AssertRejected(Valid(version: "\"1\""), VillageSaveError.Malformed); }

        [Test]
        public void Bad_Level11() { AssertRejected(Valid(level: "11"), VillageSaveError.OutOfRange); }

        [Test]
        public void Bad_LevelNegative() { AssertRejected(Valid(level: "-1"), VillageSaveError.OutOfRange); }

        [Test]
        public void Bad_LevelFloat() { AssertRejected(Valid(level: "1.5"), VillageSaveError.Malformed); }

        [Test]
        public void Bad_Carry3600() { AssertRejected(Valid(carry: "3600"), VillageSaveError.OutOfRange); }

        [Test]
        public void Bad_WoodNegative() { AssertRejected(Valid(wood: "-1"), VillageSaveError.OutOfRange); }

        [Test]
        public void Bad_WoodHuge() { AssertRejected(Valid(wood: "99999999999999999999999"), VillageSaveError.OutOfRange); }

        [Test]
        public void Bad_TimeText() { AssertRejected(Valid(time: "\"어제\""), VillageSaveError.BadTime); }

        [Test]
        public void Bad_TimeWithoutZone() { AssertRejected(Valid(time: "\"2026-01-01T00:00:00\""), VillageSaveError.BadTime); }

        [Test]
        public void Bad_TimeNumber() { AssertRejected(Valid(time: "0"), VillageSaveError.Malformed); }

        [Test]
        public void Bad_BuildingsMissing() { AssertRejected(Valid(withBuildings: false), VillageSaveError.Malformed); }

        [Test]
        public void Bad_TooLong()
        {
            AssertRejected(Valid() + new string(' ', VillageSave.MaxLength), VillageSaveError.Malformed);
        }

        [Test]
        public void Bad_TooDeep()
        {
            string deep = new string('[', 50) + new string(']', 50);
            AssertRejected(Valid().Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"x\": " + deep + ","), VillageSaveError.Malformed);
        }

        [Test]
        public void Bad_TrailingValue() { AssertRejected(Valid() + " {}", VillageSaveError.Malformed); }

        /// <summary>한도를 넘는 잔액은 깎아서 읽고, 마을은 유지되며, 수령에서 예외가 나지 않는다.</summary>
        [Test]
        public void HugeBalance_IsClamped_AndCollectIsSafe()
        {
            string json = VillageSave.Write(new Resources(long.MaxValue, long.MaxValue, long.MaxValue), LumberLevel1());

            Resources balances;
            VillageSnapshot snapshot;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(json, out balances, out snapshot));
            Assert.AreEqual(new Resources(VillageSave.MaxBalance, VillageSave.MaxBalance, VillageSave.MaxBalance), balances);
            Assert.AreEqual(1, snapshot.Level(BuildingType.LumberYard));

            var clock = new ManualClock(T0);
            var village = VillageModel.Restore(new Ledger(clock, balances), clock, snapshot);
            clock.Advance(TimeSpan.FromHours(1));
            Assert.DoesNotThrow(() => village.Collect());
        }

        [Test]
        public void Collect_CreditFails_KeepsPendingProduction()
        {
            var clock = new ManualClock(T0);
            var village = VillageModel.Restore(new Ledger(clock, new Resources(long.MaxValue, 0, 0)), clock, LumberLevel1());
            clock.Advance(TimeSpan.FromHours(1));
            Resources pending = village.PendingProduction();

            Assert.Throws<OverflowException>(() => village.Collect());

            Assert.AreEqual(pending, village.PendingProduction());
            Assert.AreEqual(T0, village.Snapshot().LastCollectUtc);
        }

        private static VillageSnapshot LumberLevel1()
        {
            var levels = new int[VillageModel.BuildingCount];
            levels[(int)BuildingType.LumberYard] = 1;
            return new VillageSnapshot(levels, new long[VillageModel.BuildingCount], T0,
                new DateTime?[VillageModel.BuildingCount]);
        }

        private static void AssertRejected(string json, VillageSaveError expected)
        {
            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(expected, VillageSave.TryRead(json, out b, out s));
            Assert.IsNull(s);
            Assert.AreEqual(Resources.Zero, b);
        }
    }

    /// <summary>되감을 수 있는 시계(ManualClock은 되감기를 거부한다).</summary>
    internal sealed class RewindableClockForVillage : IClock
    {
        public DateTime UtcNow { get; set; }

        public RewindableClockForVillage(DateTime start)
        {
            UtcNow = start;
        }
    }
}
