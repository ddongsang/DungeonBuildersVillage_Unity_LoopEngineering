using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 마을의 가져온 던전 팝업 (docs/specs/_archive/m6-2-share-ui.md §4.6). 탭 Imported / Inbox, 오른쪽 위 Paste Code. 규칙은 갖지 않고,
    /// 버튼은 VillageBootstrap의 공개 메서드만 부른다. 이름은 신뢰하지 않는 문자열이라 항상 DisplayNames로 정리해서 보인다.
    /// </summary>
    public sealed class SharePopup
    {
        public const int TabImported = 0;
        public const int TabInbox = 1;
        public const int TabCount = 2;

        private const float Width = 460f;
        private const float Height = 340f;
        private const float RowH = 28f;
        private const float Gap = 4f;

        private static readonly Color TabColor = new Color(0.25f, 0.3f, 0.42f, 1f);
        private static readonly Color TabActiveColor = new Color(0.45f, 0.5f, 0.7f, 1f);
        private static readonly Color RowColor = new Color(0.22f, 0.25f, 0.34f, 1f);
        private static readonly Color ActionColor = new Color(0.2f, 0.45f, 0.3f, 1f);
        private static readonly Color DeleteColor = new Color(0.65f, 0.2f, 0.2f, 1f);

        private readonly VillageBootstrap _host;
        private static readonly string[] TabKeys = { "popup.tab.imported", "popup.tab.inbox" };

        private Font _font;
        private readonly GameObject _root;
        private readonly RectTransform _content;
        private readonly Text _empty;
        private readonly Image[] _tabImages = new Image[TabCount];
        private readonly Button[] _tabButtons = new Button[TabCount];
        private readonly Button _pasteButton;
        private readonly Dictionary<string, Button> _explore = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _delete = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _inbox = new Dictionary<string, Button>();
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _interactable = true;

        public SharePopup(VillageBootstrap host, Transform canvas, Font font)
        {
            _host = host;
            _font = font;
            _root = new GameObject("SharePopup");
            _root.transform.SetParent(canvas, false);
            RectTransform rect = _root.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(Width, Height);
            Image bg = _root.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.13f, 0.96f);

            string[] names = { "Imported", "Inbox" };
            for (int i = 0; i < TabCount; i++)
            {
                int tab = i;
                Button b = UiKit.Button("Tab" + names[i], _root.transform, font, UiText.Get(TabKeys[i]), new Vector2(110f, 26f), TabColor, () => _host.SetTab(tab));
                Anchor((RectTransform)b.transform, 8f + i * 114f, -8f);
                _tabButtons[i] = b;
                _tabImages[i] = b.GetComponent<Image>();
            }

            _pasteButton = UiKit.Button("Paste", _root.transform, font, UiText.Get("popup.paste"), new Vector2(110f, 26f), ActionColor, () => _host.PasteCode());
            RectTransform pr = (RectTransform)_pasteButton.transform;
            pr.anchorMin = new Vector2(1f, 1f);
            pr.anchorMax = new Vector2(1f, 1f);
            pr.pivot = new Vector2(1f, 1f);
            pr.anchoredPosition = new Vector2(-8f, -8f);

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
            VerticalLayoutGroup layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = Gap;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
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
            _empty.gameObject.SetActive(false);

            _root.SetActive(false);
        }

        private static void Anchor(RectTransform r, float x, float y)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
        }

        public bool IsVisible
        {
            get { return _root.activeSelf; }
        }

        public int ImportedRowCount
        {
            get { return _explore.Count; }
        }

        public int InboxRowCount
        {
            get { return _inbox.Count; }
        }

        public bool EmptyNoticeVisible
        {
            get { return _empty.gameObject.activeSelf; }
        }

        public string EmptyNoticeText
        {
            get { return _empty.text; }
        }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>UI 언어가 바뀌면 탭/붙여넣기 문구와 글꼴을 다시 적용한다. 줄은 다음 Rebuild에서 새 언어로 다시 만들어진다.</summary>
        public void ApplyLanguage(Font font)
        {
            _font = font;
            for (int i = 0; i < TabCount; i++)
            {
                ShareUiHelpers.SetButtonText(_tabButtons[i], UiText.Get(TabKeys[i]));
            }

            ShareUiHelpers.SetButtonText(_pasteButton, UiText.Get("popup.paste"));
            ShareUiHelpers.ApplyFont(_root.transform, font);
        }

        /// <summary>작업이 진행 중이면 가져오기/삭제/탐험 버튼을 끈다.</summary>
        public void SetInteractable(bool interactable)
        {
            _interactable = interactable;
            _pasteButton.interactable = interactable;
            foreach (Button b in _explore.Values)
            {
                b.interactable = interactable;
            }

            foreach (Button b in _delete.Values)
            {
                b.interactable = interactable;
            }

            foreach (Button b in _inbox.Values)
            {
                b.interactable = interactable;
            }
        }

        public bool PasteInteractable
        {
            get { return _pasteButton.interactable; }
        }

        public void Rebuild(int tab, IReadOnlyList<ImportedEntry> imported, IReadOnlyList<ShareFileInfo> inbox, string inboxFolder)
        {
            foreach (GameObject go in _spawned)
            {
                UiKit.Detach(go);
            }

            _spawned.Clear();
            _explore.Clear();
            _delete.Clear();
            _inbox.Clear();
            for (int i = 0; i < TabCount; i++)
            {
                _tabImages[i].color = i == tab ? TabActiveColor : TabColor;
            }

            if (tab == TabImported)
            {
                _empty.text = UiText.Get("popup.empty.imported");
                _empty.gameObject.SetActive(imported.Count == 0);
                foreach (ImportedEntry entry in imported)
                {
                    AddImportedRow(entry);
                }
            }
            else
            {
                _empty.text = UiText.Format("popup.empty.inbox", inboxFolder);
                _empty.gameObject.SetActive(inbox.Count == 0);
                foreach (ShareFileInfo file in inbox)
                {
                    AddInboxRow(file);
                }
            }

            SetInteractable(_interactable);
        }

        private RectTransform NewRow(string name)
        {
            RectTransform row = UiKit.Rect(name, _content);
            row.sizeDelta = new Vector2(0f, RowH);
            _spawned.Add(row.gameObject);
            Image bg = row.gameObject.AddComponent<Image>();
            bg.color = RowColor;
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowH;
            le.preferredHeight = RowH;
            return row;
        }

        private void AddImportedRow(ImportedEntry entry)
        {
            string key = entry.Key;
            RectTransform row = NewRow("Imported_" + key);
            Text label = UiKit.Label("Name", row, _font, 12, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-92f, 0f);
            label.text = entry.DisplayName + "  #" + entry.ShortHash + "  "
                + UiText.Format(entry.RoomCount == 1 ? "popup.room.one" : "popup.room.many", entry.RoomCount);

            Button explore = UiKit.Button("Explore", row, _font, UiText.Get("popup.explore"), new Vector2(64f, 22f), ActionColor, () => _host.Explore(key));
            RightAnchor((RectTransform)explore.transform, -28f);
            Button del = UiKit.Button("Delete", row, _font, "x", new Vector2(22f, 22f), DeleteColor, () => _host.RequestDelete(key));
            RightAnchor((RectTransform)del.transform, -2f);
            _explore[key] = explore;
            _delete[key] = del;
        }

        private void AddInboxRow(ShareFileInfo file)
        {
            string name = file.Name;
            RectTransform row = NewRow("Inbox_" + name);
            Text label = UiKit.Label("Name", row, _font, 12, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-72f, 0f);
            label.text = DisplayNames.Sanitize(file.Name) + "  " + SizeText(file.SizeBytes);

            Button import = UiKit.Button("Import", row, _font, UiText.Get("popup.import"), new Vector2(64f, 22f), ActionColor, () => _host.ImportInbox(name));
            RightAnchor((RectTransform)import.transform, -2f);
            _inbox[name] = import;
        }

        private static void RightAnchor(RectTransform r, float x)
        {
            r.anchorMin = new Vector2(1f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(x, 0f);
        }

        public static string SizeText(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes + " B";
            }

            return (bytes / 1024) + " KB";
        }

        // ---- 테스트 훅(버튼을 누른 것처럼 동작) ----

        public bool InvokeTab(int tab)
        {
            if (tab < 0 || tab >= TabCount)
            {
                return false;
            }

            _tabButtons[tab].onClick.Invoke();
            return true;
        }

        public bool InvokePaste()
        {
            if (!_pasteButton.interactable)
            {
                return false;
            }

            _pasteButton.onClick.Invoke();
            return true;
        }

        public bool InvokeExplore(string key)
        {
            return Invoke(_explore, key);
        }

        public bool InvokeDelete(string key)
        {
            return Invoke(_delete, key);
        }

        public bool InvokeInbox(string fileName)
        {
            return Invoke(_inbox, fileName);
        }

        private static bool Invoke(Dictionary<string, Button> map, string key)
        {
            Button b;
            if (key == null || !map.TryGetValue(key, out b) || b == null || !b.interactable)
            {
                return false;
            }

            b.onClick.Invoke();
            return true;
        }
    }
}
