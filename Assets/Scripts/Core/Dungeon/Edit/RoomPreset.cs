using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>
    /// 방 프리셋 (docs/specs/_archive/m5-3-room-preset.md). 방 하나의 내용물 틀이다. Room은 던전의 방과 같은 모델이고
    /// 엔티티 id와 스위치 대상은 프리셋 안에서만 의미 있는 지역 id다(적용할 때 새 id로 바뀐다).
    /// 이름은 없다(썸네일로 구분). 시작/출구/링크/배치 슬롯 정보는 담지 않는다.
    /// </summary>
    public sealed class RoomPreset
    {
        public string Id;
        public bool IsBuiltIn;
        public RoomData Room;
    }

    public enum PresetErrorCode
    {
        NullPreset,
        InvalidId,
        SizeOutOfRange,
        TilesMismatch,
        UnknownTile,
        HasLayout,
        TooManyEntities,
        NullEntity,
        EmptyEntityId,
        DuplicateEntityId,
        UnsupportedType,
        PositionOutOfRange,
        NotFloor,
        CellShared,
        TooManyBlockResets,
        AdjacentBlockAndReset,
        InvalidParams,
        InvalidTarget
    }

    /// <summary>코드와 위치(경로)를 가진 프리셋 검증 오류.</summary>
    public readonly struct PresetError
    {
        public PresetErrorCode Code { get; }
        public string Path { get; }

        public PresetError(PresetErrorCode code, string path)
        {
            Code = code;
            Path = path;
        }

        public override string ToString()
        {
            return Code + " @ " + Path;
        }
    }

    /// <summary>
    /// 프리셋 한 개가 편집기 불변식을 만족하는지 방 하나만으로 판정한다(spec §4.3). 내장, 사용자 저장본,
    /// 파일에서 읽은 것이 모두 같은 검증을 통과해야 쓸 수 있다. 어떤 입력에도 예외를 던지지 않는다.
    /// </summary>
    public static class RoomPresetValidator
    {
        public static List<PresetError> Validate(RoomPreset preset)
        {
            var errors = new List<PresetError>();
            if (preset == null || preset.Room == null)
            {
                errors.Add(new PresetError(PresetErrorCode.NullPreset, "$"));
                return errors;
            }

            if (!StorageKey.IsValid(preset.Id))
            {
                errors.Add(new PresetError(PresetErrorCode.InvalidId, "id"));
            }

            ValidateRoom(preset.Room, errors);
            return errors;
        }

        public static bool IsValid(RoomPreset preset)
        {
            return Validate(preset).Count == 0;
        }

        private static void ValidateRoom(RoomData room, List<PresetError> errors)
        {
            if (room.Layout != null)
            {
                errors.Add(new PresetError(PresetErrorCode.HasLayout, "layout"));
            }

            int w = room.Size.W;
            int h = room.Size.H;
            if (w < DungeonEditor.MinRoomSize || h < DungeonEditor.MinRoomSize
                || w > DungeonLimits.MaxRoomWidth || h > DungeonLimits.MaxRoomHeight)
            {
                errors.Add(new PresetError(PresetErrorCode.SizeOutOfRange, "size"));
                return;
            }

            if (room.Tiles == null || room.Tiles.Count != h)
            {
                errors.Add(new PresetError(PresetErrorCode.TilesMismatch, "tiles"));
                return;
            }

            bool tilesOk = true;
            for (int y = 0; y < h; y++)
            {
                string row = room.Tiles[y];
                if (row == null || row.Length != w)
                {
                    errors.Add(new PresetError(PresetErrorCode.TilesMismatch, "tiles[" + y + "]"));
                    tilesOk = false;
                    continue;
                }

                foreach (char c in row)
                {
                    if (!TileLegend.IsKnown(c))
                    {
                        errors.Add(new PresetError(PresetErrorCode.UnknownTile, "tiles[" + y + "]"));
                        tilesOk = false;
                        break;
                    }
                }
            }

            if (room.Entities == null)
            {
                errors.Add(new PresetError(PresetErrorCode.TilesMismatch, "entities"));
                return;
            }

            if (room.Entities.Count > DungeonLimits.MaxEntitiesPerRoom)
            {
                errors.Add(new PresetError(PresetErrorCode.TooManyEntities, "entities"));
                return;
            }

            var types = new Dictionary<string, EntityType>(StringComparer.Ordinal);
            foreach (EntityData e in room.Entities)
            {
                if (e != null && !string.IsNullOrEmpty(e.Id) && !types.ContainsKey(e.Id))
                {
                    types[e.Id] = e.Type;
                }
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var cells = new HashSet<string>(StringComparer.Ordinal);
            int resets = 0;
            for (int i = 0; i < room.Entities.Count; i++)
            {
                EntityData e = room.Entities[i];
                string path = "entities[" + i + "]";
                if (e == null)
                {
                    errors.Add(new PresetError(PresetErrorCode.NullEntity, path));
                    continue;
                }

                if (string.IsNullOrEmpty(e.Id))
                {
                    errors.Add(new PresetError(PresetErrorCode.EmptyEntityId, path + ".id"));
                }
                else if (!seenIds.Add(e.Id))
                {
                    errors.Add(new PresetError(PresetErrorCode.DuplicateEntityId, path + ".id"));
                }

                if (!EditorPalette.IsAllowed(e.Type))
                {
                    errors.Add(new PresetError(PresetErrorCode.UnsupportedType, path + ".type"));
                }

                bool inside = e.Pos.X >= 0 && e.Pos.Y >= 0 && e.Pos.X < w && e.Pos.Y < h;
                if (!inside)
                {
                    errors.Add(new PresetError(PresetErrorCode.PositionOutOfRange, path + ".pos"));
                }
                else
                {
                    if (tilesOk && room.Tiles[e.Pos.Y][e.Pos.X] != TileLegend.Floor)
                    {
                        errors.Add(new PresetError(PresetErrorCode.NotFloor, path + ".pos"));
                    }

                    if (!cells.Add(e.Pos.X + "|" + e.Pos.Y))
                    {
                        errors.Add(new PresetError(PresetErrorCode.CellShared, path + ".pos"));
                    }
                }

                if (e.Type == EntityType.BlockReset)
                {
                    resets++;
                }

                ValidateParams(e, path, types, errors);
            }

            if (resets > DungeonLimits.MaxBlockResetsPerRoom)
            {
                errors.Add(new PresetError(PresetErrorCode.TooManyBlockResets, "entities"));
            }

            foreach (EntityData reset in room.Entities)
            {
                if (reset == null || reset.Type != EntityType.BlockReset)
                {
                    continue;
                }

                foreach (EntityData block in room.Entities)
                {
                    if (block != null && block.Type == EntityType.PushBlock
                        && Math.Abs(block.Pos.X - reset.Pos.X) + Math.Abs(block.Pos.Y - reset.Pos.Y) == 1)
                    {
                        errors.Add(new PresetError(PresetErrorCode.AdjacentBlockAndReset, "entities"));
                    }
                }
            }
        }

        private static void ValidateParams(EntityData e, string path, Dictionary<string, EntityType> types, List<PresetError> errors)
        {
            EntityParams p = e.Params;
            switch (e.Type)
            {
                case EntityType.DoorLocked:
                    if (p == null || !LockNames.IsKnown(p.Lock) || p.Targets != null)
                    {
                        errors.Add(new PresetError(PresetErrorCode.InvalidParams, path + ".params"));
                    }

                    break;
                case EntityType.Switch:
                    if (p == null || p.Targets == null || p.Lock != null)
                    {
                        errors.Add(new PresetError(PresetErrorCode.InvalidParams, path + ".params"));
                        break;
                    }

                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int t = 0; t < p.Targets.Count; t++)
                    {
                        string target = p.Targets[t];
                        EntityType targetType;
                        if (target == null || !seen.Add(target) || !types.TryGetValue(target, out targetType)
                            || targetType != EntityType.DoorSwitch)
                        {
                            errors.Add(new PresetError(PresetErrorCode.InvalidTarget, path + ".params.targets[" + t + "]"));
                        }
                    }

                    break;
                default:
                    if (p != null)
                    {
                        errors.Add(new PresetError(PresetErrorCode.InvalidParams, path + ".params"));
                    }

                    break;
            }
        }
    }

    /// <summary>썸네일 한 칸의 종류. 색은 Unity 쪽이 ArtManifest ID로 정한다.</summary>
    public enum ThumbCell
    {
        Floor = 0,
        Wall,
        Pit,
        Key,
        Door,
        Switch,
        Block,
        Reset,
        Enemy,
        Boss,
        Other
    }

    /// <summary>프리셋 모양을 칸 종류 격자로 만든다(순수 로직, 결정적). 이미지 파일은 쓰지 않는다.</summary>
    public sealed class PresetThumbnail
    {
        public int W { get; private set; }

        public int H { get; private set; }

        private readonly ThumbCell[] _cells;

        private PresetThumbnail(int w, int h)
        {
            W = w;
            H = h;
            _cells = new ThumbCell[w * h];
        }

        public ThumbCell At(int x, int y)
        {
            return _cells[y * W + x];
        }

        /// <summary>검증되지 않은 방이어도 예외 없이 그린다(범위 밖/모르는 값은 건너뜀). 방이 없으면 null.</summary>
        public static PresetThumbnail Build(RoomData room)
        {
            if (room == null || room.Size.W < 1 || room.Size.H < 1
                || room.Size.W > DungeonLimits.MaxRoomWidth || room.Size.H > DungeonLimits.MaxRoomHeight)
            {
                return null;
            }

            var t = new PresetThumbnail(room.Size.W, room.Size.H);
            for (int y = 0; y < t.H; y++)
            {
                string row = room.Tiles != null && y < room.Tiles.Count ? room.Tiles[y] : null;
                for (int x = 0; x < t.W; x++)
                {
                    char c = row != null && x < row.Length ? row[x] : TileLegend.Floor;
                    t._cells[y * t.W + x] = c == TileLegend.Wall ? ThumbCell.Wall : c == TileLegend.Pit ? ThumbCell.Pit : ThumbCell.Floor;
                }
            }

            if (room.Entities != null)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e != null && e.Pos.X >= 0 && e.Pos.Y >= 0 && e.Pos.X < t.W && e.Pos.Y < t.H)
                    {
                        t._cells[e.Pos.Y * t.W + e.Pos.X] = CellOf(e.Type);
                    }
                }
            }

            return t;
        }

        private static ThumbCell CellOf(EntityType type)
        {
            switch (type)
            {
                case EntityType.KeySmall:
                case EntityType.KeyBoss:
                    return ThumbCell.Key;
                case EntityType.DoorLocked:
                case EntityType.DoorSwitch:
                    return ThumbCell.Door;
                case EntityType.Switch:
                    return ThumbCell.Switch;
                case EntityType.PushBlock:
                    return ThumbCell.Block;
                case EntityType.BlockReset:
                    return ThumbCell.Reset;
                case EntityType.EnemyBasic:
                    return ThumbCell.Enemy;
                case EntityType.Boss:
                    return ThumbCell.Boss;
                default:
                    return ThumbCell.Other;
            }
        }
    }
}
