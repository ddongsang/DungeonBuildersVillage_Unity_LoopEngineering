using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// uGUI 화면이 같이 쓰는 색, 글자 크기, 버튼 크기 (docs/specs/_archive/m6-3-ui-art.md §4.3). 화면 파일에 색/크기 리터럴을 직접 쓰지 않고 여기 이름으로 부른다.
    /// 값은 모두 [임시]다(스킨 작업 때 바뀐다). 지도 전용 색(EditorMinimap)과 ArtManifest의 월드 색은 여기에 두지 않는다.
    /// </summary>
    public static class UiTheme
    {
        // ---- 색 ----
        public static readonly Color Button = new Color(0.25f, 0.3f, 0.42f, 1f);
        public static readonly Color ButtonActive = new Color(0.45f, 0.5f, 0.7f, 1f);
        public static readonly Color Row = new Color(0.22f, 0.25f, 0.34f, 1f);
        public static readonly Color Action = new Color(0.2f, 0.45f, 0.3f, 1f);
        public static readonly Color Success = new Color(0.25f, 0.42f, 0.3f, 1f);
        public static readonly Color Danger = new Color(0.65f, 0.2f, 0.2f, 1f);
        public static readonly Color DangerStrong = new Color(0.7f, 0.25f, 0.25f, 1f);
        public static readonly Color Cancel = new Color(0.3f, 0.34f, 0.45f, 1f);
        /// <summary>놓을 수 없는 칸의 미리보기에 곱하는 빨간 틴트(불투명 모델의 색만 바꾼다).</summary>
        public static readonly Color PreviewBlocked = new Color(1f, 0.3f, 0.3f, 1f);
        /// <summary>마을의 떠오르는 글자(docs/specs/_archive/village-feedback.md §4.4) [임시]. 얻은 것과 실패.</summary>
        public static readonly Color FloaterGain = new Color(1f, 0.95f, 0.55f, 1f);
        public static readonly Color FloaterWarn = new Color(1f, 0.45f, 0.4f, 1f);
        public static readonly Color Selected = new Color(0.8f, 0.65f, 0.2f, 1f);
        public static readonly Color PanelBackground = new Color(0.08f, 0.09f, 0.13f, 0.96f);
        public static readonly Color DialogBox = new Color(0.14f, 0.16f, 0.22f, 1f);
        /// <summary>적의 공격 예고 범위(바닥 원판에 곱하는 붉은 틴트, combat-and-look.md §4.5) [임시].</summary>
        public static readonly Color TelegraphTint = new Color(1f, 0.25f, 0.2f, 1f);

        /// <summary>화면을 어둡게 덮는 막과 도구 패널 바탕에 쓰는 반투명 검정.</summary>
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);

        /// <summary>카메라가 그릴 것이 없을 때의 바탕(에디터, 플레이, 마을).</summary>
        public static readonly Color CameraBackground = new Color(0.12f, 0.12f, 0.16f);

        /// <summary>마을 화면의 하늘색 바탕(docs/specs/_archive/village-terrain.md §4.4).</summary>
        public static readonly Color VillageSky = new Color(0.6f, 0.75f, 0.9f);

        // ---- 글자 크기 ----
        public const int FontSmall = 12;
        public const int FontStatus = 13;
        public const int FontBody = 14;
        public const int FontBanner = 32;
        public const int FontTitle = 36;

        // ---- 버튼 크기 ----
        public static readonly Vector2 ButtonMain = new Vector2(200f, 44f);
        public static readonly Vector2 ButtonTab = new Vector2(110f, 26f);
        public static readonly Vector2 ButtonSmall = new Vector2(64f, 22f);
        public static readonly Vector2 ButtonDialog = new Vector2(120f, 30f);
        public static readonly Vector2 ButtonToggle = new Vector2(90f, 28f);

        // ---- 마을 경제 HUD (docs/specs/_archive/village-economy.md §4.5) ----
        public static readonly Vector2 VillageResourceBar = new Vector2(520f, 34f);
        public static readonly Vector2 VillageCollectButton = new Vector2(96f, 30f);
        public static readonly Vector2 VillageBuildingRow = new Vector2(300f, 56f);
        public static readonly Vector2 VillageRowButton = new Vector2(96f, 30f);
        public const float VillagePanelTop = 60f;
        public const float VillageRowGap = 6f;
        public static readonly Vector2 VillageDebugButton = new Vector2(64f, 28f); // 개발용 시간 건너뛰기 버튼(Unity Editor에서만)
    }
}
