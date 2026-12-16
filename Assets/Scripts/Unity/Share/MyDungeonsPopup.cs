using System.Collections.Generic;
using DBV.Core.Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 마을의 내 던전 팝업 (docs/specs/_archive/dungeon-operation.md §4.7). 우선순위 순서의 목록: 순서 버튼, 상태, 시간당 유지비/수입,
    /// 휴면이면 재개 버튼, 탐험 버튼. 규칙은 갖지 않고, 버튼은 VillageBootstrap의 공개 메서드만 부른다.
    /// </summary>
    public sealed class MyDungeonsPopup
    {
        private const float Width = 520f;
        private const float Height = 340f;
        private const float RowH = 46f;
        private const float Gap = 4f;
        private const int KeyChars = 24;
        private static readonly Vector2 ArrowSize = new Vector2(24f, 20f);

        private readonly VillageBootstrap _host;
        private Font _font;
        private readonly GameObject _root;
        private readonly Text _title;
        private readonly RectTransform _content;
        private readonly Text _empty;
        private readonly Dictionary<string, Button> _up = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _down = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _resume = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _explore = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> _labels = new Dictionary<string, Text>();
        private readonly List<string> _keys = new List<string>();
        private readonly List<GameObject> _spawned = new List<GameObject>();

        public MyDungeonsPopup(VillageBootstrap host, Transform canvas, Font font)
        {
            _host = host;
            _font = font;
            _root = new GameObject("MyDungeonsPopup");
            _root.transform.SetParent(canvas, false);
            RectTransform rect = _root.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(Width, Height);
            Image bg = _root.AddComponent<Image>();
            bg.color = UiTheme.PanelBackground;
            UiKit.SkinPanel(bg);

            _title = UiKit.Label("Title", _root.transform, font, UiTheme.FontBody, TextAnchor.MiddleLeft);
            _title.text = UiText.Get("mydungeons.title");
            _title.rectTransform.anchorMin = new Vector2(0f, 1f);
            _title.rectTransform.anchorMax = new Vector2(1f, 1f);
            _title.rectTransform.pivot = new Vector2(0f, 1f);
            _title.rectTransform.anchoredPosition = new Vector2(12f, -8f);
            _title.rectTransform.sizeDelta = new Vector2(-24f, 26f);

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

            _empty = UiKit.Label("Empty", _root.transform, font, UiTheme.FontSmall, TextAnchor.MiddleCenter);
            _empty.rectTransform.anchorMin = new Vector2(0f, 0f);
            _empty.rectTransform.anchorMax = new Vector2(1f, 1f);
            _empty.rectTransform.offsetMin = new Vector2(8f, 8f);
            _empty.rectTransform.offsetMax = new Vector2(-8f, -42f);
            _empty.gameObject.SetActive(false);

            _root.SetActive(false);
        }

        public bool IsVisible
        {
            get { return _root.activeSelf; }
        }

        /// <summary>목록의 키(위에서부터).</summary>
        public IReadOnlyList<string> RowKeys
        {
            get { return _keys; }
        }

        public bool EmptyNoticeVisible
        {
            get { return _empty.gameObject.activeSelf; }
        }

        /// <summary>줄의 문구. 없는 키면 null.</summary>
        public string RowText(string key)
        {
            Text label;
            return key != null && _labels.TryGetValue(key, out label) ? label.text : null;
        }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>UI 언어가 바뀌면 제목과 글꼴을 다시 적용한다. 줄은 다음 Rebuild에서 새 언어로 다시 만들어진다.</summary>
        public void ApplyLanguage(Font font)
        {
            _font = font;
            _title.text = UiText.Get("mydungeons.title");
            UiKit.ApplyFont(_root.transform, font);
        }

        public void Rebuild(IReadOnlyList<MyDungeon> dungeons)
        {
            foreach (GameObject go in _spawned)
            {
                UiKit.Detach(go);
            }

            _spawned.Clear();
            _keys.Clear();
            _labels.Clear();
            _up.Clear();
            _down.Clear();
            _resume.Clear();
            _explore.Clear();
            _empty.text = UiText.Get("mydungeons.empty");
            _empty.gameObject.SetActive(dungeons.Count == 0);
            for (int i = 0; i < dungeons.Count; i++)
            {
                AddRow(dungeons[i], i == 0, i == dungeons.Count - 1);
            }
        }

        private void AddRow(MyDungeon d, bool first, bool last)
        {
            string key = d.Key;
            _keys.Add(key);
            RectTransform row = UiKit.Rect("Mine_" + key, _content);
            row.sizeDelta = new Vector2(0f, RowH);
            _spawned.Add(row.gameObject);
            row.gameObject.AddComponent<Image>().color = UiTheme.Row;
            LayoutElement le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowH;
            le.preferredHeight = RowH;

            Button up = UiKit.Button("Up", row, _font, UiText.Get("mydungeons.up"), ArrowSize, UiTheme.Button,
                () => _host.MoveDungeon(key, true));
            LeftAnchor((RectTransform)up.transform, 4f, 11f);
            up.interactable = !first;
            _up[key] = up;
            Button down = UiKit.Button("Down", row, _font, UiText.Get("mydungeons.down"), ArrowSize, UiTheme.Button,
                () => _host.MoveDungeon(key, false));
            LeftAnchor((RectTransform)down.transform, 4f, -11f);
            down.interactable = !last;
            _down[key] = down;

            bool dormant = d.State == OperationState.Dormant;
            Text label = UiKit.Label("Info", row, _font, UiTheme.FontSmall, TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.offsetMin = new Vector2(34f, 0f);
            label.rectTransform.offsetMax = new Vector2(-140f, 0f);
            string state = dormant
                ? UiText.Format("mydungeons.dormant", (long)d.DormantDuration.TotalHours)
                : UiText.Get("mydungeons.active");
            string shortKey = key.Length > KeyChars ? key.Substring(0, KeyChars) : key;
            label.text = shortKey + "   " + state + "\n" + (d.Readable
                ? UiText.Format("mydungeons.rates", d.UpkeepPerHour.Wood, d.UpkeepPerHour.Stone, d.IncomePerHour.Gold)
                : UiText.Get("mydungeons.unreadable"));
            label.color = dormant ? UiTheme.FloaterWarn : Color.white;
            _labels[key] = label;

            Button explore = UiKit.Button("Explore", row, _font, UiText.Get("popup.explore"), UiTheme.ButtonSmall, UiTheme.Action,
                () => _host.ExploreMine(key));
            RightAnchor((RectTransform)explore.transform, -4f);
            explore.interactable = !dormant && d.Readable;
            _explore[key] = explore;

            if (dormant)
            {
                Button resume = UiKit.Button("Resume", row, _font, UiText.Get("mydungeons.resume"), UiTheme.ButtonSmall, UiTheme.Success,
                    () => _host.ResumeDungeon(key));
                RightAnchor((RectTransform)resume.transform, -72f);
                resume.interactable = d.Readable;
                _resume[key] = resume;
            }
        }

        private static void LeftAnchor(RectTransform r, float x, float y)
        {
            r.anchorMin = new Vector2(0f, 0.5f);
            r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(x, y);
        }

        private static void RightAnchor(RectTransform r, float x)
        {
            r.anchorMin = new Vector2(1f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.pivot = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(x, 0f);
        }

        // ---- 테스트 훅(버튼을 누른 것처럼 동작) ----

        public bool InvokeUp(string key)
        {
            return Invoke(_up, key);
        }

        public bool InvokeDown(string key)
        {
            return Invoke(_down, key);
        }

        public bool InvokeResume(string key)
        {
            return Invoke(_resume, key);
        }

        public bool InvokeExplore(string key)
        {
            return Invoke(_explore, key);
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
