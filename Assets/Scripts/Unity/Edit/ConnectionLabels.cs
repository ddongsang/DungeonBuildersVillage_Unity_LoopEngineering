using System.Collections.Generic;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;

namespace DBV.Unity
{
    /// <summary>월드 라벨 한 개의 문구와 경고 여부(짝 없음 = 경고색).</summary>
    public struct LabelInfo
    {
        public string Text;
        public bool Warn;

        public LabelInfo(string text, bool warn)
        {
            Text = text;
            Warn = warn;
        }
    }

    /// <summary>링크 끝점 칸 위에 붙는 라벨.</summary>
    public struct EndpointLabel
    {
        public string RoomId;
        public int X;
        public int Y;
        public string Text;
    }

    public sealed class ConnectionLabelSet
    {
        /// <summary>엔티티 id -> 라벨. 스위치(S1, S?)와 스위치 도어(D1, D1,2, D?)만 들어 있다.</summary>
        public readonly Dictionary<string, LabelInfo> Entities = new Dictionary<string, LabelInfo>();

        public readonly List<EndpointLabel> Links = new List<EndpointLabel>();
    }

    /// <summary>
    /// 스위치-도어 번호와 링크 라벨 계산 (docs/specs/_archive/m5-1-editor-ux.md §4.6). 화면 표시용 순수 함수이고 규칙을 바꾸지 않는다.
    /// 짝 있는 스위치를 id 숫자순으로 S1, S2…로 번호 매기고 그 대상 도어에 같은 번호의 D를 붙인다(여러 스위치가 공유하면 D1,2).
    /// 짝 없는 스위치는 S?, 짝 없는 도어는 D?(경고색).
    /// </summary>
    public static class ConnectionLabels
    {
        public static ConnectionLabelSet Compute(DungeonData d)
        {
            var set = new ConnectionLabelSet();
            if (d == null || d.Rooms == null)
            {
                return set;
            }

            var switches = new List<EntityData>();
            var doors = new List<EntityData>();
            foreach (RoomData r in d.Rooms)
            {
                if (r == null || r.Entities == null)
                {
                    continue;
                }

                foreach (EntityData e in r.Entities)
                {
                    if (e == null)
                    {
                        continue;
                    }

                    if (e.Type == EntityType.Switch)
                    {
                        switches.Add(e);
                    }
                    else if (e.Type == EntityType.DoorSwitch)
                    {
                        doors.Add(e);
                    }
                }
            }

            // id 숫자순(먼저 놓은 것부터). 편집기가 자동 연결에 쓰는 순서와 같다.
            switches.Sort((a, b) => a.Id == b.Id ? 0 : (DungeonEditor.PlacedBefore(a.Id, b.Id) ? -1 : 1));

            var doorNumbers = new Dictionary<string, List<int>>();
            int number = 0;
            foreach (EntityData sw in switches)
            {
                bool paired = sw.Params != null && sw.Params.Targets != null && sw.Params.Targets.Count > 0;
                if (!paired)
                {
                    set.Entities[sw.Id] = new LabelInfo("S?", true);
                    continue;
                }

                number++;
                set.Entities[sw.Id] = new LabelInfo("S" + number, false);
                foreach (string target in sw.Params.Targets)
                {
                    if (target == null)
                    {
                        continue;
                    }

                    List<int> list;
                    if (!doorNumbers.TryGetValue(target, out list))
                    {
                        list = new List<int>();
                        doorNumbers[target] = list;
                    }

                    if (!list.Contains(number))
                    {
                        list.Add(number);
                    }
                }
            }

            foreach (EntityData door in doors)
            {
                List<int> list;
                if (doorNumbers.TryGetValue(door.Id, out list) && list.Count > 0)
                {
                    list.Sort();
                    var sb = new StringBuilder("D");
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(',');
                        }

                        sb.Append(list[i]);
                    }

                    set.Entities[door.Id] = new LabelInfo(sb.ToString(), false);
                }
                else
                {
                    set.Entities[door.Id] = new LabelInfo("D?", true);
                }
            }

            if (d.Links != null)
            {
                foreach (LinkData l in d.Links)
                {
                    if (l == null || l.From == null || l.To == null)
                    {
                        continue;
                    }

                    AddEndpoint(set, l.From, l.To);
                    if (!l.OneWay)
                    {
                        AddEndpoint(set, l.To, l.From);
                    }
                }
            }

            return set;
        }

        /// <summary>from 끝점 위에 붙는 라벨: 다른 방이면 "→R2", 같은 방이면 도착 좌표 "→(4,6)".</summary>
        private static void AddEndpoint(ConnectionLabelSet set, EndpointData from, EndpointData to)
        {
            string text = from.Room == to.Room
                ? "→(" + to.Pos.X + "," + to.Pos.Y + ")"
                : "→" + to.Room;
            set.Links.Add(new EndpointLabel { RoomId = from.Room, X = from.Pos.X, Y = from.Pos.Y, Text = text });
        }

        /// <summary>자동 연결 상태 문구. 둘 중 어느 쪽이 스위치인지는 라벨 첫 글자로 구분한다. 라벨이 없으면 null.</summary>
        public static string LinkedMessage(ConnectionLabelSet set, string placedId, string partnerId)
        {
            LabelInfo a;
            LabelInfo b;
            if (set == null || placedId == null || partnerId == null
                || !set.Entities.TryGetValue(placedId, out a) || !set.Entities.TryGetValue(partnerId, out b))
            {
                return null;
            }

            LabelInfo sw = a.Text.StartsWith("S") ? a : b;
            LabelInfo door = a.Text.StartsWith("S") ? b : a;
            return "Switch " + sw.Text + " ↔ Door " + door.Text + " linked";
        }
    }
}
