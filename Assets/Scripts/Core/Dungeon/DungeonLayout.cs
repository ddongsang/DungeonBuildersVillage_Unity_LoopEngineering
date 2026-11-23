using System.Collections.Generic;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 방 배치 슬롯 계산 (docs/specs/_archive/m5-1-editor-ux.md §4.1). 원본 데이터를 바꾸지 않는다.
    /// layout이 있는 방은 그 값을 쓰고, 없는 방은 배열 순서대로 비어 있는 첫 슬롯에 놓는다:
    /// (0,0)에서 시작해 가로 DungeonLimits.AutoLayoutColumns칸 줄바꿈의 행 우선.
    /// </summary>
    public static class DungeonLayout
    {
        /// <summary>방 배열 순서와 같은 슬롯 목록. 입력이 이상해도(null 방, 겹침) 예외 없이 계산한다.</summary>
        public static List<GridPos> Resolve(DungeonData data)
        {
            var result = new List<GridPos>();
            if (data == null || data.Rooms == null)
            {
                return result;
            }

            var used = new HashSet<long>();
            foreach (RoomData r in data.Rooms)
            {
                if (r != null && r.Layout != null)
                {
                    used.Add(Key(r.Layout.X, r.Layout.Y));
                }
            }

            int nextIndex = 0; // 자동 배치 스캔 위치(행 우선 일련번호)
            foreach (RoomData r in data.Rooms)
            {
                if (r != null && r.Layout != null)
                {
                    result.Add(new GridPos(r.Layout.X, r.Layout.Y));
                    continue;
                }

                int x;
                int y;
                while (true)
                {
                    x = nextIndex % DungeonLimits.AutoLayoutColumns;
                    y = nextIndex / DungeonLimits.AutoLayoutColumns;
                    nextIndex++;
                    if (used.Add(Key(x, y)))
                    {
                        break;
                    }
                }

                result.Add(new GridPos(x, y));
            }

            return result;
        }

        public static bool InRange(int x, int y)
        {
            int max = DungeonLimits.MaxLayoutCoord;
            return x >= -max && x <= max && y >= -max && y <= max;
        }

        private static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }
    }
}
