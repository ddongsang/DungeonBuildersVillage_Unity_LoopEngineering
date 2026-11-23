using System;
using System.Collections.Generic;
using DBV.Core.Dungeon;

namespace DBV.Unity
{
    public struct MiniRoom
    {
        public string Id;

        /// <summary>미니맵 창 안의 칸(열, 행). 왼쪽 위가 (0, 0).</summary>
        public int Col;

        public int Row;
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
        public int Col;
        public int Row;
        public int SlotX;
        public int SlotY;
    }

    /// <summary>미니맵이 그릴 것(순수 데이터). 창은 슬롯 격자의 일부이고 (WindowX, WindowY)가 왼쪽 위 슬롯이다.</summary>
    public sealed class MinimapModel
    {
        public int WindowX;
        public int WindowY;
        public int Cols;
        public int Rows;

        /// <summary>방들의 경계가 창보다 커서 일부만 보이는가(그러면 창 이동 버튼이 필요하다).</summary>
        public bool Clipped;

        public readonly List<MiniRoom> Rooms = new List<MiniRoom>();
        public readonly List<MiniLink> Links = new List<MiniLink>();

        /// <summary>방 추가 모드에서 고를 수 있는 빈 슬롯(창 안의 모든 빈 슬롯).</summary>
        public readonly List<MiniSlot> EmptySlots = new List<MiniSlot>();
    }

    /// <summary>
    /// 미니맵 계산 (docs/specs/m5-1-editor-ux.md §4.5). 방들의 경계 사각형에 한 칸 여백을 더한 범위를 창으로 삼고,
    /// 너무 크면 최대 크기 창을 활성 방 중심에 두고 사용자가 슬롯 단위로 옮긴다(panX, panY). 같은 방 안 링크는 선으로 그리지 않는다.
    /// </summary>
    public static class MinimapLayout
    {
        /// <summary>[임시] 미니맵 창의 최대 슬롯 수.</summary>
        public const int MaxCols = 15;

        public const int MaxRows = 11;

        public static MinimapModel Build(DungeonData d, string activeRoomId, int panX, int panY, bool showEmptySlots)
        {
            var model = new MinimapModel();
            List<RoomPlacement> placements = EditWorld.Placements(d);
            if (placements.Count == 0)
            {
                model.Cols = 1;
                model.Rows = 1;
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

            // 한 칸 여백.
            minX--;
            minY--;
            maxX++;
            maxY++;
            int cols = maxX - minX + 1;
            int rows = maxY - minY + 1;

            if (cols <= MaxCols && rows <= MaxRows)
            {
                model.WindowX = minX;
                model.WindowY = minY;
                model.Cols = cols;
                model.Rows = rows;
            }
            else
            {
                model.Clipped = true;
                RoomPlacement active;
                int cx = (minX + maxX) / 2;
                int cy = (minY + maxY) / 2;
                if (EditWorld.TryFind(placements, activeRoomId, out active))
                {
                    cx = active.SlotX;
                    cy = active.SlotY;
                }

                model.Cols = Math.Min(cols, MaxCols);
                model.Rows = Math.Min(rows, MaxRows);
                model.WindowX = Clamp(cx - model.Cols / 2 + panX, minX, maxX - model.Cols + 1);
                model.WindowY = Clamp(cy - model.Rows / 2 + panY, minY, maxY - model.Rows + 1);
            }

            var indexOfRoom = new Dictionary<string, int>(StringComparer.Ordinal);
            var occupied = new HashSet<long>();
            foreach (RoomPlacement p in placements)
            {
                occupied.Add(Key(p.SlotX, p.SlotY));
                int col = p.SlotX - model.WindowX;
                int row = p.SlotY - model.WindowY;
                if (col < 0 || row < 0 || col >= model.Cols || row >= model.Rows)
                {
                    continue;
                }

                indexOfRoom[p.Id] = model.Rooms.Count;
                model.Rooms.Add(new MiniRoom
                {
                    Id = p.Id,
                    Col = col,
                    Row = row,
                    SlotX = p.SlotX,
                    SlotY = p.SlotY,
                    Active = p.Id == activeRoomId
                });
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
                for (int row = 0; row < model.Rows; row++)
                {
                    for (int col = 0; col < model.Cols; col++)
                    {
                        int sx = model.WindowX + col;
                        int sy = model.WindowY + row;
                        if (DungeonLayout.InRange(sx, sy) && !occupied.Contains(Key(sx, sy)))
                        {
                            model.EmptySlots.Add(new MiniSlot { Col = col, Row = row, SlotX = sx, SlotY = sy });
                        }
                    }
                }
            }

            return model;
        }

        private static int Clamp(int v, int lo, int hi)
        {
            if (hi < lo)
            {
                return lo;
            }

            return v < lo ? lo : (v > hi ? hi : v);
        }

        private static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }
    }
}
