using System;
using System.Collections.Generic;
using DBV.Core.Dungeon;

namespace DBV.Unity
{
    public struct MiniRoom
    {
        public string Id;
        public int SlotX;
        public int SlotY;
        public bool Active;
    }

    public struct MiniLink
    {
        public int FromRoom;
        public int ToRoom;
        public bool OneWay;
    }

    public struct MiniSlot
    {
        public int SlotX;
        public int SlotY;
    }

    /// <summary>
    /// 미니맵이 그릴 것(순수 데이터). 시점은 실수 초점(FocusX, FocusY, 슬롯 단위, 슬롯 중심이 정수)이고 항상 박스 중심에 그린다.
    /// 그릴 때는 정수 기준점(BaseX, BaseY)에 대한 슬롯 오프셋으로 놓고 소수 부분(FracX, FracY)은 컨테이너 이동으로 반영한다.
    /// 그래서 드래그 중 소수 부분만 바뀔 때는 다시 만들 필요가 없다.
    /// </summary>
    public sealed class MinimapModel
    {
        public int BaseX;
        public int BaseY;
        public float FocusX;
        public float FocusY;
        public float FracX;
        public float FracY;

        /// <summary>한 슬롯 칸의 픽셀 크기(확대/축소 상태).</summary>
        public float Cell;

        /// <summary>실제로 적용된 초점 이동량(범위로 잘린 뒤). 호출한 쪽이 이 값으로 누적 이동량을 바로잡는다.</summary>
        public float PanX;

        public float PanY;

        /// <summary>일부 방이 박스 밖이라 안 보이는가.</summary>
        public bool Clipped;

        public readonly List<MiniRoom> Rooms = new List<MiniRoom>();
        public readonly List<MiniLink> Links = new List<MiniLink>();

        /// <summary>방 추가 모드에서 고를 수 있는 빈 슬롯(박스 안 모든 빈 슬롯).</summary>
        public readonly List<MiniSlot> EmptySlots = new List<MiniSlot>();

        /// <summary>다시 만들어야 하는지 판단하는 키: 소수 부분과 초점 이동은 빠져 있다.</summary>
        public string StructureKey(bool addMode)
        {
            return BaseX + "," + BaseY + "|" + Cell + "|" + addMode + "|" + Rooms.Count + "|" + EmptySlots.Count;
        }
    }

    /// <summary>
    /// 미니맵 계산 (docs/specs/_archive/m5-1-editor-ux.md §4.5). 미니맵 박스는 고정 크기이고 45도 돌려 그린다.
    /// 초점은 활성 방에 사용자의 드래그 이동량을 더한 값이고, 방들의 경계 밖으로는 못 나간다.
    /// 확대/축소는 칸 크기만 바꾸고 초점은 그대로라 중심이 흔들리지 않는다. 같은 방 안 링크는 선으로 그리지 않는다.
    /// </summary>
    public static class MinimapLayout
    {
        /// <summary>[임시] 칸 크기 기본값과 범위(확대/축소).</summary>
        public const float DefaultCell = 24f;

        public const float MinCell = 12f;
        public const float MaxCell = 36f;

        /// <summary>[임시] 확대/축소 버튼 한 번에 곱하는 칸 크기 비율.</summary>
        public const float ZoomStep = 1.25f;

        /// <summary>[임시] 방 추가 모드에서 기존 방으로부터 이 맨해튼 거리 이내의 빈 슬롯만 + 칸으로 보여 준다.</summary>
        public const int EmptySlotReach = 3;

        /// <summary>[임시] 박스 가로폭 기본값(테스트용 오버로드).</summary>
        public const float DefaultBoxWidth = 240f;

        /// <summary>
        /// 돌린 박스가 슬롯 공간에서는 |dx|+|dy| ≤ a 인 마름모다. 이 a를 구한다(박스 가로폭의 절반 / (칸 x 0.707)).
        /// 쿼터뷰가 아니면 돌린 각도에 맞춰 0.707 자리가 바뀐다(요 0이면 1, 보수적으로 마름모로 본다).
        /// </summary>
        public static float VisibleReach(float boxWidth, float cell)
        {
            float yaw = ViewSetting.Current.Yaw * UnityEngine.Mathf.Deg2Rad;
            float factor = Math.Max(Math.Abs(UnityEngine.Mathf.Cos(yaw)), Math.Abs(UnityEngine.Mathf.Sin(yaw)));
            return boxWidth * 0.5f / (Math.Max(1f, cell) * factor);
        }

