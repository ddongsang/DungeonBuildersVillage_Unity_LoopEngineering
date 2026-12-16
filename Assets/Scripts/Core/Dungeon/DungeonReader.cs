using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 던전 JSON 문자열 → DungeonData (docs/specs/_archive/m1-dungeon-core.md §4). 입력은 신뢰하지 않는다.
    /// 어떤 문자열이든 예외 없이 오류 목록으로 돌려준다. 자동 형 변환 없음, 키는 대소문자 구분.
    /// Validator는 호출하지 않는다(DungeonLoader가 연결한다). JSON 라이브러리 타입은 이 파일 밖으로 나가지 않는다.
    /// </summary>
    public static class DungeonReader
    {
        public static bool TryRead(string json, out DungeonData data, out List<ReadError> errors)
        {
            data = null;
            JObject obj;
            if (!ParseObject(json, DungeonLimits.MaxFileBytes, out obj, out errors))
            {
                return false;
            }

            DungeonData result = ReadDungeon(obj, errors);
            if (errors.Count > 0)
            {
                return false;
            }

            data = result;
            return true;
        }

        /// <summary>
        /// 프리셋 파일 { "schemaVersion": 1, "room": { 방 형식 } }을 읽는다(docs/specs/_archive/m5-3-room-preset.md §4.5).
        /// 던전과 같은 엄격한 읽기 규칙을 쓰고 크기 한도만 프리셋용이다. 의미 검증(RoomPresetValidator)은 호출하지 않는다.
        /// </summary>
        public static bool TryReadPreset(string json, out RoomData room, out List<ReadError> errors)
        {
            room = null;
            JObject obj;
            if (!ParseObject(json, DungeonLimits.MaxPresetFileBytes, out obj, out errors))
            {
                return false;
            }

            int version = Int(Get(obj, "schemaVersion", "", errors), "schemaVersion", errors);
            RoomData result = ReadRoom(Get(obj, "room", "", errors), "room", errors);
            Unknown(obj, "", errors, "schemaVersion", "room");
            if (errors.Count > 0)
            {
                return false;
            }

            if (version != DungeonLimits.SupportedSchemaVersion)
            {
                Add(errors, ReadErrorCode.WrongFieldType, "schemaVersion", "unsupported preset schemaVersion");
                return false;
            }

            room = result;
            return true;
        }

        /// <summary>
        /// 공유 봉투 { "schemaVersion", "dungeon", "proof" }를 던전 JSON 문자열과 증명 JSON 문자열로 쪼갠다
        /// (docs/specs/_archive/m6-share.md §4.1). 같은 엄격한 읽기 규칙(깊이, 중복 키, 알 수 없는 필드)을 쓴다.
        /// 안쪽 내용의 의미 읽기는 호출한 쪽이 DungeonReader.TryRead/ClearProofJson으로 다시 한다(규칙 복제 없음).
        /// </summary>
        public static bool TryReadEnvelope(string json, int maxBytes, int supportedVersion, out string dungeonJson, out string proofJson, out List<ReadError> errors)
        {
            dungeonJson = null;
            proofJson = null;
            JObject obj;
            if (!ParseObject(json, maxBytes, out obj, out errors))
            {
                return false;
            }

            int version = Int(Get(obj, "schemaVersion", "", errors), "schemaVersion", errors);
            JToken dungeon = Obj(Get(obj, "dungeon", "", errors), "dungeon", errors);
            JToken proof = Obj(Get(obj, "proof", "", errors), "proof", errors);
            Unknown(obj, "", errors, "schemaVersion", "dungeon", "proof");
            if (errors.Count > 0)
            {
                return false;
            }

            if (version != supportedVersion)
            {
                Add(errors, ReadErrorCode.WrongFieldType, "schemaVersion", "unsupported envelope schemaVersion");
                return false;
            }

            dungeonJson = dungeon.ToString(Formatting.None);
            proofJson = proof.ToString(Formatting.None);
            return true;
        }

        private static bool ParseObject(string json, int maxBytes, out JObject obj, out List<ReadError> errors)
        {
            obj = null;
            errors = new List<ReadError>();

            if (json == null)
            {
                Add(errors, ReadErrorCode.InvalidJson, "$", "input is null");
                return false;
            }

            if (Encoding.UTF8.GetByteCount(json) > maxBytes)
            {
                Add(errors, ReadErrorCode.FileTooLarge, "$", "file exceeds " + maxBytes + " bytes");
                return false;
            }

            // 1단계: 토큰만 훑어 문법, 깊이, 중복 키를 본다(트리를 만들기 전이라 깊은 입력도 안전하다).
            if (!Scan(json, errors))
            {
                return false;
            }

            // 2단계: 트리로 파싱.
            JToken root;
            try
            {
                using (var sr = new StringReader(json))
                using (var reader = NewReader(sr))
                {
                    root = JToken.ReadFrom(reader);
                }
            }
            catch (Exception ex) when (IsParseFailure(ex))
            {
                Add(errors, ReadErrorCode.InvalidJson, "$", ex.Message);
                return false;
            }

            obj = root as JObject;
            if (obj == null)
            {
                Add(errors, ReadErrorCode.NotAnObject, "$", "top-level value must be an object");
                return false;
            }

            return true;
        }

        // ---- 1단계: 스캔 ------------------------------------------------------

        private static JsonTextReader NewReader(TextReader tr)
        {
            var reader = new JsonTextReader(tr);
            reader.DateParseHandling = DateParseHandling.None;
            reader.MaxDepth = null; // 깊이는 Scan이 직접 센다.
            return reader;
        }

        private static bool IsParseFailure(Exception ex)
        {
            return ex is JsonException || ex is FormatException || ex is OverflowException;
        }

        private static bool Scan(string json, List<ReadError> errors)
        {
            try
            {
                using (var sr = new StringReader(json))
                using (var reader = NewReader(sr))
                {
                    var names = new Stack<HashSet<string>>();
                    bool any = false;
                    while (reader.Read())
                    {
                        any = true;
                        switch (reader.TokenType)
                        {
                            case JsonToken.StartObject:
                            case JsonToken.StartArray:
                                if (names.Count + 1 > DungeonLimits.MaxJsonDepth)
                                {
                                    Add(errors, ReadErrorCode.DepthExceeded, "$",
                                        "nesting deeper than " + DungeonLimits.MaxJsonDepth);
                                    return false;
                                }

                                names.Push(reader.TokenType == JsonToken.StartObject
                                    ? new HashSet<string>(StringComparer.Ordinal)
                                    : null);
                                break;
                            case JsonToken.EndObject:
                            case JsonToken.EndArray:
                                names.Pop();
                                break;
                            case JsonToken.String:
                                if (reader.QuoteChar != '"')
                                {
                                    Add(errors, ReadErrorCode.InvalidJson, reader.Path, "strings must be double-quoted");
                                    return false;
                                }

                                break;
                            case JsonToken.Undefined:
                                Add(errors, ReadErrorCode.InvalidJson, reader.Path, "undefined/missing value");
                                return false;
                            case JsonToken.Float:
                                // NaN, Infinity와 범위를 넘는 수(1e999)는 JSON이 아니다.
                                if (reader.Value is double && (double.IsNaN((double)reader.Value) || double.IsInfinity((double)reader.Value)))
                                {
                                    Add(errors, ReadErrorCode.InvalidJson, reader.Path, "number is not finite");
                                    return false;
                                }

                                break;
                            case JsonToken.PropertyName:
                                if (reader.QuoteChar != '"')
                                {
                                    Add(errors, ReadErrorCode.InvalidJson, reader.Path, "property names must be double-quoted");
                                    return false;
                                }

                                if (!names.Peek().Add((string)reader.Value))
                                {
                                    Add(errors, ReadErrorCode.DuplicateField, reader.Path,
                                        "duplicate key '" + reader.Value + "'");
                                    return false;
                                }

                                break;
                            case JsonToken.Comment:
                                Add(errors, ReadErrorCode.InvalidJson, reader.Path, "comments are not allowed");
                                return false;
                        }
                    }

                    if (!any)
                    {
                        Add(errors, ReadErrorCode.InvalidJson, "$", "input is empty");
                        return false;
                    }
                }

                // Newtonsoft는 후행 쉼표를 받아들이므로 직접 막는다(여기까지 왔으면 문자열은 모두 큰따옴표).
                if (HasTrailingComma(json))
                {
                    Add(errors, ReadErrorCode.InvalidJson, "$", "trailing comma");
                    return false;
                }
            }
            catch (Exception ex) when (IsParseFailure(ex))
            {
                Add(errors, ReadErrorCode.InvalidJson, "$", ex.Message);
                return false;
            }

            return true;
        }

        private static bool HasTrailingComma(string json)
        {
            bool inString = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (c == '\\')
                    {
                        i++; // 이스케이프된 다음 글자는 건너뛴다.
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                }
                else if (c == ',')
                {
                    int j = i + 1;
                    while (j < json.Length && (json[j] == ' ' || json[j] == '\t' || json[j] == '\r' || json[j] == '\n'))
                    {
                        j++;
                    }

                    if (j < json.Length && (json[j] == '}' || json[j] == ']'))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // ---- 3단계: 엄격 매핑 --------------------------------------------------

        private static DungeonData ReadDungeon(JObject o, List<ReadError> errors)
        {
            const string path = "";
            var d = new DungeonData();
            d.SchemaVersion = Int(Get(o, "schemaVersion", path, errors), Join(path, "schemaVersion"), errors);
            d.Id = Str(Get(o, "id", path, errors), Join(path, "id"), errors);
            d.Name = Str(Get(o, "name", path, errors), Join(path, "name"), errors);
            d.Author = ReadAuthor(Get(o, "author", path, errors), "author", errors);
            d.Rooms = List(Get(o, "rooms", path, errors), "rooms", errors, ReadRoom);
            d.Links = List(Get(o, "links", path, errors), "links", errors, ReadLink);
            d.Start = ReadEndpoint(Get(o, "start", path, errors), "start", errors);
            d.Goal = ReadGoal(Get(o, "goal", path, errors), "goal", errors);
            Unknown(o, path, errors, "schemaVersion", "id", "name", "author", "rooms", "links", "start", "goal");
            return d;
        }

        private static AuthorData ReadAuthor(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var a = new AuthorData();
            a.Id = Str(Get(o, "id", path, errors), Join(path, "id"), errors);
            a.Name = Str(Get(o, "name", path, errors), Join(path, "name"), errors);
            Unknown(o, path, errors, "id", "name");
            return a;
        }

        private static RoomData ReadRoom(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var r = new RoomData();
            r.Id = Str(Get(o, "id", path, errors), Join(path, "id"), errors);
            r.Size = ReadSize(Get(o, "size", path, errors), Join(path, "size"), errors);
            JToken layout = Get(o, "layout", path, errors, false);
            if (layout != null)
            {
                r.Layout = ReadLayout(layout, Join(path, "layout"), errors);
            }

            JToken theme = Get(o, "theme", path, errors, false);
            if (theme != null)
            {
                r.Theme = Str(theme, Join(path, "theme"), errors);
            }

            r.Tiles = List(Get(o, "tiles", path, errors), Join(path, "tiles"), errors, ReadString);
            r.Entities = List(Get(o, "entities", path, errors), Join(path, "entities"), errors, ReadEntity);
            Unknown(o, path, errors, "id", "size", "layout", "theme", "tiles", "entities");
            return r;
        }

        private static LayoutData ReadLayout(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            int x = Int(Get(o, "x", path, errors), Join(path, "x"), errors);
            int y = Int(Get(o, "y", path, errors), Join(path, "y"), errors);
            Unknown(o, path, errors, "x", "y");
            return new LayoutData(x, y);
        }

        private static GridSize ReadSize(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return default(GridSize);
            }

            int w = Int(Get(o, "w", path, errors), Join(path, "w"), errors);
            int h = Int(Get(o, "h", path, errors), Join(path, "h"), errors);
            Unknown(o, path, errors, "w", "h");
            return new GridSize(w, h);
        }

        private static EntityData ReadEntity(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var e = new EntityData();
            e.Id = Str(Get(o, "id", path, errors), Join(path, "id"), errors);

            string typePath = Join(path, "type");
            string typeName = Str(Get(o, "type", path, errors), typePath, errors);
            if (typeName != null)
            {
                EntityType type;
                if (EntityTypeNames.TryParse(typeName, out type))
                {
                    e.Type = type;
                }
                else
                {
                    Add(errors, ReadErrorCode.UnknownEntityType, typePath, "unknown entity type '" + typeName + "'");
                }
            }

            e.Pos = ReadPos(Get(o, "pos", path, errors), Join(path, "pos"), errors);

            JToken facing = Get(o, "facing", path, errors, false);
            if (facing != null)
            {
                e.Facing = Int(facing, Join(path, "facing"), errors);
            }

            JToken p = Get(o, "params", path, errors, false);
            if (p != null)
            {
                e.Params = ReadParams(p, Join(path, "params"), errors);
            }

            Unknown(o, path, errors, "id", "type", "pos", "facing", "params");
            return e;
        }

        private static EntityParams ReadParams(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var p = new EntityParams();
            JToken lockTok = Get(o, "lock", path, errors, false);
            if (lockTok != null)
            {
                p.Lock = Str(lockTok, Join(path, "lock"), errors);
            }

            JToken targets = Get(o, "targets", path, errors, false);
            if (targets != null)
            {
                p.Targets = List(targets, Join(path, "targets"), errors, ReadString);
            }

            Unknown(o, path, errors, "lock", "targets");
            return p;
        }

        private static LinkData ReadLink(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var l = new LinkData();
            l.From = ReadEndpoint(Get(o, "from", path, errors), Join(path, "from"), errors);
            l.To = ReadEndpoint(Get(o, "to", path, errors), Join(path, "to"), errors);
            JToken oneWay = Get(o, "oneWay", path, errors, false);
            if (oneWay != null)
            {
                if (oneWay.Type == JTokenType.Boolean)
                {
                    l.OneWay = (bool)((JValue)oneWay).Value;
                }
                else
                {
                    Add(errors, ReadErrorCode.WrongFieldType, Join(path, "oneWay"), "oneWay must be a boolean");
                }
            }

            Unknown(o, path, errors, "from", "to", "oneWay");
            return l;
        }

        private static EndpointData ReadEndpoint(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var e = new EndpointData();
            e.Room = Str(Get(o, "room", path, errors), Join(path, "room"), errors);
            e.Pos = ReadPos(Get(o, "pos", path, errors), Join(path, "pos"), errors);
            Unknown(o, path, errors, "room", "pos");
            return e;
        }

        private static GoalData ReadGoal(JToken t, string path, List<ReadError> errors)
        {
            JObject o = Obj(t, path, errors);
            if (o == null)
            {
                return null;
            }

            var g = new GoalData();
            g.Room = Str(Get(o, "room", path, errors), Join(path, "room"), errors);
            g.Pos = ReadPos(Get(o, "pos", path, errors), Join(path, "pos"), errors);

            string typePath = Join(path, "type");
            string typeName = Str(Get(o, "type", path, errors), typePath, errors);
            if (typeName != null)
            {
                GoalType type;
                if (GoalTypeNames.TryParse(typeName, out type))
                {
                    g.Type = type;
                }
                else
                {
                    Add(errors, ReadErrorCode.UnknownGoalType, typePath, "unknown goal type '" + typeName + "'");
                }
            }

            Unknown(o, path, errors, "room", "pos", "type");
            return g;
        }

        private static GridPos ReadPos(JToken t, string path, List<ReadError> errors)
        {
            JArray a = Arr(t, path, errors);
            if (a == null)
            {
                return default(GridPos);
            }

            if (a.Count != 2)
            {
                Add(errors, ReadErrorCode.WrongFieldType, path, "pos must have exactly 2 integers");
                return default(GridPos);
            }

            int x = Int(a[0], path + "[0]", errors);
            int y = Int(a[1], path + "[1]", errors);
            return new GridPos(x, y);
        }

        private static string ReadString(JToken t, string path, List<ReadError> errors)
        {
            return Str(t, path, errors);
        }

        // ---- 도우미 -----------------------------------------------------------

        private static List<T> List<T>(JToken t, string path, List<ReadError> errors,
            Func<JToken, string, List<ReadError>, T> readItem)
        {
            JArray a = Arr(t, path, errors);
            if (a == null)
            {
                return null;
            }

            var list = new List<T>(a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                list.Add(readItem(a[i], path + "[" + i + "]", errors));
            }

            return list;
        }

        /// <summary>필드를 찾는다(대소문자 구분). 없으면 required일 때 MissingField를 기록하고 null.</summary>
        private static JToken Get(JObject o, string key, string path, List<ReadError> errors, bool required = true)
        {
            JToken token;
            if (o.TryGetValue(key, StringComparison.Ordinal, out token))
            {
                return token;
            }

            if (required)
            {
                Add(errors, ReadErrorCode.MissingField, Join(path, key), "missing field '" + key + "'");
            }

            return null;
        }

        private static void Unknown(JObject o, string path, List<ReadError> errors, params string[] allowed)
        {
            foreach (JProperty p in o.Properties())
            {
                if (Array.IndexOf(allowed, p.Name) < 0)
                {
                    Add(errors, ReadErrorCode.UnknownField, Join(path, p.Name), "unknown field '" + p.Name + "'");
                }
            }
        }

        // 이하 형 검사: t가 null이면(이미 MissingField 기록됨) 조용히 기본값.
        private static string Str(JToken t, string path, List<ReadError> errors)
        {
            if (t == null)
            {
                return null;
            }

            if (t.Type != JTokenType.String)
            {
                Add(errors, ReadErrorCode.WrongFieldType, path, "expected a string, got " + t.Type);
                return null;
            }

            return (string)((JValue)t).Value;
        }

        private static int Int(JToken t, string path, List<ReadError> errors)
        {
            if (t == null)
            {
                return 0;
            }

            if (t.Type == JTokenType.Integer)
            {
                object v = ((JValue)t).Value;
                if (v is long)
                {
                    long l = (long)v;
                    if (l >= int.MinValue && l <= int.MaxValue)
                    {
                        return (int)l;
                    }
                }
                else if (v is BigInteger)
                {
                    // int 범위를 넘는다.
                }
            }

            Add(errors, ReadErrorCode.WrongFieldType, path, "expected an integer, got " + t.Type);
            return 0;
        }

        private static JObject Obj(JToken t, string path, List<ReadError> errors)
        {
            if (t == null)
            {
                return null;
            }

            var o = t as JObject;
            if (o == null)
            {
                Add(errors, ReadErrorCode.WrongFieldType, path, "expected an object, got " + t.Type);
            }

            return o;
        }

        private static JArray Arr(JToken t, string path, List<ReadError> errors)
        {
            if (t == null)
            {
                return null;
            }

            var a = t as JArray;
            if (a == null)
            {
                Add(errors, ReadErrorCode.WrongFieldType, path, "expected an array, got " + t.Type);
            }

            return a;
        }

        private static string Join(string parent, string key)
        {
            return parent.Length == 0 ? key : parent + "." + key;
        }

        private static void Add(List<ReadError> errors, ReadErrorCode code, string path, string message)
        {
            errors.Add(new ReadError(code, path, message));
        }
    }
}
