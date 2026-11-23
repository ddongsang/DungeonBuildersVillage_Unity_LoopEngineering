using System;
using UnityEngine;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 미니맵 uGUI (docs/specs/m5-1-editor-ux.md §4.5). 슬롯 격자에 방을 사각형으로, 링크를 방 중심끼리 잇는 선으로 그린다.
    /// 방을 누르면 선택, 방 추가 모드에서는 빈 슬롯이 + 칸으로 나타나 누르면 그 슬롯에 방이 생긴다. 규칙은 갖지 않고 EditorBootstrap의 공개 메서드만 부른다.
    /// 그릴 내용은 MinimapLayout이 계산한 MinimapModel이다. 라벨은 영문 [임시].
    /// </summary>
    public sealed class EditorMinimap
    {
        /// <summary>[임시] 미니맵 슬롯 한 칸의 픽셀 크기(캔버스 기준 해상도 단위).</summary>
        public const float CellPixels = 30f;

        private const float Pad = 6f;
        private const float RoomInset = 3f;

        private static readonly Color Background = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color RoomColor = new Color(0.45f, 0.5f, 0.62f, 1f);
        private static readonly Color ActiveColor = new Color(0.95f, 0.85f, 0.3f, 1f);
        private static readonly Color LinkColor = new Color(0.75f, 0.5f, 1f, 1f);
        private static readonly Color SlotColor = new Color(0.3f, 0.7f, 0.4f, 0.9f);
        private static readonly Color ArrowColor = new Color(1f, 0.55f, 0.1f, 1f);

        private readonly EditorBootstrap _host;
        private readonly Font _font;
        private readonly GameObject _root;
        private readonly RectTransform _rect;
        private readonly RectTransform _content;
        private readonly RectTransform _pan;
        private readonly System.Collections.Generic.Dictionary<string, Button> _roomButtons = new System.Collections.Generic.Dictionary<string, Button>();
        private readonly System.Collections.Generic.Dictionary<string, Button> _slotButtons = new System.Collections.Generic.Dictionary<string, Button>();

        public EditorMinimap(EditorBootstrap host, Transform canvas, Font font)
        {
            _host = host;
            _font = font;
            _root = new GameObject("Minimap");
            _root.transform.SetParent(canvas, false);
            _rect = _root.AddComponent<RectTransform>();
            _rect.anchorMin = new Vector2(1f, 0f);
            _rect.anchorMax = new Vector2(1f, 0f);
            _rect.pivot = new Vector2(1f, 0f);
            _rect.anchoredPosition = new Vector2(-8f, 8f);
            Image bg = _root.AddComponent<Image>();
            bg.color = Background;

            _content = NewRect("Content", _root.transform);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(0f, 1f);
            _content.pivot = new Vector2(0f, 1f);
            _content.anchoredPosition = new Vector2(Pad, -Pad);

            _pan = NewRect("PanButtons", _root.transform);
            _pan.anchorMin = Vector2.zero;
            _pan.anchorMax = Vector2.one;
            _pan.offsetMin = Vector2.zero;
            _pan.offsetMax = Vector2.zero;
        }

        /// <summary>마지막으로 그린 내용의 개수(테스트용).</summary>
        public int RoomButtonCount { get; private set; }

        public int SlotButtonCount { get; private set; }

        public int LinkLineCount { get; private set; }

        public int ArrowCount { get; private set; }

        public int PanButtonCount { get; private set; }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>방 사각형 버튼을 누른 것처럼 onClick을 부른다(테스트용). 그 방 버튼이 없으면 false.</summary>
        public bool InvokeRoomButton(string roomId)
        {
            Button b;
            if (roomId == null || !_roomButtons.TryGetValue(roomId, out b) || b == null)
            {
                return false;
            }

            b.onClick.Invoke();
            return true;
        }

        /// <summary>빈 슬롯(+) 버튼을 누른 것처럼 onClick을 부른다(테스트용). 그 슬롯 버튼이 없으면 false.</summary>
        public bool InvokeSlotButton(int slotX, int slotY)
        {
            Button b;
            if (!_slotButtons.TryGetValue(slotX + "," + slotY, out b) || b == null)
            {
                return false;
            }

            b.onClick.Invoke();
            return true;
        }

        /// <summary>모델대로 다시 그린다. 사용자 동작 뒤에만 부른다.</summary>
        public void Rebuild(MinimapModel model, bool addMode)
        {
            Clear(_content);
            Clear(_pan);
            _roomButtons.Clear();
            _slotButtons.Clear();
            RoomButtonCount = 0;
            SlotButtonCount = 0;
            LinkLineCount = 0;
            ArrowCount = 0;
            PanButtonCount = 0;

            float w = model.Cols * CellPixels;
            float h = model.Rows * CellPixels;
            _content.sizeDelta = new Vector2(w, h);
            _rect.sizeDelta = new Vector2(w + Pad * 2f, h + Pad * 2f);

            if (addMode)
            {
                foreach (MiniSlot s in model.EmptySlots)
                {
                    int sx = s.SlotX;
                    int sy = s.SlotY;
                    GameObject b = MakeButton("+", _content, SlotRect(s.Col, s.Row), SlotColor, () => _host.AddRoomAtSlot(sx, sy));
                    SetLabel(b, "+");
                    _slotButtons[sx + "," + sy] = b.GetComponent<Button>();
                    SlotButtonCount++;
                }
            }

            foreach (MiniLink l in model.Links)
            {
                Vector2 a = Center(model.Rooms[l.FromRoom]);
                Vector2 b = Center(model.Rooms[l.ToRoom]);
                MakeLine(a, b, l.OneWay);
                LinkLineCount++;
                if (l.OneWay)
                {
                    // 도착 쪽 가까이에 작은 표시를 둔다(편도 링크는 화살표 표시 [임시]).
                    Vector2 tip = Vector2.Lerp(a, b, 0.72f);
                    MakeArrow(tip);
                    ArrowCount++;
                }
            }

            foreach (MiniRoom r in model.Rooms)
            {
                string id = r.Id;
                GameObject b = MakeButton(id, _content, RoomRect(r.Col, r.Row), r.Active ? ActiveColor : RoomColor, () => _host.SelectRoom(id));
                SetLabel(b, id);
                _roomButtons[id] = b.GetComponent<Button>();
                RoomButtonCount++;
            }

            if (model.Clipped)
            {
                AddPanButton("<", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), -1, 0);
                AddPanButton(">", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), 1, 0);
                AddPanButton("^", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), 0, -1);
                AddPanButton("v", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), 0, 1);
            }
        }

        // ---- 내부 ----

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        private static void Clear(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                child.SetParent(null);
                ViewObjects.Dispose(child.gameObject);
            }
        }

        /// <summary>슬롯 칸의 사각형(왼쪽 위 기준 anchoredPosition과 크기).</summary>
        private static Rect SlotRect(int col, int row)
        {
            return new Rect(col * CellPixels + 1f, -row * CellPixels - 1f, CellPixels - 2f, CellPixels - 2f);
        }

        private static Rect RoomRect(int col, int row)
        {
            return new Rect(col * CellPixels + RoomInset, -row * CellPixels - RoomInset, CellPixels - RoomInset * 2f, CellPixels - RoomInset * 2f);
        }

        private static Vector2 Center(MiniRoom r)
        {
            return new Vector2((r.Col + 0.5f) * CellPixels, -(r.Row + 0.5f) * CellPixels);
        }

        private GameObject MakeButton(string name, Transform parent, Rect rect, Color color, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(rect.x, rect.y);
            rt.sizeDelta = new Vector2(rect.width, rect.height);
            Image img = go.AddComponent<Image>();
            img.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            return go;
        }

        private void SetLabel(GameObject button, string text)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(button.transform, false);
            Text t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = 11;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.black;
            t.raycastTarget = false;
            t.text = text;
            RectTransform rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void MakeLine(Vector2 a, Vector2 b, bool oneWay)
        {
            var go = new GameObject("Link");
            go.transform.SetParent(_content, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Vector2 d = b - a;
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude, oneWay ? 3f : 2f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Image img = go.AddComponent<Image>();
            img.color = LinkColor;
            img.raycastTarget = false;
        }

        private void MakeArrow(Vector2 at)
        {
            var go = new GameObject("Arrow");
            go.transform.SetParent(_content, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(7f, 7f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image img = go.AddComponent<Image>();
            img.color = ArrowColor;
            img.raycastTarget = false;
        }

        private void AddPanButton(string label, Vector2 anchorMin, Vector2 anchorMax, int dx, int dy)
        {
            var go = new GameObject("Pan " + label);
            go.transform.SetParent(_pan, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(16f, 16f);
            Image img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.55f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            int sx = dx;
            int sy = dy;
            button.onClick.AddListener(() => _host.PanMinimap(sx, sy));
            SetLabel(go, label);
            PanButtonCount++;
        }
    }
}
