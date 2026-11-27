using System.Globalization;
using System.Text;

namespace DBV.Unity
{
    /// <summary>
    /// 신뢰하지 않는 문자열(던전 이름, 파일 이름)을 화면에 쓰기 전에 정리한다 (docs/specs/_archive/m6-2-share-ui.md §4.2).
    /// 제어 문자와 서식 문자(양방향 제어, 제로폭 등)를 지우고, 공백 계열은 한 칸으로 합치고, 길이를 자른다.
    /// </summary>
    public static class DisplayNames
    {
        /// <summary>[임시] 표시 최대 글자 수(생략 기호 제외).</summary>
        public const int MaxChars = 24;

        public const string Unnamed = "(unnamed)";
        private const string Ellipsis = "…";

        public static string Sanitize(string raw)
        {
            return Sanitize(raw, MaxChars);
        }

        /// <summary>같은 정리에 글자 수 한도를 직접 정한다(오류 문구처럼 이름보다 긴 줄용). 한도는 2 이상.</summary>
        public static string Sanitize(string raw, int maxChars)
        {
            if (maxChars < 2)
            {
                maxChars = 2;
            }

            if (raw == null)
            {
                return Unnamed;
            }

            var sb = new StringBuilder(raw.Length);
            bool pendingSpace = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                UnicodeCategory cat = char.GetUnicodeCategory(raw, i);
                if (cat == UnicodeCategory.Control || cat == UnicodeCategory.Format
                    || cat == UnicodeCategory.PrivateUse || cat == UnicodeCategory.OtherNotAssigned)
                {
                    // 탭/줄바꿈 같은 공백성 제어 문자는 공백으로, 나머지는 지운다.
                    if (c == '\t' || c == '\n' || c == '\r')
                    {
                        pendingSpace = sb.Length > 0;
                    }

                    continue;
                }

                if (cat == UnicodeCategory.SpaceSeparator || cat == UnicodeCategory.LineSeparator
                    || cat == UnicodeCategory.ParagraphSeparator)
                {
                    pendingSpace = sb.Length > 0;
                    continue;
                }

                if (pendingSpace)
                {
                    sb.Append(' ');
                    pendingSpace = false;
                }

                sb.Append(c);
            }

            string text = sb.ToString();
            if (text.Length == 0)
            {
                return Unnamed;
            }

            if (text.Length > maxChars)
            {
                int cut = maxChars;
                if (char.IsHighSurrogate(text[cut - 1]))
                {
                    cut--;
                }

                text = text.Substring(0, cut).TrimEnd() + Ellipsis;
            }

            return text;
        }
    }
}
