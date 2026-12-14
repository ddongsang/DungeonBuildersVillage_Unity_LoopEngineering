namespace DBV.Core.Common
{
    /// <summary>
    /// 저장 키 형식 규칙. 키는 파일에서 오는 신뢰하지 않는 문자열이라 경로 이탈을 막기 위해 문자를 제한한다.
    /// 던전 저장소(StorageKey)와 마을 저장 파일이 같은 규칙을 쓴다(서로 참조하지 않아도 되게 여기에 둔다).
    /// </summary>
    public static class KeyRule
    {
        public const int MaxLength = 64;

        public static bool IsValid(string key)
        {
            if (key == null || key.Length < 1 || key.Length > MaxLength)
            {
                return false;
            }

            foreach (char c in key)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
