using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>프리셋 UI가 같이 쓰는 uGUI 만들기 도우미(EditorUi의 것과 같은 모양, 규칙은 없다).</summary>
    internal static class UiKit
    {
        /// <summary>지연 파괴(Destroy)가 끝나기 전에도 보이지 않고 레이아웃에 남지 않도록 떼어낸 뒤 파괴한다.</summary>
        public static void Detach(GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.SetActive(false);
            go.transform.SetParent(null, false);
            ViewObjects.Dispose(go);
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rect = go.AddComponent<RectTransform>();
            // 새 RectTransform의 기본 크기는 (100,100)이라 늘이기 앵커와 함께 쓰면 부모보다 100 커진다. 0으로 시작한다.
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        public static Text Label(string name, Transform parent, Font font, int size, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        public static Button Button(string name, Transform parent, Font font, string label, Vector2 size, Color color, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            ((RectTransform)go.transform).sizeDelta = size;
            if (!string.IsNullOrEmpty(label))
            {
                Text text = Label("Label", go.transform, font, 12, TextAnchor.MiddleCenter);
                text.text = label;
                Stretch(text.rectTransform);
            }

            return button;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        public static RawImage Picture(string name, Transform parent, Texture2D texture, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RawImage raw = go.AddComponent<RawImage>();
            raw.texture = texture;
            raw.raycastTarget = false;
            if (texture != null)
            {
                raw.rectTransform.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
            }

            return raw;
        }
    }

    /// <summary>
    /// 확인 대화창 (docs/specs/_archive/m5-3-room-preset.md §4.7 6번). 화면 가운데에 뜨는 작은 모달: 설명, 썸네일, 취소 / 실행 버튼.
    /// 뒤쪽 입력은 화면 전체를 덮는 막(raycast)이 막는다. Esc 처리는 호스트가 Cancel을 부른다. 규칙은 갖지 않는다.
    /// </summary>
    public sealed class ConfirmDialog
    {
        public const float ThumbScale = 2f;

        private Font _font;
        private readonly GameObject _root;
        private readonly Text _message;
        private readonly Button _cancelButton;
        private readonly RectTransform _pictureSlot;
        private readonly Text _confirmLabel;
        private Action _onConfirm;
        private RawImage _picture;

        public ConfirmDialog(Transform canvas, Font font)
        {
            _font = font;
            _root = new GameObject("ConfirmDialog");
            _root.transform.SetParent(canvas, false);
            RectTransform rootRect = _root.AddComponent<RectTransform>();
            UiKit.Stretch(rootRect);
            Image blocker = _root.AddComponent<Image>();
            blocker.color = new Color(0f, 0f, 0f, 0.55f);

            RectTransform box = UiKit.Rect("Box", _root.transform);
            box.anchorMin = new Vector2(0.5f, 0.5f);
            box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(320f, 190f);
            Image boxBg = box.gameObject.AddComponent<Image>();
            boxBg.color = new Color(0.14f, 0.16f, 0.22f, 1f);

            _message = UiKit.Label("Message", box, font, 14, TextAnchor.UpperCenter);
            _message.rectTransform.anchorMin = new Vector2(0f, 1f);
            _message.rectTransform.anchorMax = new Vector2(1f, 1f);
            _message.rectTransform.pivot = new Vector2(0.5f, 1f);
            _message.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            _message.rectTransform.sizeDelta = new Vector2(-28f, 44f);

            _pictureSlot = UiKit.Rect("Picture", box);
            _pictureSlot.anchorMin = new Vector2(0.5f, 0.5f);
            _pictureSlot.anchorMax = new Vector2(0.5f, 0.5f);
            _pictureSlot.pivot = new Vector2(0.5f, 0.5f);
            _pictureSlot.anchoredPosition = new Vector2(0f, 4f);
            _pictureSlot.sizeDelta = new Vector2(96f, 72f);

            Button cancel = UiKit.Button("Cancel", box, font, UiText.Get("common.cancel"), new Vector2(120f, 30f), new Color(0.3f, 0.34f, 0.45f, 1f), () => Cancel());
            _cancelButton = cancel;
            Place(cancel, -66f);
            Button confirm = UiKit.Button("Confirm", box, font, string.Empty, new Vector2(120f, 30f), new Color(0.7f, 0.25f, 0.25f, 1f), () => Confirm());
            Place(confirm, 66f);
            _confirmLabel = UiKit.Label("Label", confirm.transform, font, 12, TextAnchor.MiddleCenter);
            UiKit.Stretch(_confirmLabel.rectTransform);

            _root.SetActive(false);
        }

        private static void Place(Button button, float x)
        {
            RectTransform r = (RectTransform)button.transform;
            r.anchorMin = new Vector2(0.5f, 0f);
            r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = new Vector2(0.5f, 0f);
            r.anchoredPosition = new Vector2(x, 14f);
        }

        public bool IsOpen
        {
            get { return _root.activeSelf; }
        }

        /// <summary>UI 언어가 바뀌면 취소 버튼 문구와 글꼴을 다시 적용한다(메시지와 실행 문구는 Show가 새로 정한다).</summary>
        public void ApplyLanguage(Font font)
        {
            _font = font;
            ShareUiHelpers.SetButtonText(_cancelButton, UiText.Get("common.cancel"));
            ShareUiHelpers.ApplyFont(_root.transform, font);
        }

        public string Message
        {
            get { return _message.text; }
        }

        public string ConfirmLabel
        {
            get { return _confirmLabel.text; }
        }

        /// <summary>대화창을 연다. 이미 열려 있으면 내용만 바꾼다(앞의 동작은 실행되지 않는다).</summary>
        public void Show(string message, Texture2D picture, string confirmLabel, Action onConfirm)
        {
            _message.text = message;
            _confirmLabel.text = confirmLabel;
            _onConfirm = onConfirm;
            if (_picture != null)
            {
                UiKit.Detach(_picture.gameObject);
                _picture = null;
            }

            if (picture != null)
            {
                _picture = UiKit.Picture("Thumb", _pictureSlot, picture, ThumbScale);
                RectTransform pr = _picture.rectTransform;
                pr.anchorMin = new Vector2(0.5f, 0.5f);
                pr.anchorMax = new Vector2(0.5f, 0.5f);
                pr.pivot = new Vector2(0.5f, 0.5f);
                pr.anchoredPosition = Vector2.zero;
            }

            _root.SetActive(true);
        }

        /// <summary>취소: 닫기만 한다.</summary>
        public void Cancel()
        {
            _onConfirm = null;
            _root.SetActive(false);
        }

        private void Confirm()
        {
            Action action = _onConfirm;
            _onConfirm = null;
            _root.SetActive(false);
            if (action != null)
            {
                action();
            }
        }

        /// <summary>실행 버튼을 누른 것처럼 동작한다(테스트용). 열려 있지 않으면 false.</summary>
        public bool InvokeConfirm()
        {
            if (!IsOpen)
            {
                return false;
            }

            Confirm();
            return true;
        }

        /// <summary>취소 버튼을 누른 것처럼 동작한다(테스트용). 열려 있지 않으면 false.</summary>
        public bool InvokeCancel()
        {
            if (!IsOpen)
            {
                return false;
            }

            Cancel();
            return true;
        }
    }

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

        private static readonly Color CellColor = new Color(0.22f, 0.25f, 0.34f, 1f);
        private static readonly Color SelectedColor = new Color(0.8f, 0.65f, 0.2f, 1f);
        private static readonly Color TabColor = new Color(0.25f, 0.3f, 0.42f, 1f);
        private static readonly Color TabActiveColor = new Color(0.45f, 0.5f, 0.7f, 1f);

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
            bg.color = new Color(0.08f, 0.09f, 0.13f, 0.96f);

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

            _empty = UiKit.Label("Empty", _root.transform, font, 12, TextAnchor.MiddleCenter);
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
                    Button del = UiKit.Button("Delete", cell.transform, _font, "x", new Vector2(18f, 18f), new Color(0.65f, 0.2f, 0.2f, 1f), () => _host.RequestDeletePreset(id));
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
                ShareUiHelpers.SetButtonText(_tabButtons[i], UiText.Get(TabKeys[i]));
            }

            _empty.text = UiText.Get("preset.empty");
            ShareUiHelpers.ApplyFont(_root.transform, font);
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
