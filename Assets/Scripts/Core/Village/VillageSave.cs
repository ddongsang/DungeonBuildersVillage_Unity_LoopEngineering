using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using DBV.Core.Common;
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

        /// <summary>레벨, carry, 잔액, 휴면 누적이 허용 범위 밖이다.</summary>
        OutOfRange,

        /// <summary>시각을 UTC 시각으로 읽을 수 없다.</summary>
        BadTime
    }

    /// <summary>
    /// 마을 저장 파일(docs/specs/_archive/village-economy.md §4.2, 버전 2는 docs/specs/_archive/dungeon-operation.md §4.6).
    /// 로컬 파일이지만 손상과 손 편집을 가정하고 읽을 때 검사한다. 모르는 필드는 무시한다 [임시].
    /// 미래 시각의 lastCollectUtc는 오류가 아니다(시계가 따라잡을 때까지 생산 0).
    /// 던전 운영 상태는 우선순위 순서의 (키, 상태) 목록으로 다룬다. 버전 1 파일은 운영 중인 던전이 없는 것으로 읽는다.
    /// </summary>
    public static class VillageSave
    {
        public const int SchemaVersion = 3;

        private const int OldestSchemaVersion = 1;
        private const int DungeonSchemaVersion = 2;   // 던전 운영 상태가 들어온 버전
        private const int BuildTimeSchemaVersion = 3; // 건설 종료 시각(buildEndUtc)이 들어온 버전
        private const string ActiveState = "active";
        private const string DormantState = "dormant";

        /// <summary>이보다 긴 문자열은 읽지 않는다(Malformed).</summary>
        public const int MaxLength = 64 * 1024;

        private const int MaxDepth = 8;

        /// <summary>읽을 때 이보다 큰 잔액은 이 값으로 깎는다. 입금이 long을 넘지 않게 여유를 둔다 [임시].</summary>
        public const long MaxBalance = long.MaxValue / 2;
        private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'";

        private static readonly string[] BuildingKeys = { "lumberYard", "quarry" }; // BuildingType 순서

        /// <summary>운영 중인 던전이 없는 저장 문자열.</summary>
        public static string Write(Resources balances, VillageSnapshot snapshot)
        {
            return Write(balances, snapshot, new List<KeyValuePair<string, OperationSnapshot>>());
        }

        /// <param name="dungeons">우선순위 순서(앞이 먼저)의 (키, 상태). 키는 형식에 맞고 겹치지 않아야 한다.</param>
        public static string Write(Resources balances, VillageSnapshot snapshot,
            IReadOnlyList<KeyValuePair<string, OperationSnapshot>> dungeons)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (dungeons == null) throw new ArgumentNullException(nameof(dungeons));

            var order = new JArray();
            var operations = new JObject();
            foreach (KeyValuePair<string, OperationSnapshot> entry in dungeons)
            {
                if (!KeyRule.IsValid(entry.Key)) throw new ArgumentException("invalid dungeon key", nameof(dungeons));
                if (operations.Property(entry.Key) != null) throw new ArgumentException("duplicate dungeon key: " + entry.Key, nameof(dungeons));
                OperationSnapshot op = entry.Value;
                if (op == null || !op.IsValid()) throw new ArgumentException("invalid dungeon state: " + entry.Key, nameof(dungeons));

                order.Add(entry.Key);
                operations[entry.Key] = new JObject
                {
                    ["state"] = op.Dormant ? DormantState : ActiveState,
                    ["lastSettleUtc"] = FormatTime(op.LastSettleUtc),
                    ["dormantSinceUtc"] = op.DormantSinceUtc.HasValue ? (JToken)FormatTime(op.DormantSinceUtc.Value) : JValue.CreateNull(),
                    ["dormantSeconds"] = op.DormantSeconds
                };
            }

            var buildings = new JObject();
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                var type = (BuildingType)i;
                DateTime? buildEnd = snapshot.BuildEndUtc(type);
                buildings[BuildingKeys[i]] = new JObject
                {
                    ["level"] = snapshot.Level(type),
                    ["carry"] = snapshot.Carry(type),
                    ["buildEndUtc"] = buildEnd.HasValue ? (JToken)FormatTime(buildEnd.Value) : JValue.CreateNull()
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
                ["lastCollectUtc"] = FormatTime(snapshot.LastCollectUtc),
                ["dungeonOrder"] = order,
                ["dungeons"] = operations
            };

            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            using (var writer = new JsonTextWriter(text) { Formatting = Formatting.Indented })
            {
                root.WriteTo(writer);
            }

            return text.ToString() + "\n";
        }

        /// <summary>던전 운영 상태가 필요 없는 읽기. 검사는 똑같이 한다.</summary>
        public static VillageSaveError TryRead(string json, out Resources balances, out VillageSnapshot snapshot)
        {
            List<KeyValuePair<string, OperationSnapshot>> ignored;
            return TryRead(json, out balances, out snapshot, out ignored);
        }

        /// <summary>실패하면 balances는 0, snapshot은 null, dungeons는 빈 목록이다.</summary>
        public static VillageSaveError TryRead(string json, out Resources balances, out VillageSnapshot snapshot,
            out List<KeyValuePair<string, OperationSnapshot>> dungeons)
        {
            balances = Resources.Zero;
            snapshot = null;
            dungeons = new List<KeyValuePair<string, OperationSnapshot>>();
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
            if (version < OldestSchemaVersion || version > SchemaVersion) return VillageSaveError.UnsupportedVersion;

            JObject balanceNode = root["balances"] as JObject;
            JObject buildingNode = root["buildings"] as JObject;
            if (balanceNode == null || buildingNode == null) return VillageSaveError.Malformed;

            long wood, stone, gold;
            if ((error = ReadInteger(balanceNode, "wood", out wood)) != VillageSaveError.None) return error;
            if ((error = ReadInteger(balanceNode, "stone", out stone)) != VillageSaveError.None) return error;
            if ((error = ReadInteger(balanceNode, "gold", out gold)) != VillageSaveError.None) return error;

            var levels = new int[VillageModel.BuildingCount];
            var carry = new long[VillageModel.BuildingCount];
            var buildEnds = new DateTime?[VillageModel.BuildingCount];
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                JObject b = buildingNode[BuildingKeys[i]] as JObject;
                if (b == null) return VillageSaveError.Malformed;
                long level;
                if ((error = ReadInteger(b, "level", out level)) != VillageSaveError.None) return error;
                if ((error = ReadInteger(b, "carry", out carry[i])) != VillageSaveError.None) return error;
                if (level < 0 || level > EconomyTable.MaxBuildingLevel) return VillageSaveError.OutOfRange;
                levels[i] = (int)level;
                if (version >= BuildTimeSchemaVersion && (error = ReadOptionalTime(b, "buildEndUtc", out buildEnds[i])) != VillageSaveError.None) return error;
            }

            DateTime lastCollect;
            if ((error = ReadTime(root, "lastCollectUtc", out lastCollect)) != VillageSaveError.None) return error;

            var read = new Resources(Math.Min(wood, MaxBalance), Math.Min(stone, MaxBalance), Math.Min(gold, MaxBalance));
            var snap = new VillageSnapshot(levels, carry, lastCollect, buildEnds);
            if (read.HasNegative || !snap.IsValid()) return VillageSaveError.OutOfRange;

            var operations = new List<KeyValuePair<string, OperationSnapshot>>();
            if (version >= DungeonSchemaVersion && (error = ReadDungeons(root, operations)) != VillageSaveError.None) return error;

            balances = read;
            snapshot = snap;
            dungeons = operations;
            return VillageSaveError.None;
        }

        /// <summary>dungeonOrder의 키 집합과 dungeons의 키 집합이 정확히 같아야 한다.</summary>
        private static VillageSaveError ReadDungeons(JObject root, List<KeyValuePair<string, OperationSnapshot>> into)
        {
            JArray order = root["dungeonOrder"] as JArray;
            JObject operations = root["dungeons"] as JObject;
            if (order == null || operations == null || order.Count != operations.Count) return VillageSaveError.Malformed;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (JToken item in order)
            {
                if (item.Type != JTokenType.String) return VillageSaveError.Malformed;
                string key = (string)item;
                if (!KeyRule.IsValid(key) || !seen.Add(key)) return VillageSaveError.Malformed;

                JProperty property = operations.Property(key);
                JObject node = property == null ? null : property.Value as JObject;
                if (node == null) return VillageSaveError.Malformed;

                OperationSnapshot state;
                VillageSaveError error = ReadOperation(node, out state);
                if (error != VillageSaveError.None) return error;
                into.Add(new KeyValuePair<string, OperationSnapshot>(key, state));
            }

            return VillageSaveError.None;
        }

        private static VillageSaveError ReadOperation(JObject node, out OperationSnapshot state)
        {
            state = null;
            JToken stateNode = node["state"];
            if (stateNode == null || stateNode.Type != JTokenType.String) return VillageSaveError.Malformed;
            string name = (string)stateNode;
            if (name != ActiveState && name != DormantState) return VillageSaveError.Malformed;
            bool dormant = name == DormantState;

            VillageSaveError error;
            DateTime lastSettle;
            if ((error = ReadTime(node, "lastSettleUtc", out lastSettle)) != VillageSaveError.None) return error;

            DateTime? dormantSince = null;
            if (dormant) // Active이면 dormantSinceUtc는 의미가 없어 읽지 않는다
            {
                DateTime since;
                if ((error = ReadTime(node, "dormantSinceUtc", out since)) != VillageSaveError.None) return error;
                dormantSince = since;
            }

            long seconds;
            if ((error = ReadInteger(node, "dormantSeconds", out seconds)) != VillageSaveError.None) return error;

            var read = new OperationSnapshot(dormant, lastSettle, dormantSince, seconds);
            if (!read.IsValid()) return VillageSaveError.OutOfRange;
            state = read;
            return VillageSaveError.None;
        }

        private static string FormatTime(DateTime utc)
        {
            return utc.ToString(TimeFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>시각 필드 하나. 없거나 문자열이 아니면 Malformed, 형식이 틀리면 BadTime.</summary>
        private static VillageSaveError ReadTime(JObject parent, string name, out DateTime value)
        {
            value = default(DateTime);
            JToken node = parent[name];
            if (node == null || node.Type != JTokenType.String) return VillageSaveError.Malformed;
            return DateTime.TryParseExact((string)node, TimeFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value)
                ? VillageSaveError.None
                : VillageSaveError.BadTime;
        }

        /// <summary>시각 또는 null인 필드 하나(필드는 있어야 한다). 없거나 문자열도 null도 아니면 Malformed, 형식이 틀리면 BadTime.</summary>
        private static VillageSaveError ReadOptionalTime(JObject parent, string name, out DateTime? value)
        {
            value = null;
            JToken node = parent[name];
            if (node == null) return VillageSaveError.Malformed;
            if (node.Type == JTokenType.Null) return VillageSaveError.None;
            DateTime time;
            VillageSaveError error = ReadTime(parent, name, out time);
            if (error == VillageSaveError.None) value = time;
            return error;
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
