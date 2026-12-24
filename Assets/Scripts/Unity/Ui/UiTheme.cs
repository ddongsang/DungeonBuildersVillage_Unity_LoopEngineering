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
        /// <summary>적의 공격 예고(docs/specs/_archive/m6-7-combat-feel.md §4.1) [임시]: 테두리, 바탕, 차오르는 채움, 타격 순간.</summary>
        public static readonly Color TelegraphRim = new Color(1f, 0.2f, 0.15f, 1f);
        public static readonly Color TelegraphBase = new Color(0.35f, 0.12f, 0.12f, 1f);
        public static readonly Color TelegraphFill = new Color(0.85f, 0.18f, 0.12f, 1f);
        public static readonly Color TelegraphStrike = new Color(1f, 0.92f, 0.35f, 1f);
        /// <summary>공격 예고 동안 몸에 곱하는 붉은 색(맥동의 가장 진한 때) [임시].</summary>
        public static readonly Color TelegraphBody = new Color(1f, 0.4f, 0.35f, 1f);
        /// <summary>맞은 자리의 쇼크웨이브 고리 [임시].</summary>
        public static readonly Color Shockwave = new Color(1f, 0.95f, 0.8f, 1f);
        /// <summary>피해 숫자와 처치 조각 [임시].</summary>
        public static readonly Color DamageToEnemy = new Color(1f, 1f, 1f, 1f);
        public static readonly Color DamageToPlayer = new Color(1f, 0.35f, 0.3f, 1f);
        public static readonly Color Shard = new Color(0.85f, 0.85f, 0.8f, 1f);

        /// <summary>화면을 어둡게 덮는 막과 도구 패널 바탕에 쓰는 반투명 검정.</summary>
        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.55f);

        /// <summary>카메라가 그릴 것이 없을 때의 바탕(에디터, 플레이, 마을).</summary>
        public static readonly Color CameraBackground = new Color(0.12f, 0.12f, 0.16f);

        /// <summary>마을 화면의 하늘색 바탕(docs/specs/_archive/village-terrain.md §4.4).</summary>
        public static readonly Color VillageSky = new Color(0.6f, 0.75f, 0.9f);

        // ---- 글자 크기 ----
        // docs/specs/_archive/combat-and-look.md §4.6: 본문 글자는 16 이상. 버튼 글자(FontSmall)도 키웠다 [임시].
        public const int FontSmall = 14;
        public const int FontStatus = 16;
        public const int FontBody = 16;
        public const int FontBanner = 32;
        public const int FontTitle = 36;

        // ---- 버튼 크기 ----
        public static readonly Vector2 ButtonMain = new Vector2(200f, 44f);
        public static readonly Vector2 ButtonTab = new Vector2(110f, 30f);
        public static readonly Vector2 ButtonSmall = new Vector2(68f, 26f);
        public static readonly Vector2 ButtonDialog = new Vector2(130f, 36f);
        public static readonly Vector2 ButtonToggle = new Vector2(96f, 30f);

        // ---- UI 스킨 (docs/specs/_archive/combat-and-look.md §4.6, Kenney UI Pack Grey Double) ----
        /// <summary>버튼 9-slice 모서리를 줄이는 배율(Double 팩의 32px 모서리를 8px로).</summary>
        public const float ButtonSliceScale = 4f;

        /// <summary>패널 9-slice 모서리 배율.</summary>
        public const float PanelSliceScale = 3f;

        // ---- 플레이 HUD (docs/specs/_archive/combat-and-look.md §4.6) [임시] ----
        public static readonly Vector2 PlayHudPanel = new Vector2(360f, 96f);
        public static readonly Vector2 PlayHpBar = new Vector2(200f, 22f);
        public static readonly Color PlayHpFill = new Color(0.85f, 0.25f, 0.25f, 1f);
        public static readonly Color PlayHpBack = new Color(0.25f, 0.25f, 0.3f, 1f);
        public static readonly Vector2 PlayOverlay = new Vector2(560f, 140f);
        public const int FontOverlay = 32;

        // ---- 마을 HUD와 건물 메뉴 (docs/specs/m6-8-ui-skin.md §4.6) [임시] ----
        public static readonly Color TextDark = new Color(0.33f, 0.2f, 0.1f, 1f);
        public static readonly Color TextOutline = new Color(0.33f, 0.2f, 0.1f, 0.95f);
        public const int FontMenu = 20;
        public const int FontMenuSmall = 18;
        public const int FontMenuTitle = 24;
        public static readonly Vector2 VillagePill = new Vector2(160f, 40f);
        public static readonly Vector2 VillagePillIcon = new Vector2(48f, 48f);
        public const float VillagePillGap = 28f;
        public static readonly Vector2 VillageMenuIcon = new Vector2(76f, 76f);
        public static readonly Vector2 VillageBuildButton = new Vector2(240f, 72f);
        public static readonly Vector2 VillageBuildIcon = new Vector2(64f, 64f);
        public static readonly Vector2 VillageLanguageButton = new Vector2(96f, 36f);
        public static readonly Vector2 VillageMenuTag = new Vector2(300f, 76f);
        public static readonly Vector2 VillageMenuAction = new Vector2(160f, 52f);
        public static readonly Vector2 VillageMenuClose = new Vector2(40f, 40f);
        public static readonly Vector2 VillageDebugButton = new Vector2(64f, 28f); // 개발용 시간 건너뛰기 버튼(Unity Editor에서만)
    }
}
