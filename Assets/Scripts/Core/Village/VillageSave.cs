using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using DBV.Core.Economy;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DBV.Core.Village
{
    public enum VillageSaveError
    {
        None = 0,

        /// <summary>JSON이 아니거나, 필드가 없거나, 형이 맞지 않는다.</summary>
        Malformed,

        /// <summary>schemaVersion이 지원하는 값이 아니다.</summary>
        UnsupportedVersion,

        /// <summary>레벨, carry, 잔액이 허용 범위 밖이다.</summary>
        OutOfRange,

        /// <summary>lastCollectUtc를 UTC 시각으로 읽을 수 없다.</summary>
        BadTime
    }

    /// <summary>
    /// 마을 저장 파일(docs/specs/_archive/village-economy.md §4.2). 로컬 파일이지만 손상과 손 편집을 가정하고 읽을 때 검사한다.
    /// 모르는 필드는 무시한다 [임시]. 미래 시각의 lastCollectUtc는 오류가 아니다(시계가 따라잡을 때까지 생산 0).
    /// </summary>
    public static class VillageSave
    {
        public const int SchemaVersion = 1;

        /// <summary>이보다 긴 문자열은 읽지 않는다(Malformed).</summary>
        public const int MaxLength = 64 * 1024;

        private const int MaxDepth = 8;
        private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

        private static readonly string[] BuildingKeys = { "lumberYard", "quarry" }; // BuildingType 순서

        public static string Write(Resources balances, VillageSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            var buildings = new JObject();
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                var type = (BuildingType)i;
                buildings[BuildingKeys[i]] = new JObject
                {
                    ["level"] = snapshot.Level(type),
                    ["carry"] = snapshot.Carry(type)
                };
            }

            var root = new JObject
            {
                ["schemaVersion"] = SchemaVersion,
                ["balances"] = new JObject
                {
                    ["wood"] = balances.Wood,
                    ["stone"] = balances.Stone,
                    ["gold"] = balances.Gold
                },
                ["buildings"] = buildings,
                ["lastCollectUtc"] = snapshot.LastCollectUtc.ToString(TimeFormat, CultureInfo.InvariantCulture)
            };

            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented })
            {
                root.WriteTo(writer);
            }

            return text.ToString() + "\n";
        }

        public static VillageSaveError TryRead(string json, out Resources balances, out VillageSnapshot snapshot)
        {
            balances = Resources.Zero;
            snapshot = null;
            if (string.IsNullOrEmpty(json) || json.Length > MaxLength) return VillageSaveError.Malformed;

            JObject root;
            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.FloatParseHandling = FloatParseHandling.Decimal;
                    reader.MaxDepth = MaxDepth;
                    root = JToken.ReadFrom(reader) as JObject;
                    if (root == null || reader.Read()) return VillageSaveError.Malformed; // 뒤에 다른 값이 붙어 있으면 거부
                }
            }
            catch (JsonException)
            {
                return VillageSaveError.Malformed;
            }

            long version;
            VillageSaveError error = ReadInteger(root, "schemaVersion", out version);
            if (error != VillageSaveError.None) return error;
            if (version != SchemaVersion) return VillageSaveError.UnsupportedVersion;

            JObject balanceNode = root["balances"] as JObject;
            JObject buildingNode = root["buildings"] as JObject;
            if (balanceNode == null || buildingNode == null) return VillageSaveError.Malformed;

            long wood, stone, gold;
            if ((error = ReadInteger(balanceNode, "wood", out wood)) != VillageSaveError.None) return error;
            if ((error = ReadInteger(balanceNode, "stone", out stone)) != VillageSaveError.None) return error;
            if ((error = ReadInteger(balanceNode, "gold", out gold)) != VillageSaveError.None) return error;

            var levels = new int[VillageModel.BuildingCount];
            var carry = new long[VillageModel.BuildingCount];
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                JObject b = buildingNode[BuildingKeys[i]] as JObject;
                if (b == null) return VillageSaveError.Malformed;
                long level;
                if ((error = ReadInteger(b, "level", out level)) != VillageSaveError.None) return error;
                if ((error = ReadInteger(b, "carry", out carry[i])) != VillageSaveError.None) return error;
                if (level < 0 || level > EconomyTable.MaxBuildingLevel) return VillageSaveError.OutOfRange;
                levels[i] = (int)level;
            }

            JToken timeNode = root["lastCollectUtc"];
            if (timeNode == null || timeNode.Type != JTokenType.String) return VillageSaveError.Malformed;
            DateTime lastCollect;
            if (!DateTime.TryParseExact((string)timeNode, TimeFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out lastCollect))
            {
                return VillageSaveError.BadTime;
            }

            var read = new Resources(wood, stone, gold);
            var snap = new VillageSnapshot(levels, carry, lastCollect);
            if (read.HasNegative || !snap.IsValid()) return VillageSaveError.OutOfRange;

            balances = read;
            snapshot = snap;
            return VillageSaveError.None;
        }

        /// <summary>정수 필드 하나. 없거나 정수가 아니면 Malformed, long 범위를 넘으면 OutOfRange.</summary>
        private static VillageSaveError ReadInteger(JObject parent, string name, out long value)
        {
            value = 0;
            JValue node = parent[name] as JValue;
            if (node == null || node.Type != JTokenType.Integer) return VillageSaveError.Malformed;
            if (node.Value is BigInteger) return VillageSaveError.OutOfRange;
            value = Convert.ToInt64(node.Value, CultureInfo.InvariantCulture);
            return VillageSaveError.None;
        }
    }
}
