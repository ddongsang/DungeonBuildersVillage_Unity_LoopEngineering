using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// UI 언어를 PlayerPrefs에 저장하고 읽는다. 실제 실행 경로(마을 씬)만 읽고, 테스트용 Initialize는 건드리지 않는다.
    /// </summary>
    public static class UiLanguageSetting
    {
        private const string Key = "dbv.ui.language";

        /// <summary>저장된 언어를 UiText.Current에 적용한다. 저장값이 없거나 잘못되면 영문.</summary>
        public static void LoadIntoUiText()
        {
            int stored = PlayerPrefs.GetInt(Key, (int)UiLanguage.En);
            UiText.Current = stored == (int)UiLanguage.Ko ? UiLanguage.Ko : UiLanguage.En;
        }

        public static void Save(UiLanguage language)
        {
            PlayerPrefs.SetInt(Key, (int)language);
            PlayerPrefs.Save();
        }

        public static UiLanguage Other(UiLanguage language)
        {
            return language == UiLanguage.Ko ? UiLanguage.En : UiLanguage.Ko;
        }
    }
}
