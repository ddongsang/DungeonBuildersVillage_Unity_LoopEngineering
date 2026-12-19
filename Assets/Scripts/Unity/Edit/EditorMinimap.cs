using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>미니맵 배경(과 그 위 방 버튼에서 시작한 드래그)을 받아 시점을 옮긴다. 방 버튼은 드래그 핸들러가 없어 이벤트가 이 배경까지 올라온다.</summary>
    internal sealed class MinimapDrag : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        private EditorMinimap _minimap;
        private Vector2 _last;
        private bool _hasLast;

        public void Init(EditorMinimap minimap)
        {
            _minimap = minimap;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _hasLast = Local(eventData, out _last);
        }

        /// <summary>
        /// 포인터 위치를 미니맵 박스의 로컬 좌표(캔버스 단위)로 바꿔 그 차이만큼 움직인다. eventData.delta를 배율로 나누는 것과 달리
        /// 화면 배율이나 Game 뷰 크기에 상관없이 포인터와 정확히 1:1이다.
        /// </summary>
        public void OnDrag(PointerEventData eventData)
        {
            Vector2 now;
            if (!Local(eventData, out now))
            {
                return;
            }

            if (_hasLast)
            {
                _minimap.DragBy(now - _last);
            }

            _last = now;
            _hasLast = true;
        }

        private bool Local(PointerEventData eventData, out Vector2 local)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, eventData.position, eventData.pressEventCamera, out local);
        }
    }

    /// <summary>
    /// 미니맵 uGUI (docs/specs/_archive/m5-1-editor-ux.md §4.5). 고정 크기 박스를 45도 돌려 눌러서(쿼터뷰) 그린다. 슬롯 격자에 방을 사각형으로, 링크를 방 중심끼리 잇는 선으로 그린다.
    /// 시점(초점)은 항상 박스 중심이고 드래그로 부드럽게 움직이며, 확대/축소는 칸 크기만 바꾼다. 박스 밖은 RectMask2D로 자른다.
    /// 방을 누르면 선택, 방 추가 모드에서는 빈 슬롯이 + 칸으로 나타나 누르면 그 슬롯에 방이 생긴다. 규칙은 갖지 않고 EditorBootstrap의 공개 메서드만 부른다.
    /// 그릴 내용은 MinimapLayout이 계산한 MinimapModel이다. 라벨은 영문 [임시].
    /// </summary>
    public sealed class EditorMinimap
    {
        /// <summary>[임시] 미니맵 박스의 고정 가로폭(캔버스 기준 해상도 단위). 세로는 Squash를 곱한 값이다. 칸 크기는 확대/축소로 바뀐다.</summary>
        public const float BoxWidth = 240f;

        /// <summary>[임시] 미니맵은 월드 뷰처럼 45도 돌린 뒤 세로로 눌러 그린다(북쪽 = 슬롯 y가 줄어드는 쪽 = 화면 왼쪽 위).</summary>
        public const float Squash = 0.6f;

        /// <summary>[임시] 드래그 감도: 포인터 이동량에 곱한다(1이면 내용이 커서에 정확히 붙고, 작을수록 느리게 따라온다).</summary>
        public const float DragSensitivity = 0.75f;

        /// <summary>[임시] 칸이 이보다 작으면 방 이름 글자는 그리지 않는다(색만 보인다).</summary>
        private const float MinNameCell = 16f;

        private const float RoomInset = 3f;

        // 지금 시점(ViewSetting)에서 따온 값: 격자를 돌리는 각도의 cos/sin과 세로 눌림(docs/specs/_archive/viewpoint.md §4.1, Q1).
        private float _cos = 0.70710678f;
        private float _sin = 0.70710678f;
        private float _squash = Squash;
        private readonly RectTransform _squashRect;
        private readonly RectTransform _northLabel;

        private static readonly Color Background = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color RoomColor = new Color(0.45f, 0.5f, 0.62f, 1f);
        private static readonly Color ActiveColor = new Color(0.95f, 0.85f, 0.3f, 1f);
        private static readonly Color LinkColor = new Color(0.75f, 0.5f, 1f, 1f);
        private static readonly Color SlotColor = new Color(0.3f, 0.7f, 0.4f, 0.9f);
        private static readonly Color ArrowColor = new Color(1f, 0.55f, 0.1f, 1f);

        private readonly EditorBootstrap _host;
        private Font _font;
        private readonly GameObject _root;
        private readonly RectTransform _rect;
        private readonly RectTransform _content;
        private readonly RectTransform _labels;
        private float _cell = MinimapLayout.DefaultCell;
        private bool _showNames = true;
        private readonly Dictionary<string, Button> _roomButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _slotButtons = new Dictionary<string, Button>();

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
            _root.AddComponent<RectMask2D>();
            _root.AddComponent<MinimapDrag>().Init(this);

            // 눌러 찌그러뜨리는 부모 아래에 45도 돌린 격자를 둔다(회전 뒤에 찌그러뜨려야 마름모가 된다).
            RectTransform squash = NewRect("Squash", _root.transform);
            Center(squash);
            _squashRect = squash;

            _content = NewRect("Content", squash);
            Center(_content);

            // 글자는 기울이면 읽기 어려워서 돌리지 않은 층에 따로 놓는다.
            _labels = NewRect("Labels", _root.transform);
            Center(_labels);

            // 확대/축소 버튼(박스 왼쪽 위). 다시 그릴 때 지워지지 않도록 따로 둔다.
            AddZoomButton("+", 0f, MinimapLayout.ZoomStep);
            AddZoomButton("-", 1f, 1f / MinimapLayout.ZoomStep);

            // 방위 표시(고정 위치): 북쪽 = 슬롯 y가 줄어드는 쪽. 쿼터뷰는 화면 왼쪽 위, 정면 시점은 위쪽 가운데다.
            _northLabel = AddText(_rect, Vector2.zero, "N", ArrowColor);
            ApplyView();
        }

        /// <summary>
        /// 시점(ViewSetting)에 맞춰 박스 높이, 격자 회전, 세로 눌림, 방위 표시를 바꾼다. 안의 내용은 따로 Rebuild해야 한다.
        /// 요가 같으면 쿼터뷰와 똑같다(회전 45도, 눌림 0.6).
        /// </summary>
        public void ApplyView()
        {
            ViewPreset view = ViewSetting.Current;
            _cos = Mathf.Cos(view.Yaw * Mathf.Deg2Rad);
            _sin = Mathf.Sin(view.Yaw * Mathf.Deg2Rad);
            _squash = view.MinimapSquash;
            _rect.sizeDelta = new Vector2(BoxWidth, BoxWidth * _squash);
            _squashRect.localScale = new Vector3(1f, _squash, 1f);
            _content.localRotation = Quaternion.Euler(0f, 0f, view.Yaw);
            float top = BoxWidth * _squash * 0.5f - 14f;
            _northLabel.anchoredPosition = view.Diagonal ? new Vector2(-BoxWidth * 0.5f + 56f, top) : new Vector2(0f, top);
        }

        /// <summary>마지막으로 그린 내용의 개수(테스트용).</summary>
        public int RoomButtonCount { get; private set; }

        public int SlotButtonCount { get; private set; }

        public int LinkLineCount { get; private set; }

        public int ArrowCount { get; private set; }

        /// <summary>UI 언어가 바뀌었을 때 이후에 만드는 글자의 글꼴을 바꾼다(이미 있는 글자는 EditorUi가 한꺼번에 바꾼다).</summary>
        public void SetFont(Font font)
        {
            _font = font;
        }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>미니맵을 드래그한 화면 이동량(캔버스 단위, 위쪽 +y)만큼 시점을 옮긴다. 내용이 손가락을 따라가도록 시점은 반대로 움직인다.</summary>
        public void DragBy(Vector2 delta)
        {
            delta *= DragSensitivity;
            // 화면 이동량(눌림을 푼 것)을 격자 회전의 역으로 돌려 격자 이동량으로 바꾼다.
            float dy = delta.y / _squash;
            float gx = delta.x * _cos + dy * _sin;
            float gyUp = dy * _cos - delta.x * _sin;
            _host.PanMinimapBy(-gx / _cell, gyUp / _cell);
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

        /// <summary>방 버튼 중심의 미니맵 박스 로컬 좌표(캔버스 단위)를 구한다(테스트용: 드래그가 포인터와 1:1인지 잰다).</summary>
        public bool TryGetRoomLocalPosition(string roomId, out Vector2 local)
        {
            local = Vector2.zero;
            Button b;
            if (roomId == null || !_roomButtons.TryGetValue(roomId, out b) || b == null)
            {
                return false;
            }

            Vector3 p = _rect.InverseTransformPoint(b.transform.position);
            local = new Vector2(p.x, p.y);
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

        /// <summary>소수 부분(초점이 정수 기준점에서 벗어난 만큼)만 반영한다. 드래그 중 슬롯 경계를 넘지 않은 프레임에 쓴다.</summary>
        public void SetOffset(MinimapModel model)
        {
            float gx = -model.FracX * _cell;
            float gyUp = model.FracY * _cell;
            _content.anchoredPosition = new Vector2(gx * _cos - gyUp * _sin, gx * _sin + gyUp * _cos);
            _labels.anchoredPosition = Project(gx, gyUp);
        }

        /// <summary>모델대로 다시 그린다. 슬롯 경계를 넘거나 편집으로 내용이 바뀔 때만 부른다.</summary>
        public void Rebuild(MinimapModel model, bool addMode, bool moveMode = false)
        {
            Clear(_content);
            Clear(_labels);
            _roomButtons.Clear();
            _slotButtons.Clear();
            RoomButtonCount = 0;
            SlotButtonCount = 0;
            LinkLineCount = 0;
            ArrowCount = 0;

            _cell = model.Cell > 0f ? model.Cell : MinimapLayout.DefaultCell;
            _showNames = _cell >= MinNameCell;
            SetOffset(model);

            if (addMode || moveMode)
            {
                foreach (MiniSlot s in model.EmptySlots)
                {
                    int sx = s.SlotX;
                    int sy = s.SlotY;
                    Vector2 at = GridPos(sx - model.BaseX, sy - model.BaseY);
                    GameObject b = MakeButton("+", _content, at, _cell - 2f, SlotColor, moveMode ? (Action)(() => _host.MoveRoomToSlot(sx, sy)) : () => _host.AddRoomAtSlot(sx, sy));
                    if (_showNames)
                    {
                        AddLabel(Project(at.x, at.y), "+");
                    }

                    _slotButtons[sx + "," + sy] = b.GetComponent<Button>();
                    SlotButtonCount++;
                }
            }

            foreach (MiniLink l in model.Links)
            {
                MiniRoom ra = model.Rooms[l.FromRoom];
                MiniRoom rb = model.Rooms[l.ToRoom];
                Vector2 a = GridPos(ra.SlotX - model.BaseX, ra.SlotY - model.BaseY);
                Vector2 b = GridPos(rb.SlotX - model.BaseX, rb.SlotY - model.BaseY);
                MakeLine(a, b, l.OneWay);
                LinkLineCount++;
                if (l.OneWay)
                {
                    // 도착 쪽 가까이에 작은 표시를 둔다(편도 링크는 화살표 표시 [임시]).
                    MakeArrow(Vector2.Lerp(a, b, 0.72f));
                    ArrowCount++;
                }
            }

            foreach (MiniRoom r in model.Rooms)
            {
                string id = r.Id;
                Vector2 at = GridPos(r.SlotX - model.BaseX, r.SlotY - model.BaseY);
                GameObject b = MakeButton(id, _content, at, _cell - RoomInset * 2f, r.Active ? ActiveColor : RoomColor, () => _host.OnMinimapRoomClicked(id));
                if (_showNames)
                {
                    AddLabel(Project(at.x, at.y), id);
                }

                _roomButtons[id] = b.GetComponent<Button>();
                RoomButtonCount++;
            }
        }

        // ---- 내부 ----

        private void AddZoomButton(string label, float index, float factor)
        {
            var go = new GameObject("Zoom " + label);
            go.transform.SetParent(_root.transform, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(4f + index * 20f, -4f);
            rt.sizeDelta = new Vector2(18f, 18f);
            Image img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.7f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => _host.ZoomMinimap(factor));
            AddText(rt, Vector2.zero, label, Color.black);
        }

        private static void Center(RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }

        /// <summary>격자 좌표(중심 기준, 오른쪽 +x 위쪽 +y)를 돌리고 누른 화면 좌표로 옮긴다.</summary>
        private Vector2 Project(float gx, float gy)
        {
            return new Vector2(gx * _cos - gy * _sin, (gx * _sin + gy * _cos) * _squash);
        }

        /// <summary>기준점에서 슬롯 오프셋만큼 떨어진 칸의 중심(격자 좌표: 오른쪽 +x, 위쪽 +y; 슬롯 y는 아래로 늘어난다).</summary>
        private Vector2 GridPos(int dx, int dy)
        {
            return new Vector2(dx * _cell, -dy * _cell);
        }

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

        private GameObject MakeButton(string name, Transform parent, Vector2 center, float size, Color color, Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Center(rt);
            rt.anchoredPosition = center;
            rt.sizeDelta = new Vector2(size, size);
            Image img = go.AddComponent<Image>();
            img.color = color;
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            return go;
        }

        private void AddLabel(Vector2 at, string text)
        {
            AddText(_labels, at, text, Color.black);
        }

        private RectTransform AddText(RectTransform parent, Vector2 at, string text, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = 11;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.raycastTarget = false;
            t.text = text;
            RectTransform rt = t.rectTransform;
            Center(rt);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(30f, 20f);
            return rt;
        }

        private void MakeLine(Vector2 a, Vector2 b, bool oneWay)
        {
            var go = new GameObject("Link");
            go.transform.SetParent(_content, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            Center(rt);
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
            Center(rt);
            rt.anchoredPosition = at;
            rt.sizeDelta = new Vector2(7f, 7f);
            // 격자가 돌아간 만큼 되돌려 화면에서는 늘 같은 모양(쿼터뷰에서는 45도)이 되게 한다.
            rt.localRotation = Quaternion.Euler(0f, 0f, 90f - ViewSetting.Current.Yaw);
            Image img = go.AddComponent<Image>();
            img.color = ArrowColor;
            img.raycastTarget = false;
        }
    }
}
