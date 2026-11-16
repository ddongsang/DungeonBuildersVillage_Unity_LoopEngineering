namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 던전 한도. 전부 [임시] 값(docs/specs/DUNGEON_SCHEMA.md §2). 확정 전이므로 이 파일에서만 바꾼다.
    /// 파일 크기 한도(256 KB)는 직렬화 단계의 책임이라 여기에 두지 않는다.
    /// </summary>
    public static class DungeonLimits
    {
        public const int SupportedSchemaVersion = 1;
        public const int MaxRooms = 30;
        public const int MaxEntitiesPerRoom = 100;
        public const int MaxRoomWidth = 16;
        public const int MaxRoomHeight = 12;
        public const int MaxNameLength = 40;
    }
}
