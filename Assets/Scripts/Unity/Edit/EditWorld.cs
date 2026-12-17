using System.Collections.Generic;
using DBV.Core.Dungeon;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>에디터 월드 뷰의 방 한 개: 슬롯 좌표와 방 크기 (docs/specs/_archive/m5-1-editor-ux.md §4.4).</summary>
    public struct RoomPlacement
    {
        public string Id;
        public int SlotX;
        public int SlotY;
        public int W;
        public int H;
    }

    /// <summary>
    /// 에디터 월드 좌표 규칙(순수 함수). 방은 슬롯 한 칸을 차지하고 슬롯 중앙에 놓인다.
    /// 슬롯 (sx, sy)의 중심은 월드 (sx * SlotWidth, 0, -sy * SlotHeight). 방 안 칸 (x, y)는 방 중심에서 (x - (w-1)/2, -(y - (h-1)/2)) 만큼 떨어진다.
    /// </summary>
    public static class EditWorld
    {
        /// <summary>[임시] 슬롯 크기: 가장 큰 방(16x12)에 여백 2칸을 더한 값이라 방끼리 겹치지 않는다.</summary>
        public const float SlotWidth = 18f;

        public const float SlotHeight = 14f;

        public static Vector3 SlotCenter(int slotX, int slotY)
        {
            return new Vector3(slotX * SlotWidth, 0f, -slotY * SlotHeight);
        }

        /// <summary>방 안 칸 (0, 0)의 월드 위치. 방 루트 오브젝트를 여기에 두면 자식은 RoomLayout.CellToWorld 좌표를 그대로 쓴다.</summary>
        public static Vector3 RoomOrigin(int slotX, int slotY, int roomW, int roomH)
        {
            Vector3 c = SlotCenter(slotX, slotY);
            return new Vector3(c.x - (roomW - 1) * 0.5f, 0f, c.z + (roomH - 1) * 0.5f);
        }

        public static Vector3 CellToWorld(RoomPlacement room, int x, int y)
        {
            Vector3 o = RoomOrigin(room.SlotX, room.SlotY, room.W, room.H);
            return new Vector3(o.x + x, 0f, o.z - y);
        }

        /// <summary>월드 점이 방 안의 어느 칸인가. 방 밖이면 false.</summary>
        public static bool TryWorldToCell(RoomPlacement room, Vector3 world, out int x, out int y)
        {
            Vector3 o = RoomOrigin(room.SlotX, room.SlotY, room.W, room.H);
            x = Mathf.RoundToInt(world.x - o.x);
            y = Mathf.RoundToInt(o.z - world.z);
            return x >= 0 && y >= 0 && x < room.W && y < room.H;
        }

        /// <summary>월드 점 아래의 방과 칸. 방들은 서로 겹치지 않으므로 많아야 하나가 걸린다.</summary>
        public static bool TryPick(IList<RoomPlacement> rooms, Vector3 world, out int roomIndex, out int x, out int y)
        {
            roomIndex = -1;
            x = -1;
            y = -1;
            if (rooms == null)
            {
                return false;
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                int cx;
                int cy;
                if (TryWorldToCell(rooms[i], world, out cx, out cy))
                {
                    roomIndex = i;
                    x = cx;
                    y = cy;
                    return true;
                }
            }

            return false;
        }

        /// <summary>월드 점이 가리키는 슬롯(빈 슬롯 포함).</summary>
        public static void WorldToSlot(Vector3 world, out int slotX, out int slotY)
        {
            slotX = Mathf.RoundToInt(world.x / SlotWidth);
            slotY = Mathf.RoundToInt(-world.z / SlotHeight);
        }

        /// <summary>던전의 방들을 배열 순서대로 배치 정보로 바꾼다. layout이 없는 방은 DungeonLayout.Resolve가 정한 슬롯을 쓴다.</summary>
        public static List<RoomPlacement> Placements(DungeonData d)
        {
            var list = new List<RoomPlacement>();
            if (d == null || d.Rooms == null)
            {
                return list;
            }

            List<GridPos> slots = DungeonLayout.Resolve(d);
            for (int i = 0; i < d.Rooms.Count; i++)
            {
                RoomData r = d.Rooms[i];
                if (r == null)
                {
                    continue;
                }

                list.Add(new RoomPlacement { Id = r.Id, SlotX = slots[i].X, SlotY = slots[i].Y, W = r.Size.W, H = r.Size.H });
            }

            return list;
        }

        public static bool TryFind(IList<RoomPlacement> rooms, string roomId, out RoomPlacement found)
        {
            found = default(RoomPlacement);
            if (rooms == null || roomId == null)
            {
                return false;
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Id == roomId)
                {
                    found = rooms[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 카메라 밖의 방은 그리지 않는다 [임시]. 화면이 지면에서 덮는 영역을 감싸는 원(반지름 = 화면 반대각선을 지면으로 편 길이)과
        /// 슬롯을 감싸는 원이 겹치면 보이는 것으로 본다(보수적: 조금 넓게 본다).
        /// </summary>
        public static bool IsSlotVisible(Vector3 focus, float orthoSize, float aspect, int slotX, int slotY)
        {
            float rx = orthoSize * (aspect > 0f ? aspect : 16f / 9f);
            ViewPreset view = ViewSetting.Current;
            float rz = orthoSize / Mathf.Sin(view.Pitch * Mathf.Deg2Rad);
            if (view.Perspective)
            {
                // 원근은 먼 쪽이 더 넓게 보이므로 보수적으로 넓게 본다.
                rx *= 1.5f;
                rz *= 1.5f;
            }

            float screenRadius = Mathf.Sqrt(rx * rx + rz * rz);
            float slotRadius = Mathf.Sqrt(SlotWidth * SlotWidth + SlotHeight * SlotHeight) * 0.5f;
            Vector3 c = SlotCenter(slotX, slotY);
            float dx = c.x - focus.x;
            float dz = c.z - focus.z;
            return dx * dx + dz * dz <= (screenRadius + slotRadius) * (screenRadius + slotRadius);
        }
    }
}
