namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 던전 한도. 전부 [임시] 값(docs/specs/DUNGEON_SCHEMA.md §2). 확정 전이므로 이 파일에서만 바꾼다.
    /// 파일 크기와 JSON 깊이 한도는 읽기 단계(DungeonReader)가 쓴다.
    /// </summary>
    public static class DungeonLimits
    {
        public const int SupportedSchemaVersion = 1;
        public const int MaxRooms = 30;
        public const int MaxEntitiesPerRoom = 100;
        public const int MaxRoomWidth = 16;
        public const int MaxRoomHeight = 12;
        public const int MaxNameLength = 40;

        /// <summary>UTF-8 바이트 기준 파일 크기 한도(256 KB).</summary>
        public const int MaxFileBytes = 262144;

        /// <summary>JSON 중첩 깊이 한도. 최상위 객체가 1단계. 정상 파일은 약 8단계.</summary>
        public const int MaxJsonDepth = 16;
    }
}
