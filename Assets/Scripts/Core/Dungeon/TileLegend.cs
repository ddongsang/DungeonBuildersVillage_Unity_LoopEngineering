namespace DBV.Core.Dungeon
{
    /// <summary>
    /// tiles 문자 범례의 단일 정의. 새 타일 문자는 여기에서만 추가한다.
    /// </summary>
    public static class TileLegend
    {
        public const char Wall = '#';
        public const char Floor = '.';
        public const char Pit = '~';

        public static bool IsKnown(char c)
        {
            return c == Wall || c == Floor || c == Pit;
        }
    }
}
