using System;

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

        /// <summary>
        /// 서 있을 수 있는 타일의 지형 id(Assets/Resources/Data/Combat/TerrainData.csv의 Id). 새 타일 문자를 더하는 사람은 여기서 지형 id도 정한다
        /// (docs/specs/_archive/m6-7-knockback-slide.md §4.5). 벽과 구덩이는 서 있을 수 없어 지형이 없고, 호출하면 예외다(조용히 바닥으로 취급하지 않는다).
        /// </summary>
        public static string TerrainIdOf(char tile)
        {
            if (tile == Floor)
            {
                return "floor";
            }

            throw new ArgumentException("tile '" + tile + "' cannot be stood on and has no terrain");
        }

        /// <summary>지형 id가 있는(서 있을 수 있는) 타일 문자들. 시험이 모든 지형 id가 TerrainData.csv에 있는지 확인하는 데 쓴다.</summary>
        public static readonly char[] StandableTiles = { Floor };
    }
}
