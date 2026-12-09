namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 엔티티 방향(facing) 규칙 (docs/specs/_archive/entity-facing.md). 화면 전용 값이라 솔버, 비용, 증명에는 쓰이지 않는다.
    /// 값은 도(0/90/180/270)이고 판 모양 모델의 회전(yaw)과 같다. 0은 판이 x축으로 넓다.
    /// </summary>
    public static class EntityFacing
    {
        public const int Step = 90;

        /// <summary>facing을 가질 수 있는 type(판 모양 모델) [임시].</summary>
        public static bool IsAllowed(EntityType type)
        {
            return type == EntityType.DoorLocked || type == EntityType.DoorSwitch || type == EntityType.BombWall;
        }

        public static bool IsValid(int degrees)
        {
            return degrees == 0 || degrees == 90 || degrees == 180 || degrees == 270;
        }

        /// <summary>모델이 몇 도마다 같아 보이는가 [임시]. 판 모양은 180도 돌려도 같다.</summary>
        public static int Period(EntityType type)
        {
            return IsAllowed(type) ? 180 : 360;
        }

        /// <summary>
        /// 이웃 벽을 보고 정하는 방향. 좌우 칸이 모두 벽(또는 방 밖)이면 0, 위아래 칸이 모두 벽이면 90, 그 밖에는 0.
        /// 새로 놓을 때의 초기값이고, facing이 없는 옛 파일을 그릴 때도 쓴다.
        /// </summary>
        public static int Auto(RoomData room, int x, int y)
        {
            bool wallLeft = IsWallOrOutside(room, x - 1, y);
            bool wallRight = IsWallOrOutside(room, x + 1, y);
            bool wallUp = IsWallOrOutside(room, x, y - 1);
            bool wallDown = IsWallOrOutside(room, x, y + 1);
            if (wallLeft && wallRight)
            {
                return 0;
            }

            return wallUp && wallDown ? 90 : 0;
        }

        /// <summary>그릴 방향: 저장된 값이 있으면 그 값, 없으면 자동 규칙.</summary>
        public static int Resolve(RoomData room, EntityData entity)
        {
            if (entity.Facing.HasValue)
            {
                return entity.Facing.Value;
            }

            return Auto(room, entity.Pos.X, entity.Pos.Y);
        }

        private static bool IsWallOrOutside(RoomData room, int x, int y)
        {
            if (room == null || room.Tiles == null || x < 0 || y < 0 || y >= room.Tiles.Count)
            {
                return true;
            }

            string row = room.Tiles[y];
            if (row == null || x >= row.Length)
            {
                return true;
            }

            return row[x] == TileLegend.Wall;
        }
    }
}
