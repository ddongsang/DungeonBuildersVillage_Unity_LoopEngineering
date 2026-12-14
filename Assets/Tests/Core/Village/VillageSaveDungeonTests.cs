using System;
using System.Collections.Generic;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Tests.Village
{
    /// <summary>저장 파일 버전 2의 던전 운영 상태(docs/specs/_archive/dungeon-operation.md §4.6, §6).</summary>
    [TestFixture]
    public class VillageSaveDungeonTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static VillageSnapshot Village()
        {
            return new VillageSnapshot(new[] { 1, 1 }, new long[2], T0);
        }

        private static KeyValuePair<string, OperationSnapshot> Entry(string key, OperationSnapshot state)
        {
            return new KeyValuePair<string, OperationSnapshot>(key, state);
        }

        [Test]
        public void RoundTrip_KeepsOrderAndStates()
        {
            var dungeons = new List<KeyValuePair<string, OperationSnapshot>>
            {
                Entry("zeta", new OperationSnapshot(true, T0.AddHours(5), T0.AddHours(3).AddTicks(1234567), 120)),
                Entry("alpha", new OperationSnapshot(false, T0.AddTicks(7), null, 0))
            };
            string json = VillageSave.Write(new Resources(1, 2, 3), Village(), dungeons);

            Resources b;
            VillageSnapshot s;
            List<KeyValuePair<string, OperationSnapshot>> read;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(json, out b, out s, out read));

            Assert.AreEqual(2, read.Count);
            Assert.AreEqual("zeta", read[0].Key, "priority order, not key order");
            Assert.AreEqual("alpha", read[1].Key);
            Assert.IsTrue(read[0].Value.Dormant);
            Assert.AreEqual(T0.AddHours(5), read[0].Value.LastSettleUtc);
            Assert.AreEqual(T0.AddHours(3).AddTicks(1234567), read[0].Value.DormantSinceUtc);
            Assert.AreEqual(120, read[0].Value.DormantSeconds);
            Assert.IsFalse(read[1].Value.Dormant);
            Assert.IsNull(read[1].Value.DormantSinceUtc);
            Assert.AreEqual(json, VillageSave.Write(b, s, read), "writing again gives the same text");
        }

        [Test]
        public void Version1_ReadsAsNoDungeons()
        {
            string v1 = "{ \"schemaVersion\": 1, \"balances\": { \"wood\": 5, \"stone\": 0, \"gold\": 0 }, \"buildings\": " +
                        "{ \"lumberYard\": { \"level\": 1, \"carry\": 0 }, \"quarry\": { \"level\": 0, \"carry\": 0 } }, " +
                        "\"lastCollectUtc\": \"2026-01-01T00:00:00Z\", \"dungeons\": \"ignored in v1\" }";
            Resources b;
            VillageSnapshot s;
            List<KeyValuePair<string, OperationSnapshot>> read;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(v1, out b, out s, out read));
            Assert.AreEqual(0, read.Count);
            Assert.AreEqual(5, b.Wood);
        }

        private const string Active = "{ \"state\": \"active\", \"lastSettleUtc\": \"2026-01-01T00:00:00Z\", \"dormantSinceUtc\": null, \"dormantSeconds\": 0 }";

        private static string V2(string order, string dungeons)
        {
            return "{ \"schemaVersion\": 2, \"balances\": { \"wood\": 5, \"stone\": 0, \"gold\": 0 }, \"buildings\": " +
                   "{ \"lumberYard\": { \"level\": 1, \"carry\": 0 }, \"quarry\": { \"level\": 0, \"carry\": 0 } }, " +
                   "\"lastCollectUtc\": \"2026-01-01T00:00:00Z\", \"dungeonOrder\": " + order + ", \"dungeons\": " + dungeons + " }";
        }

        private static void AssertRejected(string json, VillageSaveError expected)
        {
            Resources b;
            VillageSnapshot s;
            List<KeyValuePair<string, OperationSnapshot>> read;
            Assert.AreEqual(expected, VillageSave.TryRead(json, out b, out s, out read), json);
            Assert.IsNull(s);
            Assert.AreEqual(Resources.Zero, b);
            Assert.AreEqual(0, read.Count);
            // 던전이 필요 없는 읽기도 똑같이 거부한다
            Assert.AreEqual(expected, VillageSave.TryRead(json, out b, out s));
        }

        [Test]
        public void ValidHandWritten_Reads()
        {
            Resources b;
            VillageSnapshot s;
            List<KeyValuePair<string, OperationSnapshot>> read;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(V2("[\"a\"]", "{ \"a\": " + Active + " }"), out b, out s, out read));
            Assert.AreEqual(1, read.Count);
        }

        [Test]
        public void Bad_ShapeAndKeys()
        {
            string a = "{ \"a\": " + Active + " }";
            AssertRejected(V2("[]", "[]"), VillageSaveError.Malformed);
            AssertRejected(V2("{}", "{}"), VillageSaveError.Malformed);
            AssertRejected(V2("[]", a), VillageSaveError.Malformed);
            AssertRejected(V2("[\"a\"]", "{}"), VillageSaveError.Malformed);
            AssertRejected(V2("[\"b\"]", a), VillageSaveError.Malformed);
            AssertRejected(V2("[\"a\", \"a\"]", "{ \"a\": " + Active + ", \"b\": " + Active + " }"), VillageSaveError.Malformed);
            AssertRejected(V2("[1]", a), VillageSaveError.Malformed);
            AssertRejected(V2("[\"../x\"]", "{ \"../x\": " + Active + " }"), VillageSaveError.Malformed);
            AssertRejected(V2("[\"a\"]", "{ \"a\": 1 }"), VillageSaveError.Malformed);
            AssertRejected(V2("[\"a\"]", "{ \"a\": " + Active + " }").Replace("\"dungeonOrder\": [\"a\"], ", ""), VillageSaveError.Malformed);
        }

        [TestCase("\"state\": \"sleeping\"", "state", VillageSaveError.Malformed, TestName = "Bad_State")]
        [TestCase("\"lastSettleUtc\": \"어제\"", "lastSettleUtc", VillageSaveError.BadTime, TestName = "Bad_SettleTime")]
        [TestCase("\"dormantSeconds\": -1", "dormantSeconds", VillageSaveError.OutOfRange, TestName = "Bad_DormantNegative")]
        [TestCase("\"dormantSeconds\": 99999999999999999999999", "dormantSeconds", VillageSaveError.OutOfRange, TestName = "Bad_DormantHuge")]
        [TestCase("\"dormantSeconds\": 9223372036854775807", "dormantSeconds", VillageSaveError.OutOfRange, TestName = "Bad_DormantOverTimeSpan")]
        [TestCase("\"dormantSeconds\": 1.5", "dormantSeconds", VillageSaveError.Malformed, TestName = "Bad_DormantFraction")]
        public void Bad_Field(string replacement, string field, VillageSaveError expected)
        {
            var fields = new Dictionary<string, string>
            {
                { "state", "\"state\": \"active\"" },
                { "lastSettleUtc", "\"lastSettleUtc\": \"2026-01-01T00:00:00Z\"" },
                { "dormantSeconds", "\"dormantSeconds\": 0" }
            };
            string node = Active.Replace(fields[field], replacement);
            Assert.AreNotEqual(Active, node, "the replacement must hit");
            AssertRejected(V2("[\"a\"]", "{ \"a\": " + node + " }"), expected);
        }

        [Test]
        public void Bad_DormantWithoutSince()
        {
            string node = Active.Replace("\"active\"", "\"dormant\"");
            AssertRejected(V2("[\"a\"]", "{ \"a\": " + node + " }"), VillageSaveError.Malformed);
        }

        [Test]
        public void Write_RejectsBadKeysAndDuplicates()
        {
            var state = new OperationSnapshot(false, T0, null, 0);
            Assert.Throws<ArgumentException>(() => VillageSave.Write(Resources.Zero, Village(),
                new[] { Entry("../x", state) }));
            Assert.Throws<ArgumentException>(() => VillageSave.Write(Resources.Zero, Village(),
                new[] { Entry("a", state), Entry("a", state) }));
            Assert.Throws<ArgumentException>(() => VillageSave.Write(Resources.Zero, Village(),
                new[] { Entry("a", new OperationSnapshot(true, T0, null, 0)) }));
        }
    }
}
