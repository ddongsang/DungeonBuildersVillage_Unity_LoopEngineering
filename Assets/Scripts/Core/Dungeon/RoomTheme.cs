namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 방 컨셉 (docs/specs/_archive/combat-and-look.md §4.4). 방의 선택 필드 <c>theme</c>이고 **화면 전용**이다: 플레이, 솔버, 비용, 클리어 증명에 영향이 없다.
    /// 생략(null)은 석조와 같다. Writer는 석조이면 쓰지 않아 기존 던전의 ContentHash가 변하지 않는다.
    /// </summary>
    public static class RoomTheme
    {
        public const string Stone = "stone";
        public const string Forest = "forest";
        public const string Water = "water";

        /// <summary>에디터가 돌아가며 고르는 순서.</summary>
        public static readonly string[] All = { Stone, Forest, Water };

        public static bool IsKnown(string theme)
        {
            return theme == Stone || theme == Forest || theme == Water;
        }

        /// <summary>null(생략)을 석조로 푼다. 모르는 값도 석조로 본다(검증을 통과한 데이터에는 없다).</summary>
        public static string Resolve(string theme)
        {
            return IsKnown(theme) ? theme : Stone;
        }

        /// <summary>에디터 버튼의 다음 컨셉(석조 → 숲 → 수중 → 석조).</summary>
        public static string Next(string theme)
        {
            string current = Resolve(theme);
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i] == current)
                {
                    return All[(i + 1) % All.Length];
                }
            }

            return Stone;
        }

        /// <summary>파일에 쓸 값: 석조는 생략(null).</summary>
        public static string ForFile(string theme)
        {
            string t = Resolve(theme);
            return t == Stone ? null : t;
        }
    }
}
