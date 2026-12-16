using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 던전 구조 검증 (docs/specs/DUNGEON_SCHEMA.md §2). 외부 입력을 신뢰하지 않는다: null이나 이상한 값에도 예외를 던지지 않고 오류 목록으로 보고한다.
    /// 같은 입력은 같은 순서의 오류를 낸다(결정적). 도달 가능성 같은 의미 검증은 솔버(M2)의 몫이다.
    /// </summary>
    public static class DungeonValidator
    {
        public static List<ValidationError> Validate(DungeonData dungeon)
        {
            var errors = new List<ValidationError>();
            if (dungeon == null)
            {
                Add(errors, ValidationCode.NullField, "$", "dungeon is null");
                return errors;
            }

            if (dungeon.SchemaVersion != DungeonLimits.SupportedSchemaVersion)
            {
                Add(errors, ValidationCode.UnsupportedSchemaVersion, "schemaVersion",
                    "unsupported schemaVersion " + dungeon.SchemaVersion);
            }

            CheckId(errors, dungeon.Id, "id");

            if (dungeon.Name == null)
            {
                Add(errors, ValidationCode.NullField, "name", "name is null");
            }
            else if (dungeon.Name.Length > DungeonLimits.MaxNameLength)
            {
                Add(errors, ValidationCode.NameTooLong, "name",
                    "name length " + dungeon.Name.Length + " exceeds " + DungeonLimits.MaxNameLength);
            }

            if (dungeon.Author == null)
            {
                Add(errors, ValidationCode.NullField, "author", "author is null");
            }

            // 방 id 집합과 엔티티 id 집합(던전 전체에서 유일)을 먼저 모은다. 참조 검사에 쓴다.
            var roomSizes = new Dictionary<string, GridSize>();
            var entityTypes = new Dictionary<string, EntityType>(); // id -> type

            if (dungeon.Rooms == null)
            {
                Add(errors, ValidationCode.NullField, "rooms", "rooms is null");
            }
            else
            {
                if (dungeon.Rooms.Count > DungeonLimits.MaxRooms)
                {
                    Add(errors, ValidationCode.TooManyRooms, "rooms",
                        dungeon.Rooms.Count + " rooms exceeds " + DungeonLimits.MaxRooms);
                }

                for (int i = 0; i < dungeon.Rooms.Count; i++)
                {
                    ValidateRoom(errors, dungeon.Rooms[i], "rooms[" + i + "]", roomSizes, entityTypes);
                }

                CheckLayouts(errors, dungeon.Rooms);
                CheckBlockResets(errors, dungeon);

                // switch targets는 모든 엔티티 id가 모인 뒤에 검사한다.
                for (int i = 0; i < dungeon.Rooms.Count; i++)
                {
                    CheckTargets(errors, dungeon.Rooms[i], "rooms[" + i + "]", entityTypes);
                }
            }

            if (dungeon.Links == null)
            {
                Add(errors, ValidationCode.NullField, "links", "links is null");
            }
            else
            {
                for (int i = 0; i < dungeon.Links.Count; i++)
                {
                    LinkData link = dungeon.Links[i];
                    string path = "links[" + i + "]";
                    if (link == null)
                    {
                        Add(errors, ValidationCode.NullField, path, "link is null");
                        continue;
                    }

                    CheckEndpoint(errors, link.From, path + ".from", roomSizes);
                    CheckEndpoint(errors, link.To, path + ".to", roomSizes);
                }
            }

            CheckEndpoint(errors, dungeon.Start, "start", roomSizes);

            if (dungeon.Goal == null)
            {
                Add(errors, ValidationCode.NullField, "goal", "goal is null");
            }
            else
            {
                CheckPoint(errors, dungeon.Goal.Room, dungeon.Goal.Pos, "goal", roomSizes);
            }

            return errors;
        }

        // docs/specs/_archive/m5-1-editor-ux.md §4.1: layout은 선택, 있으면 범위 안이고 서로 다른 방과 겹치지 않는다.
        private static void CheckLayouts(List<ValidationError> errors, List<RoomData> rooms)
        {
            var seen = new Dictionary<long, int>();
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomData room = rooms[i];
                if (room == null || room.Layout == null)
                {
                    continue;
                }

                string path = "rooms[" + i + "].layout";
                int x = room.Layout.X;
                int y = room.Layout.Y;
                int max = DungeonLimits.MaxLayoutCoord;
                if (x < -max || x > max || y < -max || y > max)
                {
                    Add(errors, ValidationCode.LayoutOutOfRange, path,
                        "layout (" + x + "," + y + ") is outside +-" + max);
                    continue;
                }

                long key = (long)(x + max) * 1000 + (y + max);
                if (seen.ContainsKey(key))
                {
                    Add(errors, ValidationCode.DuplicateRoomLayout, path,
                        "layout (" + x + "," + y + ") is already used by rooms[" + seen[key] + "]");
                }
                else
                {
                    seen[key] = i;
                }
            }
        }

        // docs/specs/_archive/m4-1-play-ux.md §4.2: block_reset은 방당 1개, 바닥 칸 위, 다른 엔티티/시작/목표/링크 끝점과 겹치지 않는다.
        // (밀기 블록의 초기 칸과 겹치지 않는다는 조건은 "다른 엔티티와 겹치지 않음"에 포함된다: 블록의 초기 칸은 그 블록 엔티티의 칸이다.)
        private static void CheckBlockResets(List<ValidationError> errors, DungeonData dungeon)
        {
            for (int i = 0; i < dungeon.Rooms.Count; i++)
            {
                RoomData room = dungeon.Rooms[i];
                if (room == null || room.Entities == null)
                {
                    continue;
                }

                int count = 0;
                for (int j = 0; j < room.Entities.Count; j++)
                {
                    EntityData e = room.Entities[j];
                    if (e == null || e.Type != EntityType.BlockReset)
                    {
                        continue;
                    }

                    count++;
                    string path = "rooms[" + i + "].entities[" + j + "]";
                    if (count > DungeonLimits.MaxBlockResetsPerRoom)
                    {
                        Add(errors, ValidationCode.TooManyBlockResets, path,
                            "at most " + DungeonLimits.MaxBlockResetsPerRoom + " block_reset per room");
                    }

                    // 범위 밖이거나 타일이 비정상이면 PositionOutOfRange/TilesSizeMismatch가 따로 보고하므로 여기서는 타일이 있는데 바닥이 아닌 칸만 다룬다.
                    if (HasTile(room, e.Pos) && !IsFloorCell(room, e.Pos))
                    {
                        Add(errors, ValidationCode.InvalidBlockResetPlacement, path + ".pos", "block_reset must stand on a floor tile");
                    }

                    for (int k = 0; k < room.Entities.Count; k++)
                    {
                        EntityData other = room.Entities[k];
                        if (k != j && other != null && other.Pos.X == e.Pos.X && other.Pos.Y == e.Pos.Y)
                        {
                            Add(errors, ValidationCode.InvalidBlockResetPlacement, path + ".pos",
                                "block_reset overlaps entity '" + other.Id + "'");
                            break;
                        }
                    }

                    // 기둥은 밀기 블록의 초기 칸(그 블록 엔티티의 칸)과 상하좌우로 인접할 수 없다: 플레이어는 기둥과 인접한 칸에서만 F를
                    // 누를 수 있으므로, 이 규칙이 있으면 플레이어가 블록이 돌아올 칸에 서 있는 일이 없다(docs/specs/_archive/m4-1-play-ux.md §4.2).
                    for (int k = 0; k < room.Entities.Count; k++)
                    {
                        EntityData other = room.Entities[k];
                        if (other != null && other.Type == EntityType.PushBlock
                            && System.Math.Abs(other.Pos.X - e.Pos.X) + System.Math.Abs(other.Pos.Y - e.Pos.Y) == 1)
                        {
                            Add(errors, ValidationCode.InvalidBlockResetPlacement, path + ".pos",
                                "block_reset may not be next to the initial cell of push block '" + other.Id + "'");
                            break;
                        }
                    }

                    if (IsEndpointCell(dungeon, room.Id, e.Pos))
                    {
                        Add(errors, ValidationCode.InvalidBlockResetPlacement, path + ".pos",
                            "block_reset overlaps start, goal or a link endpoint");
                    }
                }
            }
        }

        private static bool HasTile(RoomData room, GridPos pos)
        {
            return room.Tiles != null && pos.Y >= 0 && pos.Y < room.Tiles.Count && room.Tiles[pos.Y] != null
                && pos.X >= 0 && pos.X < room.Tiles[pos.Y].Length;
        }

        private static bool IsFloorCell(RoomData room, GridPos pos)
        {
            return HasTile(room, pos) && room.Tiles[pos.Y][pos.X] == TileLegend.Floor;
        }

        private static bool IsEndpointCell(DungeonData d, string roomId, GridPos pos)
        {
            if (roomId == null)
            {
                return false;
            }

            if (d.Start != null && d.Start.Room == roomId && d.Start.Pos.X == pos.X && d.Start.Pos.Y == pos.Y)
            {
                return true;
            }

            if (d.Goal != null && d.Goal.Room == roomId && d.Goal.Pos.X == pos.X && d.Goal.Pos.Y == pos.Y)
            {
                return true;
            }

            if (d.Links != null)
            {
                foreach (LinkData l in d.Links)
                {
                    if (l == null)
                    {
                        continue;
                    }

                    if ((l.From != null && l.From.Room == roomId && l.From.Pos.X == pos.X && l.From.Pos.Y == pos.Y)
                        || (l.To != null && l.To.Room == roomId && l.To.Pos.X == pos.X && l.To.Pos.Y == pos.Y))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void ValidateRoom(List<ValidationError> errors, RoomData room, string path,
            Dictionary<string, GridSize> roomSizes, Dictionary<string, EntityType> entityTypes)
        {
            if (room == null)
            {
                Add(errors, ValidationCode.NullField, path, "room is null");
                return;
            }

            if (room.Theme != null && !RoomTheme.IsKnown(room.Theme))
            {
                Add(errors, ValidationCode.InvalidTheme, path + ".theme", "theme must be stone, forest or water");
            }

            if (CheckId(errors, room.Id, path + ".id"))
            {
                if (roomSizes.ContainsKey(room.Id))
                {
                    Add(errors, ValidationCode.DuplicateRoomId, path + ".id", "duplicate room id '" + room.Id + "'");
                }
                else
                {
                    roomSizes[room.Id] = room.Size;
                }
            }

            GridSize size = room.Size;
            if (size.W <= 0 || size.H <= 0)
            {
                Add(errors, ValidationCode.InvalidRoomSize, path + ".size",
                    "size " + size.W + "x" + size.H + " must be positive");
            }
            else if (size.W > DungeonLimits.MaxRoomWidth || size.H > DungeonLimits.MaxRoomHeight)
            {
                Add(errors, ValidationCode.RoomTooLarge, path + ".size",
                    "size " + size.W + "x" + size.H + " exceeds " +
                    DungeonLimits.MaxRoomWidth + "x" + DungeonLimits.MaxRoomHeight);
            }

            ValidateTiles(errors, room, path);

            if (room.Entities == null)
            {
                Add(errors, ValidationCode.NullField, path + ".entities", "entities is null");
                return;
            }

            if (room.Entities.Count > DungeonLimits.MaxEntitiesPerRoom)
            {
                Add(errors, ValidationCode.TooManyEntities, path + ".entities",
                    room.Entities.Count + " entities exceeds " + DungeonLimits.MaxEntitiesPerRoom);
            }

            for (int i = 0; i < room.Entities.Count; i++)
            {
                EntityData entity = room.Entities[i];
                string epath = path + ".entities[" + i + "]";
                if (entity == null)
                {
                    Add(errors, ValidationCode.NullField, epath, "entity is null");
                    continue;
                }

                if (CheckId(errors, entity.Id, epath + ".id"))
                {
                    if (entityTypes.ContainsKey(entity.Id))
                    {
                        Add(errors, ValidationCode.DuplicateEntityId, epath + ".id",
                            "duplicate entity id '" + entity.Id + "'");
                    }
                    else
                    {
                        entityTypes[entity.Id] = entity.Type;
                    }
                }

                if (entity.Type == EntityType.Unknown || !Enum.IsDefined(typeof(EntityType), entity.Type))
                {
                    Add(errors, ValidationCode.UnknownEntityType, epath + ".type", "unknown entity type");
                }
                else
                {
                    ValidateParams(errors, entity, epath);
                    ValidateFacing(errors, entity, epath);
                }

                if (!InRange(entity.Pos, size))
                {
                    Add(errors, ValidationCode.PositionOutOfRange, epath + ".pos",
                        "pos (" + entity.Pos.X + "," + entity.Pos.Y + ") is outside " + size.W + "x" + size.H);
                }
            }
        }

        private static void ValidateTiles(List<ValidationError> errors, RoomData room, string path)
        {
            if (room.Tiles == null)
            {
                Add(errors, ValidationCode.NullField, path + ".tiles", "tiles is null");
                return;
            }

            if (room.Tiles.Count != room.Size.H)
            {
                Add(errors, ValidationCode.TilesSizeMismatch, path + ".tiles",
                    "tiles has " + room.Tiles.Count + " rows, size.h is " + room.Size.H);
            }

            for (int y = 0; y < room.Tiles.Count; y++)
            {
                string row = room.Tiles[y];
                string rpath = path + ".tiles[" + y + "]";
                if (row == null)
                {
                    Add(errors, ValidationCode.NullField, rpath, "row is null");
                    continue;
                }

                if (row.Length != room.Size.W)
                {
                    Add(errors, ValidationCode.TilesSizeMismatch, rpath,
                        "row length " + row.Length + ", size.w is " + room.Size.W);
                }

                for (int x = 0; x < row.Length; x++)
                {
                    if (!TileLegend.IsKnown(row[x]))
                    {
                        Add(errors, ValidationCode.UnknownTile, rpath,
                            "unknown tile character at column " + x);
                        break; // 행마다 한 번만 보고한다.
                    }
                }
            }
        }

        // docs/specs/_archive/entity-facing.md §4.2
        private static void ValidateFacing(List<ValidationError> errors, EntityData entity, string path)
        {
            if (!entity.Facing.HasValue)
            {
                return;
            }

            if (!EntityFacing.IsAllowed(entity.Type))
            {
                Add(errors, ValidationCode.FacingNotAllowed, path + ".facing", "this entity type takes no facing");
            }
            else if (!EntityFacing.IsValid(entity.Facing.Value))
            {
                Add(errors, ValidationCode.InvalidFacing, path + ".facing", "facing must be 0, 90, 180 or 270");
            }
        }

        // docs/specs/DUNGEON_SCHEMA.md §2.3
        private static void ValidateParams(List<ValidationError> errors, EntityData entity, string path)
        {
            EntityParams p = entity.Params;
            switch (entity.Type)
            {
                case EntityType.DoorLocked:
                    if (p == null || !LockNames.IsKnown(p.Lock))
                    {
                        Add(errors, ValidationCode.InvalidLockParam,
                            p == null ? path + ".params" : path + ".params.lock",
                            "lock must be " + LockNames.KeySmall + " or " + LockNames.KeyBoss);
                    }

                    if (p != null && p.Targets != null)
                    {
                        Add(errors, ValidationCode.ParamsNotAllowed, path + ".params.targets",
                            "door_locked allows only lock");
                    }

                    break;
                case EntityType.Switch:
                    if (p == null || p.Targets == null || p.Targets.Count == 0)
                    {
                        Add(errors, ValidationCode.InvalidTargetsParam,
                            p == null ? path + ".params" : path + ".params.targets",
                            "switch needs at least one target");
                    }

                    if (p != null && p.Lock != null)
                    {
                        Add(errors, ValidationCode.ParamsNotAllowed, path + ".params.lock",
                            "switch allows only targets");
                    }

                    break;
                default:
                    if (p != null)
                    {
                        Add(errors, ValidationCode.ParamsNotAllowed, path + ".params",
                            "this entity type takes no params");
                    }

                    break;
            }
        }

        private static void CheckTargets(List<ValidationError> errors, RoomData room, string path, Dictionary<string, EntityType> entityTypes)
        {
            if (room == null || room.Entities == null)
            {
                return;
            }

            for (int i = 0; i < room.Entities.Count; i++)
            {
                EntityData entity = room.Entities[i];
                if (entity == null || entity.Params == null || entity.Params.Targets == null)
                {
                    continue;
                }

                for (int t = 0; t < entity.Params.Targets.Count; t++)
                {
                    string target = entity.Params.Targets[t];
                    string tpath = path + ".entities[" + i + "].params.targets[" + t + "]";
                    EntityType targetType = EntityType.Unknown;
                    if (target == null || !entityTypes.TryGetValue(target, out targetType))
                    {
                        Add(errors, ValidationCode.UnknownEntityReference, tpath,
                            "unknown entity id '" + target + "'");
                    }
                    else if (entity.Type == EntityType.Switch && targetType != EntityType.DoorSwitch)
                    {
                        Add(errors, ValidationCode.InvalidTargetsParam, tpath,
                            "switch target must be door_switch");
                    }
                }
            }
        }

        private static void CheckEndpoint(List<ValidationError> errors, EndpointData endpoint, string path,
            Dictionary<string, GridSize> roomSizes)
        {
            if (endpoint == null)
            {
                Add(errors, ValidationCode.NullField, path, "endpoint is null");
                return;
            }

            CheckPoint(errors, endpoint.Room, endpoint.Pos, path, roomSizes);
        }

        private static void CheckPoint(List<ValidationError> errors, string room, GridPos pos, string path,
            Dictionary<string, GridSize> roomSizes)
        {
            GridSize size;
            if (room == null || !roomSizes.TryGetValue(room, out size))
            {
                Add(errors, ValidationCode.UnknownRoomReference, path + ".room", "unknown room id '" + room + "'");
                return;
            }

            if (!InRange(pos, size))
            {
                Add(errors, ValidationCode.PositionOutOfRange, path + ".pos",
                    "pos (" + pos.X + "," + pos.Y + ") is outside " + size.W + "x" + size.H);
            }
        }

        private static bool CheckId(List<ValidationError> errors, string id, string path)
        {
            if (string.IsNullOrEmpty(id))
            {
                Add(errors, ValidationCode.EmptyId, path, "id is null or empty");
                return false;
            }

            return true;
        }

        private static bool InRange(GridPos pos, GridSize size)
        {
            return pos.X >= 0 && pos.Y >= 0 && pos.X < size.W && pos.Y < size.H;
        }

        private static void Add(List<ValidationError> errors, ValidationCode code, string path, string message)
        {
            errors.Add(new ValidationError(code, path, message));
        }
    }
}
