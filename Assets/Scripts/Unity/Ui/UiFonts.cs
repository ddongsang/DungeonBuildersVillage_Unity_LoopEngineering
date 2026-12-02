using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// UI 글꼴 조회는 이 클래스 한 곳이다 (docs/specs/_archive/m6-3-ui-art.md §4.2). 영문은 Barlow Condensed, 한글은 Noto Sans KR(영문 글리프도 있음).
    /// 둘 다 동적 글꼴이다. 파일은 Assets/Art/Resources/Fonts 아래에 두고 처음 쓸 때 한 번만 읽어 캐시한다.
    /// 읽지 못하면 유니티 내장 글꼴로 돌아간다(한글은 깨질 수 있다).
    /// </summary>
    public static class UiFonts
    {
        private const string EnPath = "Fonts/BarlowCondensed/BarlowCondensed-Regular";
        private const string KoPath = "Fonts/NotoSansKR/NotoSansKR-Regular";

        private static Font _en;
        private static Font _ko;
        private static Font _fallback;

        public static Font Get()
        {
            return Get(UiText.Current);
        }

        public static Font Get(UiLanguage language)
        {
            if (language == UiLanguage.Ko)
            {
                if (_ko == null)
                {
                    _ko = Resources.Load<Font>(KoPath);
                }

                return _ko != null ? _ko : Fallback();
            }

            if (_en == null)
            {
                _en = Resources.Load<Font>(EnPath);
            }

            return _en != null ? _en : Fallback();
        }

        private static Font Fallback()
        {
            if (_fallback == null)
            {
                _fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return _fallback;
        }
    }
}
