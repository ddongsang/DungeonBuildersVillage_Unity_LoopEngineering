namespace DBV.Core.Dungeon
{
    public enum ValidationCode
    {
        NullField,
        UnsupportedSchemaVersion,
        EmptyId,
        DuplicateRoomId,
        DuplicateEntityId,
        UnknownRoomReference,
        UnknownEntityReference,
        PositionOutOfRange,
        InvalidRoomSize,
        TilesSizeMismatch,
        UnknownTile,
        UnknownEntityType,
        InvalidLockParam,
        InvalidTargetsParam,
        ParamsNotAllowed,
        TooManyRooms,
        TooManyEntities,
        RoomTooLarge,
        NameTooLong,
        LayoutOutOfRange,
        DuplicateRoomLayout,
        TooManyBlockResets,
        InvalidBlockResetPlacement,
        InvalidFacing,
        FacingNotAllowed,

        /// <summary>방 theme이 stone/forest/water가 아니다(docs/specs/_archive/combat-and-look.md §4.4).</summary>
        InvalidTheme
    }

    /// <summary>코드와 위치(경로)를 가진 구조화된 검증 오류. 경로 예: rooms[0].entities[2].pos</summary>
    public readonly struct ValidationError
    {
        public ValidationCode Code { get; }
        public string Path { get; }
        public string Message { get; }

        public ValidationError(ValidationCode code, string path, string message)
        {
            Code = code;
            Path = path;
            Message = message;
        }

        public override string ToString()
        {
            return Code + " @ " + Path + ": " + Message;
        }
    }
}
