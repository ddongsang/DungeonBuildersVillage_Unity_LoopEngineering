using System.Collections.Generic;
using System.Globalization;

namespace DBV.Unity
{
    public enum UiLanguage
    {
        En = 0,
        Ko = 1,
    }

    /// <summary>
    /// 화면에 보이는 고정 문구는 모두 키로 부른다 (docs/specs/m6-3-ui-art.md §4.1). 표는 UiTextEn / UiTextKo.
    /// 현재 언어에 키가 없으면 영문을 쓰고, 영문에도 없으면 키 이름을 돌려준다. 기본 언어는 영문이다.
    /// 사용자 입력/외부 유래 문자열(던전 이름, 파일 이름)은 DisplayNames.Sanitize를 따로 거친다.
    /// </summary>
    public static class UiText
    {
        public static UiLanguage Current { get; set; } = UiLanguage.En;

        public static string Get(string key)
        {
            string value;
            if (TableFor(Current).TryGetValue(key, out value))
            {
                return value;
            }

            if (TableFor(UiLanguage.En).TryGetValue(key, out value))
            {
                return value;
            }

            return key;
        }

        /// <summary>{0}, {1} 자리를 채운다. 숫자 서식은 항상 InvariantCulture다.</summary>
        public static string Format(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, Get(key), args);
        }

        /// <summary>시험용: 언어의 표 전체(읽기 전용으로 쓸 것).</summary>
        public static IReadOnlyDictionary<string, string> TableFor(UiLanguage language)
        {
            return language == UiLanguage.Ko ? UiTextKo.Table : UiTextEn.Table;
        }
    }
}
