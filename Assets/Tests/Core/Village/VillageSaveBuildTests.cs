using System;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Tests.Village
{
    /// <summary>마을 저장 v3: 건설 종료 시각(docs/specs/_archive/village-build-time.md §4.3, §6 S1~S4).</summary>
    [TestFixture]
    public class VillageSaveBuildTests
    {
        private static readonly DateTime T0 = EconomyTable.SimulationStartUtc;

        private static string Json(string version, string lumberEnd, string quarryEnd, string lumberLevel = "1", string quarryLevel = "0")
        {
            string Field(string end) { return end == null ? "" : ",\n      \"buildEndUtc\": " + end; }
            return "{\n  \"schemaVersion\": " + version + ",\n" +
                   "  \"balances\": { \"wood\": 5, \"stone\": 0, \"gold\": 0 },\n" +
                   "  \"buildings\": {\n" +
                   "    \"lumberYard\": { \"level\": " + lumberLevel + ", \"carry\": 0" + Field(lumberEnd).Replace("\n      ", " ") + " },\n" +
                   "    \"quarry\": { \"level\": " + quarryLevel + ", \"carry\": 0" + Field(quarryEnd).Replace("\n      ", " ") + " }\n" +
                   "  },\n" +
                   "  \"lastCollectUtc\": \"2026-01-01T00:00:00Z\"" +
                   (version == "2" || version == "3" || version == "4" ? ",\n  \"dungeonOrder\": [],\n  \"dungeons\": {}" : "") +
                   "\n}\n";
        }

        // S1
        [Test]
        public void RoundTrip_WithAndWithoutBuild()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(1000, 1000, 0));
            var v = new VillageModel(ledger, clock);
            Assert.IsTrue(v.TryStartBuild(BuildingType.Quarry));

            string text = VillageSave.Write(ledger.Balances, v.Snapshot());
            Resources balances;
            VillageSnapshot snap;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(text, out balances, out snap));
            Assert.AreEqual(T0.AddSeconds(60), snap.BuildEndUtc(BuildingType.Quarry));
            Assert.IsNull(snap.BuildEndUtc(BuildingType.LumberYard));

            VillageModel restored = VillageModel.Restore(new Ledger(clock, balances), clock, snap);
            Assert.AreEqual(BuildPhase.Building, restored.Phase(BuildingType.Quarry));
            Assert.AreEqual(v.BuildEndUtc(BuildingType.Quarry), restored.BuildEndUtc(BuildingType.Quarry));
            Assert.AreEqual(text, VillageSave.Write(balances, restored.Snapshot()));

            clock.Advance(TimeSpan.FromSeconds(60));
            Assert.AreEqual(BuildPhase.Ready, restored.Phase(BuildingType.Quarry), "저장 파일을 다시 읽어도 완료 대기가 된다");

            // 건설 없음
            var none = new VillageModel(new Ledger(clock, Resources.Zero), clock);
            string text2 = VillageSave.Write(Resources.Zero, none.Snapshot());
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(text2, out balances, out snap));
            Assert.IsNull(snap.BuildEndUtc(BuildingType.Quarry));
        }

        // S2
        [Test]
        public void OlderVersions_ReadAsNoBuild()
        {
            Resources balances;
            VillageSnapshot snap;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Json("1", null, null), out balances, out snap));
            Assert.IsNull(snap.BuildEndUtc(BuildingType.LumberYard));
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Json("2", null, null), out balances, out snap));
            Assert.IsNull(snap.BuildEndUtc(BuildingType.Quarry));
            Assert.AreEqual(1, snap.Level(BuildingType.LumberYard));
        }

        // S3
        [Test]
        public void V3_Rejections()
        {
            Resources balances;
            VillageSnapshot snap;
            string end = "\"2026-01-01T00:01:00Z\"";

            Assert.AreEqual(VillageSaveError.Malformed, VillageSave.TryRead(Json("3", null, null), out balances, out snap), "필드 없음");
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Json("3", "null", end), out balances, out snap));
            Assert.AreEqual(VillageSaveError.BadTime, VillageSave.TryRead(Json("3", "null", "\"yesterday\""), out balances, out snap));
            Assert.AreEqual(VillageSaveError.Malformed, VillageSave.TryRead(Json("3", "null", "5"), out balances, out snap), "시각도 null도 아님");
            Assert.AreEqual(VillageSaveError.OutOfRange, VillageSave.TryRead(Json("3", end, "null", lumberLevel: "10"), out balances, out snap), "최대 레벨 건설");
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(Json("3", end, end), out balances, out snap), "건물 2종이 동시에 건설 중(한도 2)");
            Assert.AreEqual(VillageSaveError.UnsupportedVersion, VillageSave.TryRead(Json("4", "null", "null"), out balances, out snap));
            Assert.IsNull(snap);
        }

        [Test]
        public void FarFutureEnd_IsNotAnError()
        {
            Resources balances;
            VillageSnapshot snap;
            Assert.AreEqual(VillageSaveError.None,
                VillageSave.TryRead(Json("3", "null", "\"2999-01-01T00:00:00Z\""), out balances, out snap));
        }

        [Test]
        public void Snapshot_Validity_ForBuildEnds()
        {
            var levels = new[] { 10, 0 };
            var ends = new DateTime?[] { T0, null };
            Assert.IsFalse(new VillageSnapshot(levels, new long[2], T0, ends).IsValid());
            Assert.AreEqual(EconomyTable.MaxConcurrentBuilds >= 2, new VillageSnapshot(new[] { 1, 1 }, new long[2], T0, new DateTime?[] { T0, T0 }).IsValid());
            Assert.IsTrue(new VillageSnapshot(new[] { 1, 1 }, new long[2], T0, new DateTime?[] { T0, null }).IsValid());
            Assert.Throws<ArgumentException>(() => new VillageSnapshot(new[] { 1, 1 }, new long[2], T0, new DateTime?[1]));
        }
    }
}
