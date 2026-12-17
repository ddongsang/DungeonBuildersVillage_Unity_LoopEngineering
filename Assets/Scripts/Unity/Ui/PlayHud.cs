using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 플레이 HUD (docs/specs/_archive/combat-and-look.md §4.6): 왼쪽 위 패널(체력 막대, 열쇠/폭탄/이동), 아래 조작 안내, 상호작용 안내,
    /// 가운데 클리어/사망 화면. OnGUI 대신 uGUI이고 스킨은 Kenney 스프라이트(ArtManifest ui.*)와 UiTheme 색이다. 규칙은 없다.
    /// PlayMode 시험은 UnityEngine.UI를 참조하지 않으므로 상태는 문자열/수 속성으로 읽는다.
    /// </summary>
    public sealed class PlayHud
    {
        private readonly GameObject _canvas;
        private readonly Text _hpText;
        private readonly RectTransform _hpFill;
        private readonly GameObject _hpRow;
        private readonly Text _status;
        private readonly Text _controls;
        private readonly Text _prompt;
        private readonly GameObject _promptBox;
        private readonly GameObject _overlay;
        private readonly Image _overlayBg;
        private readonly Text _overlayText;
        private Font _font;

        public PlayHud(Transform parent)
        {
            _font = UiFonts.Get();
            _canvas = UiKit.CreateCanvas("PlayHud", parent);
            Transform root = _canvas.transform;

            // 왼쪽 위 패널
            RectTransform panel = UiKit.Rect("Status", root);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(12f, -12f);
            panel.sizeDelta = UiTheme.PlayHudPanel;
            Image panelBg = panel.gameObject.AddComponent<Image>();
            panelBg.color = UiTheme.PanelBackground;
            panelBg.raycastTarget = false;
            UiKit.SkinPanel(panelBg);

            RectTransform hpRow = UiKit.Rect("Hp", panel);
            hpRow.anchorMin = hpRow.anchorMax = hpRow.pivot = new Vector2(0f, 1f);
            hpRow.anchoredPosition = new Vector2(14f, -14f);
            hpRow.sizeDelta = UiTheme.PlayHpBar;
            Image back = hpRow.gameObject.AddComponent<Image>();
            back.color = UiTheme.PlayHpBack;
            back.raycastTarget = false;
            UiKit.Skin(back, ArtManifest.UiBarBack, UiTheme.PanelSliceScale);
            _hpRow = hpRow.gameObject;

            _hpFill = UiKit.Rect("Fill", hpRow);
            _hpFill.anchorMin = new Vector2(0f, 0f);
            _hpFill.anchorMax = new Vector2(0f, 1f);
            _hpFill.pivot = new Vector2(0f, 0.5f);
            _hpFill.sizeDelta = new Vector2(UiTheme.PlayHpBar.x, 0f);
            Image fill = _hpFill.gameObject.AddComponent<Image>();
            fill.color = UiTheme.PlayHpFill;
            fill.raycastTarget = false;
            UiKit.Skin(fill, ArtManifest.UiBarFill, UiTheme.PanelSliceScale);

            _hpText = UiKit.Label("HpText", panel, _font, UiTheme.FontBody, TextAnchor.MiddleLeft);
            Place(_hpText.rectTransform, new Vector2(UiTheme.PlayHpBar.x + 24f, -12f), new Vector2(130f, 26f));

            _status = UiKit.Label("StatusText", panel, _font, UiTheme.FontBody, TextAnchor.UpperLeft);
            Place(_status.rectTransform, new Vector2(14f, -46f), new Vector2(UiTheme.PlayHudPanel.x - 28f, 44f));

            // 아래 조작 안내
            _controls = UiKit.Label("Controls", root, _font, UiTheme.FontBody, TextAnchor.MiddleCenter);
            RectTransform c = _controls.rectTransform;
            c.anchorMin = new Vector2(0f, 0f);
            c.anchorMax = new Vector2(1f, 0f);
            c.pivot = new Vector2(0.5f, 0f);
            c.anchoredPosition = new Vector2(0f, 10f);
            c.sizeDelta = new Vector2(-40f, 28f);

            // 상호작용 안내(조작 안내 위)
            RectTransform promptBox = UiKit.Rect("Prompt", root);
            promptBox.anchorMin = promptBox.anchorMax = promptBox.pivot = new Vector2(0.5f, 0f);
            promptBox.anchoredPosition = new Vector2(0f, 48f);
            promptBox.sizeDelta = new Vector2(260f, 40f);
            Image promptBg = promptBox.gameObject.AddComponent<Image>();
            promptBg.color = UiTheme.Button;
            promptBg.raycastTarget = false;
            UiKit.Skin(promptBg, ArtManifest.UiButton, UiTheme.ButtonSliceScale);
            _prompt = UiKit.Label("PromptText", promptBox, _font, UiTheme.FontBody, TextAnchor.MiddleCenter);
            UiKit.Stretch(_prompt.rectTransform);
            _promptBox = promptBox.gameObject;
            _promptBox.SetActive(false);

            // 가운데 클리어/사망 화면
            RectTransform overlay = UiKit.Rect("Overlay", root);
            overlay.anchorMin = overlay.anchorMax = overlay.pivot = new Vector2(0.5f, 0.5f);
            overlay.sizeDelta = UiTheme.PlayOverlay;
            _overlayBg = overlay.gameObject.AddComponent<Image>();
            _overlayBg.raycastTarget = false;
            UiKit.SkinPanel(_overlayBg);
            _overlayText = UiKit.Label("OverlayText", overlay, _font, UiTheme.FontOverlay, TextAnchor.MiddleCenter);
            UiKit.Stretch(_overlayText.rectTransform);
            _overlay = overlay.gameObject;
            _overlay.SetActive(false);
        }

        private static void Place(RectTransform r, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        /// <summary>체력 막대가 찬 비율(0~1, 시험용). 체력을 보이지 않으면 -1.</summary>
        public float HpFill { get; private set; }

        public string HpText { get { return _hpRow.activeSelf ? _hpText.text : string.Empty; } }

        public string StatusText { get { return _status.text; } }

        public string ControlsText { get { return _controls.text; } }

        public bool OverlayVisible { get { return _overlay.activeSelf; } }

        public string OverlayText { get { return _overlay.activeSelf ? _overlayText.text : string.Empty; } }

        public bool PromptVisible { get { return _promptBox.activeSelf; } }

        /// <summary>
        /// HUD 내용을 바꾼다(상태가 바뀔 때만 부른다). hp가 음수면 체력 막대를 숨긴다. overlay가 null이면 가운데 화면을 숨기고,
        /// danger면 사망(붉은 바탕), 아니면 클리어(초록 바탕)다.
        /// </summary>
        public void Set(int hp, int maxHp, string hpLabel, string status, string controls, string overlay, bool danger)
        {
            RefreshFont();
            bool showHp = hp >= 0 && maxHp > 0;
            _hpRow.SetActive(showHp);
            _hpText.gameObject.SetActive(showHp);
            if (showHp)
            {
                float ratio = Mathf.Clamp01((float)hp / maxHp);
                HpFill = ratio;
                _hpFill.sizeDelta = new Vector2(UiTheme.PlayHpBar.x * ratio, 0f);
                _hpText.text = hpLabel;
            }
            else
            {
                HpFill = -1f;
            }

            _status.text = status;
            _controls.text = controls;
            _overlay.SetActive(overlay != null);
            if (overlay != null)
            {
                _overlayText.text = overlay;
                _overlayBg.color = danger ? UiTheme.Danger : UiTheme.Success;
            }
        }

        /// <summary>상호작용 안내. null이면 숨긴다(매 프레임 불려도 바뀔 때만 만진다).</summary>
        public void SetPrompt(string text)
        {
            bool show = text != null;
            if (_promptBox.activeSelf != show)
            {
                _promptBox.SetActive(show);
            }

            if (show && _prompt.text != text)
            {
                _prompt.text = text;
            }
        }

        private void RefreshFont()
        {
            Font font = UiFonts.Get();
            if (font != _font)
            {
                _font = font;
                UiKit.ApplyFont(_canvas.transform, font);
            }
        }
    }
}
