using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// DungeonData → JSON 문자열. 필드 순서 고정(스키마 §1), 들여쓰기 2칸, 줄바꿈 "\n", 끝에 줄바꿈 없음.
    /// 같은 데이터는 항상 같은 문자열이다. cost/upkeep은 모델에 없으므로 쓰지 않는다.
    /// params는 없으면 생략하고, 링크의 oneWay는 true일 때만 쓴다.
    /// </summary>
    public static class DungeonWriter
    {
        public static string Write(DungeonData d)
        {
            if (d == null)
            {
                throw new ArgumentNullException("d");
            }

            var sb = new StringBuilder();
            sb.Append("{\n");
            Field(sb, 1, "schemaVersion", d.SchemaVersion.ToString(CultureInfo.InvariantCulture), true);
            Field(sb, 1, "id", Q(d.Id), true);
            Field(sb, 1, "name", Q(d.Name), true);
            Pad(sb, 1);
            sb.Append("\"author\": ");
            if (d.Author == null)
            {
                sb.Append("null");
            }
            else
            {
                sb.Append("{ \"id\": ").Append(Q(d.Author.Id)).Append(", \"name\": ").Append(Q(d.Author.Name)).Append(" }");
            }

            sb.Append(",\n");
            Pad(sb, 1);
            sb.Append("\"rooms\": ");
            WriteArray(sb, 1, d.Rooms, WriteRoom);
            sb.Append(",\n");
            Pad(sb, 1);
            sb.Append("\"links\": ");
            WriteArray(sb, 1, d.Links, WriteLink);
            sb.Append(",\n");
            Pad(sb, 1);
            sb.Append("\"start\": ");
            WriteEndpoint(sb, d.Start);
            sb.Append(",\n");
            Pad(sb, 1);
            sb.Append("\"goal\": ");
            WriteGoal(sb, d.Goal);
            sb.Append("\n}");
            return sb.ToString();
        }

        /// <summary>프리셋 파일 { "schemaVersion": 1, "room": { ... } } (docs/specs/_archive/m5-3-room-preset.md §4.5). 방 형식은 던전과 같다.</summary>
        public static string WritePreset(RoomData room)
        {
            if (room == null)
            {
                throw new ArgumentNullException("room");
            }

            var sb = new StringBuilder();
            sb.Append("{\n");
            Field(sb, 1, "schemaVersion", DungeonLimits.SupportedSchemaVersion.ToString(CultureInfo.InvariantCulture), true);
            Pad(sb, 1);
            sb.Append("\"room\": ");
            WriteRoom(sb, 1, room);
            sb.Append("\n}");
            return sb.ToString();
        }

        private static void WriteRoom(StringBuilder sb, int indent, RoomData r)
        {
            if (r == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append("{\n");
            Field(sb, indent + 1, "id", Q(r.Id), true);
            Field(sb, indent + 1, "size",
                "{ \"w\": " + r.Size.W.ToString(CultureInfo.InvariantCulture) +
                ", \"h\": " + r.Size.H.ToString(CultureInfo.InvariantCulture) + " }", true);
            if (r.Layout != null)
            {
                Field(sb, indent + 1, "layout",
                    "{ \"x\": " + r.Layout.X.ToString(CultureInfo.InvariantCulture) +
                    ", \"y\": " + r.Layout.Y.ToString(CultureInfo.InvariantCulture) + " }", true);
            }

            // 방 컨셉(docs/specs/_archive/combat-and-look.md §4.4): 석조(기본)는 쓰지 않아 기존 던전의 ContentHash가 변하지 않는다.
            string theme = RoomTheme.ForFile(r.Theme);
            if (theme != null)
            {
                Field(sb, indent + 1, "theme", Q(theme), true);
            }

            Pad(sb, indent + 1);
            sb.Append("\"tiles\": ");
            WriteArray(sb, indent + 1, r.Tiles, (s, i, row) => s.Append(Q(row)));
            sb.Append(",\n");
            Pad(sb, indent + 1);
            sb.Append("\"entities\": ");
            WriteArray(sb, indent + 1, r.Entities, WriteEntity);
            sb.Append('\n');
            Pad(sb, indent);
            sb.Append('}');
        }

        private static void WriteEntity(StringBuilder sb, int indent, EntityData e)
        {
            if (e == null)
            {
                sb.Append("null");
                return;
            }

            string typeName = EntityTypeNames.ToName(e.Type) ?? "unknown";
            sb.Append("{ \"id\": ").Append(Q(e.Id));
            sb.Append(", \"type\": ").Append(Q(typeName));
            sb.Append(", \"pos\": ");
            WritePos(sb, e.Pos);
            if (e.Facing.HasValue)
            {
                sb.Append(", \"facing\": ").Append(e.Facing.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (e.Params != null)
            {
                sb.Append(", \"params\": ");
                WriteParams(sb, e.Params);
            }

            sb.Append(" }");
        }

        private static void WriteParams(StringBuilder sb, EntityParams p)
        {
            if (p.Lock == null && p.Targets == null)
            {
                sb.Append("{}");
                return;
            }

            sb.Append("{ ");
            if (p.Lock != null)
            {
                sb.Append("\"lock\": ").Append(Q(p.Lock));
                if (p.Targets != null)
                {
                    sb.Append(", ");
                }
            }

            if (p.Targets != null)
            {
                sb.Append("\"targets\": [");
                for (int i = 0; i < p.Targets.Count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }

                    sb.Append(Q(p.Targets[i]));
                }

                sb.Append(']');
            }

            sb.Append(" }");
        }

        private static void WriteLink(StringBuilder sb, int indent, LinkData l)
        {
            if (l == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append("{ \"from\": ");
            WriteEndpoint(sb, l.From);
            sb.Append(", \"to\": ");
            WriteEndpoint(sb, l.To);
            if (l.OneWay)
            {
                sb.Append(", \"oneWay\": true");
            }

            sb.Append(" }");
        }

        private static void WriteEndpoint(StringBuilder sb, EndpointData e)
        {
            if (e == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append("{ \"room\": ").Append(Q(e.Room)).Append(", \"pos\": ");
            WritePos(sb, e.Pos);
            sb.Append(" }");
        }

        private static void WriteGoal(StringBuilder sb, GoalData g)
        {
            if (g == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append("{ \"room\": ").Append(Q(g.Room)).Append(", \"pos\": ");
            WritePos(sb, g.Pos);
            sb.Append(", \"type\": ").Append(Q(GoalTypeNames.ToName(g.Type) ?? "unknown")).Append(" }");
        }

        private static void WritePos(StringBuilder sb, GridPos p)
        {
            sb.Append('[').Append(p.X.ToString(CultureInfo.InvariantCulture))
                .Append(", ").Append(p.Y.ToString(CultureInfo.InvariantCulture)).Append(']');
        }

        /// <summary>배열을 한 항목씩 한 줄(또는 여러 줄)로 쓴다. 비어 있거나 null이면 [].</summary>
        private static void WriteArray<T>(StringBuilder sb, int indent, List<T> items,
            Action<StringBuilder, int, T> writeItem)
        {
            if (items == null || items.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                Pad(sb, indent + 1);
                writeItem(sb, indent + 1, items[i]);
                if (i < items.Count - 1)
                {
                    sb.Append(',');
                }

                sb.Append('\n');
            }

            Pad(sb, indent);
            sb.Append(']');
        }

        private static void Field(StringBuilder sb, int indent, string name, string rawValue, bool comma)
        {
            Pad(sb, indent);
            sb.Append('"').Append(name).Append("\": ").Append(rawValue);
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void Pad(StringBuilder sb, int indent)
        {
            sb.Append(' ', indent * 2);
        }

        private static string Q(string s)
        {
            return s == null ? "null" : JsonConvert.ToString(s);
        }
    }
}
