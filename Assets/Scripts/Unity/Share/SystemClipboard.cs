using UnityEngine;

namespace DBV.Unity
{
    /// <summary>운영체제 클립보드. 메인 스레드에서만 부른다(워커로 가는 코드에서 쓰지 않는다).</summary>
    public sealed class SystemClipboard : IClipboard
    {
        public string GetText()
        {
            return GUIUtility.systemCopyBuffer ?? string.Empty;
        }

        public void SetText(string text)
        {
            GUIUtility.systemCopyBuffer = text ?? string.Empty;
        }
    }
}
