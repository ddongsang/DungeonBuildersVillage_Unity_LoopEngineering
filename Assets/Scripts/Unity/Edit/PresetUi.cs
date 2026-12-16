using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 프리셋 선택 팝업 (docs/specs/_archive/m5-3-room-preset.md §4.7 1번). 탭(Built-in / Custom) + 썸네일 스크롤 격자.
    /// 썸네일을 누르면 선택, Custom 탭의 작은 x는 삭제 요청이다. 규칙은 갖지 않고 EditorBootstrap의 공개 메서드만 부른다.
    /// </summary>
    public sealed class PresetPopup
    {
        public const int TabBuiltIn = 0;
        public const int TabCustom = 1;
        public const int TabCount = 2;

        private const float CellW = 100f;
        private const float CellH = 76f;
        private const float Gap = 6f;
        private const int Columns = 3;

        private static readonly Color CellColor = UiTheme.Row;
        private static readonly Color SelectedColor = UiTheme.Selected;
        private static readonly Color TabColor = UiTheme.Button;
        private static readonly Color TabActiveColor = UiTheme.ButtonActive;

        private static readonly string[] TabKeys = { "preset.tab.builtin", "preset.tab.custom" };

        private readonly EditorBootstrap _host;
        private Font _font;
        private readonly GameObject _root;
        private readonly RectTransform _content;
        private readonly Text _empty;
        private readonly Image[] _tabImages = new Image[TabCount];
        private readonly Dictionary<string, Button> _items = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _deletes = new Dictionary<string, Button>();
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private Button[] _tabButtons = new Button[TabCount];

        public PresetPopup(EditorBootstrap host, Transform canvas, Font font, Vector2 anchoredPosition)
        {
            _host = host;
            _font = font;
            _root = new GameObject("PresetPopup");
            _root.transform.SetParent(canvas, false);
            RectTransform rect = _root.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            float width = Columns * CellW + (Columns - 1) * Gap + 16f;
            rect.sizeDelta = new Vector2(width, 300f);
            Image bg = _root.AddComponent<Image>();
            bg.color = UiTheme.PanelBackground;
            UiKit.SkinPanel(bg);

            string[] names = { "Built-in", "Custom" };
            for (int i = 0; i < TabCount; i++)
            {
                int tab = i;
                Button b = UiKit.Button("Tab" + names[i], _root.transform, font, UiText.Get(TabKeys[i]), new Vector2(width * 0.5f - 12f, 26f), TabColor, () => _host.SetPresetTab(tab));
                RectTransform r = (RectTransform)b.transform;
                r.anchorMin = new Vector2(0f, 1f);
                r.anchorMax = new Vector2(0f, 1f);
                r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(8f + i * (width * 0.5f - 4f), -8f);
                _tabButtons[i] = b;
                _tabImages[i] = b.GetComponent<Image>();
            }

            RectTransform viewport = UiKit.Rect("Viewport", _root.transform);
            viewport.anchorMin = new Vector2(0f, 0f);
            viewport.anchorMax = new Vector2(1f, 1f);
            viewport.offsetMin = new Vector2(8f, 8f);
            viewport.offsetMax = new Vector2(-8f, -42f);
            viewport.gameObject.AddComponent<RectMask2D>();

            _content = UiKit.Rect("Content", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;
            GridLayoutGroup grid = _content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellW, CellH);
            grid.spacing = new Vector2(Gap, Gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;
            ContentSizeFitter fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;

            _empty = UiKit.Label("Empty", _root.transform, font, UiTheme.FontSmall, TextAnchor.MiddleCenter);
            _empty.rectTransform.anchorMin = new Vector2(0f, 0f);
            _empty.rectTransform.anchorMax = new Vector2(1f, 1f);
            _empty.rectTransform.offsetMin = new Vector2(8f, 8f);
            _empty.rectTransform.offsetMax = new Vector2(-8f, -42f);
            _empty.text = UiText.Get("preset.empty");
            _empty.gameObject.SetActive(false);

            _root.SetActive(false);
        }

        public bool IsVisible
        {
            get { return _root.activeSelf; }
        }

        public int ItemCount
        {
            get { return _items.Count; }
        }

        public int DeleteButtonCount
        {
            get { return _deletes.Count; }
        }

        public bool EmptyNoticeVisible
        {
            get { return _empty.gameObject.activeSelf; }
        }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>탭과 항목을 다시 만든다. 썸네일 텍스처는 캐시가 소유한다(여기서 파괴하지 않는다).</summary>
        public void Rebuild(int tab, IReadOnlyList<RoomPreset> items, string selectedId, PresetThumbnailCache cache)
        {
            foreach (GameObject go in _spawned)
            {
                UiKit.Detach(go);
            }

            _spawned.Clear();
            _items.Clear();
            _deletes.Clear();
            for (int i = 0; i < TabCount; i++)
            {
                _tabImages[i].color = i == tab ? TabActiveColor : TabColor;
            }

            _empty.gameObject.SetActive(items.Count == 0);
            foreach (RoomPreset preset in items)
            {
                string id = preset.Id;
                Button cell = UiKit.Button("Preset_" + id, _content, _font, string.Empty, new Vector2(CellW, CellH),
                    id == selectedId ? SelectedColor : CellColor, () => _host.PickPreset(id));
                _spawned.Add(cell.gameObject);
                _items[id] = cell;

                Texture2D tex = cache.Get(preset);
                if (tex != null)
                {
                    RawImage pic = UiKit.Picture("Thumb", cell.transform, tex, ConfirmDialog.ThumbScale);
                    RectTransform pr = pic.rectTransform;
                    pr.anchorMin = new Vector2(0.5f, 0.5f);
                    pr.anchorMax = new Vector2(0.5f, 0.5f);
                    pr.pivot = new Vector2(0.5f, 0.5f);
                    pr.anchoredPosition = Vector2.zero;
                }

                if (!preset.IsBuiltIn)
                {
                    Button del = UiKit.Button("Delete", cell.transform, _font, "x", new Vector2(18f, 18f), UiTheme.Danger, () => _host.RequestDeletePreset(id));
                    RectTransform dr = (RectTransform)del.transform;
                    dr.anchorMin = new Vector2(1f, 1f);
                    dr.anchorMax = new Vector2(1f, 1f);
                    dr.pivot = new Vector2(1f, 1f);
                    dr.anchoredPosition = new Vector2(-2f, -2f);
                    _deletes[id] = del;
                }
            }
        }

        /// <summary>UI 언어가 바뀌면 탭 문구, 빈 목록 문구, 글꼴을 다시 적용한다. 칸은 다음 Rebuild에서 다시 만들어진다.</summary>
        public void ApplyLanguage(Font font)
        {
            _font = font;
            for (int i = 0; i < TabCount; i++)
            {
                UiKit.SetButtonText(_tabButtons[i], UiText.Get(TabKeys[i]));
            }

            _empty.text = UiText.Get("preset.empty");
            UiKit.ApplyFont(_root.transform, font);
        }

        /// <summary>탭 버튼을 누른 것처럼 동작한다(테스트용).</summary>
        public bool InvokeTab(int tab)
        {
            if (tab < 0 || tab >= TabCount)
            {
                return false;
            }

            _tabButtons[tab].onClick.Invoke();
            return true;
        }

        /// <summary>썸네일 버튼을 누른 것처럼 동작한다(테스트용). 그 프리셋이 보이지 않으면 false.</summary>
        public bool InvokeItem(string id)
        {
            Button b;
            if (id == null || !_items.TryGetValue(id, out b) || b == null)
            {
                return false;
            }

            b.onClick.Invoke();
            return true;
        }

        /// <summary>삭제(x) 버튼을 누른 것처럼 동작한다(테스트용). 그 프리셋에 삭제 버튼이 없으면 false.</summary>
        public bool InvokeDelete(string id)
        {
            Button b;
            if (id == null || !_deletes.TryGetValue(id, out b) || b == null)
            {
                return false;
            }

            b.onClick.Invoke();
            return true;
        }
    }
}