        public static MinimapModel Build(DungeonData d, string activeRoomId, int panX, int panY, bool showEmptySlots)
        {
            return Build(d, activeRoomId, (float)panX, (float)panY, showEmptySlots, DefaultBoxWidth, DefaultCell);
        }

        public static MinimapModel Build(DungeonData d, string activeRoomId, float panX, float panY, bool showEmptySlots, float boxWidth, float cell)
        {
            var model = new MinimapModel();
            model.Cell = cell;
            List<RoomPlacement> placements = EditWorld.Placements(d);
            if (placements.Count == 0)
            {
                return model;
            }

            int minX = int.MaxValue;
            int maxX = int.MinValue;
            int minY = int.MaxValue;
            int maxY = int.MinValue;
            foreach (RoomPlacement p in placements)
            {
                minX = Math.Min(minX, p.SlotX);
                maxX = Math.Max(maxX, p.SlotX);
                minY = Math.Min(minY, p.SlotY);
                maxY = Math.Max(maxY, p.SlotY);
            }

            float ax = (minX + maxX) * 0.5f;
            float ay = (minY + maxY) * 0.5f;
            RoomPlacement active;
            if (EditWorld.TryFind(placements, activeRoomId, out active))
            {
                ax = active.SlotX;
                ay = active.SlotY;
            }

            model.FocusX = Clamp(ax + panX, minX, maxX);
            model.FocusY = Clamp(ay + panY, minY, maxY);
            model.PanX = model.FocusX - ax;
            model.PanY = model.FocusY - ay;
            model.BaseX = (int)Math.Round(model.FocusX, MidpointRounding.AwayFromZero);
            model.BaseY = (int)Math.Round(model.FocusY, MidpointRounding.AwayFromZero);
            model.FracX = model.FocusX - model.BaseX;
            model.FracY = model.FocusY - model.BaseY;

            // 소수 부분(최대 0.5씩)과 걸쳐 보이는 방을 위해 여유를 둔다.
            float reach = VisibleReach(boxWidth, cell) + 2f;
            var indexOfRoom = new Dictionary<string, int>(StringComparer.Ordinal);
            var occupied = new HashSet<long>();
            foreach (RoomPlacement p in placements)
            {
                occupied.Add(Key(p.SlotX, p.SlotY));
                if (Math.Abs(p.SlotX - model.BaseX) + Math.Abs(p.SlotY - model.BaseY) > reach)
                {
                    model.Clipped = true;
                    continue;
                }

                indexOfRoom[p.Id] = model.Rooms.Count;
                model.Rooms.Add(new MiniRoom { Id = p.Id, SlotX = p.SlotX, SlotY = p.SlotY, Active = p.Id == activeRoomId });
            }

            if (d.Links != null)
            {
                foreach (LinkData l in d.Links)
                {
                    int from;
                    int to;
                    if (l == null || l.From == null || l.To == null || l.From.Room == l.To.Room
                        || l.From.Room == null || l.To.Room == null
                        || !indexOfRoom.TryGetValue(l.From.Room, out from) || !indexOfRoom.TryGetValue(l.To.Room, out to))
                    {
                        continue;
                    }

                    model.Links.Add(new MiniLink { FromRoom = from, ToRoom = to, OneWay = l.OneWay });
                }
            }

            if (showEmptySlots)
            {
                // 기존 방에서 맨해튼 거리 EmptySlotReach 이내의 슬롯만 후보로 삼는다(화면을 초록 격자로 덮지 않도록).
                var near = new HashSet<long>();
                foreach (RoomPlacement p in placements)
                {
                    for (int oy = -EmptySlotReach; oy <= EmptySlotReach; oy++)
                    {
                        int span = EmptySlotReach - Math.Abs(oy);
                        for (int ox = -span; ox <= span; ox++)
                        {
                            near.Add(Key(p.SlotX + ox, p.SlotY + oy));
                        }
                    }
                }

                int r = (int)Math.Ceiling(reach);
                for (int sy = model.BaseY - r; sy <= model.BaseY + r; sy++)
                {
                    for (int sx = model.BaseX - r; sx <= model.BaseX + r; sx++)
                    {
                        if (Math.Abs(sx - model.BaseX) + Math.Abs(sy - model.BaseY) <= reach
                            && DungeonLayout.InRange(sx, sy) && !occupied.Contains(Key(sx, sy)) && near.Contains(Key(sx, sy)))
                        {
                            model.EmptySlots.Add(new MiniSlot { SlotX = sx, SlotY = sy });
                        }
                    }
                }
            }

            return model;
        }

        private static float Clamp(float v, float lo, float hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }

        private static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }
    }
}
