using DBV.Core.Dungeon.Edit;

namespace DBV.Core.Dungeon.Share
{
    /// <summary>공유 한도와 형식 상수. 전부 [임시] (docs/specs/_archive/m6-share.md §7). 확정 전이므로 이 파일에서만 바꾼다.</summary>
    public static class ShareLimits
    {
        public const int SchemaVersion = 1;

        /// <summary>봉투(JSON) 최대 UTF-8 바이트. 던전 한도 + 증명 한도 + 여유.</summary>
        public const int MaxShareBytes = DungeonLimits.MaxFileBytes + ClearProof.MaxJsonBytes + 4096;

        public const string CodePrefix = "DBV1:";

        /// <summary>공유 코드 최대 글자 수. 압축이 전혀 안 되는 최악의 입력(base64 4/3배)에 여유를 더한 값.</summary>
        public const int MaxShareCodeChars = (MaxShareBytes / 3 + 1) * 4 + 1024 + 5;

        /// <summary>가져온 던전 키: 접두사 + 내용 해시 앞 글자 수.</summary>
        public const string ImportedKeyPrefix = "i";
        public const int ImportedKeyHashChars = 12;
    }
}
