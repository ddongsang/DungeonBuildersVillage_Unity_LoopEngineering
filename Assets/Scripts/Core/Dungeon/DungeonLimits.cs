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

        /// <summary>한 방에 둘 수 있는 block_reset 수 (docs/specs/_archive/m4-1-play-ux.md §4.2, 사람이 확정).</summary>
        public const int MaxBlockResetsPerRoom = 1;

        /// <summary>[임시] 방 배치 슬롯 좌표 범위: -MaxLayoutCoord ≤ x, y ≤ MaxLayoutCoord (M5.1 §4.1).</summary>
        public const int MaxLayoutCoord = 64;

        /// <summary>[임시] 자동 배치의 가로 줄바꿈 칸 수(행 우선).</summary>
        public const int AutoLayoutColumns = 5;

        /// <summary>UTF-8 바이트 기준 파일 크기 한도(256 KB).</summary>
        public const int MaxFileBytes = 262144;

        /// <summary>[임시] 프리셋 파일 크기 한도(64 KB). docs/specs/_archive/m5-3-room-preset.md §4.5.</summary>
        public const int MaxPresetFileBytes = 65536;

        /// <summary>[임시] 사용자 프리셋 최대 개수.</summary>
        public const int MaxUserPresets = 30;

        /// <summary>JSON 중첩 깊이 한도. 최상위 객체가 1단계. 정상 파일은 약 8단계.</summary>
        public const int MaxJsonDepth = 16;
    }
}
