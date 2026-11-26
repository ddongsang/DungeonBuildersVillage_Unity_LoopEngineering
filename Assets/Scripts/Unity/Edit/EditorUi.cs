using System;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 에디터의 최소 uGUI(docs/specs/_archive/m5-editor.md §4.5): 코드로 만든 캔버스, 왼쪽 도구/동작 버튼, 오른쪽 위 상태 문구.
    /// 버튼은 EditorBootstrap의 공개 메서드만 부른다(규칙은 갖지 않는다). 라벨은 영문 [임시]: 한글 폰트가 생기면 UI 정리 때 함께 정한다.
    /// </summary>
    public sealed class EditorUi
    {
        private const int Columns = 2;
        private const float CellW = 100f;
        private const float CellH = 26f;
        private const float Gap = 4f;

        private readonly EditorBootstrap _host;
        private readonly Font _font;
        private readonly GameObject _canvas;
        private readonly RectTransform _panel;
        private readonly GameObject _exitButton;
        private readonly Text _status;
        private readonly EditorMinimap _minimap;
        private PresetPopup _popup;
        private ConfirmDialog _dialog;
        private RawImage _presetThumb;
        private int _buttonCount;

        public EditorUi(EditorBootstrap host, Transform parent)
        {
            _host = host;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            EnsureEventSystem();

            _canvas = new GameObject("EditorCanvas");
            _canvas.transform.SetParent(parent, false);
            Canvas canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            _canvas.AddComponent<GraphicRaycaster>();

            var panelGo = new GameObject("ToolPanel");
            panelGo.transform.SetParent(_canvas.transform, false);
            _panel = panelGo.AddComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(8f, -8f);
            Image bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f);
            GridLayoutGroup grid = panelGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellW, CellH);
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            BuildButtons();

            int rows = (_buttonCount + Columns - 1) / Columns;
            _panel.sizeDelta = new Vector2(Columns * CellW + (Columns - 1) * Gap + 8f, rows * CellH + (rows - 1) * Gap + 8f);

            _status = MakeText("Status", _canvas.transform, 13, TextAnchor.UpperRight);
            RectTransform sr = _status.rectTransform;
            sr.anchorMin = new Vector2(1f, 1f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(1f, 1f);
            sr.anchoredPosition = new Vector2(-8f, -8f);
            sr.sizeDelta = new Vector2(720f, 120f);

            _exitButton = MakeButton("Exit Test Play", _canvas.transform, new Vector2(140f, 30f), host.EndTestPlay);
            RectTransform er = (RectTransform)_exitButton.transform;
            er.anchorMin = new Vector2(0f, 1f);
            er.anchorMax = new Vector2(0f, 1f);
            er.pivot = new Vector2(0f, 1f);
            er.anchoredPosition = new Vector2(8f, -40f);
            _exitButton.SetActive(false);

            _minimap = new EditorMinimap(host, _canvas.transform, _font);

            // 프리셋 팝업은 도구 패널 오른쪽에, 확인 대화창은 모든 것 위에(마지막 형제) 둔다.
            _popup = new PresetPopup(host, _canvas.transform, _font, new Vector2(_panel.sizeDelta.x + 16f, -8f));
            _dialog = new ConfirmDialog(_canvas.transform, _font);
        }

        public PresetPopup Presets
        {
            get { return _popup; }
        }

        public ConfirmDialog Dialog
        {
            get { return _dialog; }
        }

        /// <summary>프리셋 버튼에 보이는 현재 선택의 썸네일을 바꾼다(캐시가 소유한 텍스처, 여기서 파괴하지 않는다).</summary>
        public void SetPresetThumbnail(Texture2D texture)
        {
            if (_presetThumb == null)
            {
                return;
            }

            _presetThumb.texture = texture;
            _presetThumb.enabled = texture != null;
            if (texture != null)
            {
                float scale = 22f / Mathf.Max(texture.width, texture.height) * 1f;
                _presetThumb.rectTransform.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
            }
        }

        public int ButtonCount
        {
            get { return _buttonCount; }
        }

        public EditorMinimap Minimap
        {
            get { return _minimap; }
        }

        public void SetMinimap(MinimapModel model, bool addMode, bool moveMode = false)
        {
            _minimap.Rebuild(model, addMode, moveMode);
        }

        public void SetMinimapOffset(MinimapModel model)
        {
            _minimap.SetOffset(model);
        }

        public string StatusText
        {
            get { return _status.text; }
        }

        public void SetStatus(string text)
        {
            if (_status.text != text)
            {
                _status.text = text;
            }
        }

        /// <summary>테스트 플레이 중에는 도구 패널을 숨기고 나가기 버튼만 보인다.</summary>
        public void SetTestPlay(bool testPlay)
        {
            _panel.gameObject.SetActive(!testPlay);
            _exitButton.SetActive(testPlay);
            _minimap.SetVisible(!testPlay);
            if (testPlay)
            {
                _popup.SetVisible(false);
                _dialog.Cancel();
            }
        }

        private void BuildButtons()
        {
            AddAction("Pan", _host.SelectPanTool);
            AddTool("Floor", new ToolSelection(ToolKind.Floor));
            AddTool("Wall", new ToolSelection(ToolKind.Wall));
            AddTool("Pit", new ToolSelection(ToolKind.Pit));
            AddTool("Erase", new ToolSelection(ToolKind.Erase));
            AddTool("Start", new ToolSelection(ToolKind.Start));
            AddTool("Goal: Exit", new ToolSelection(ToolKind.GoalExit));
            AddTool("Goal: Boss", new ToolSelection(ToolKind.GoalBoss));
            AddTool("Link", new ToolSelection(ToolKind.Link));
            AddTool("Link 1-way", new ToolSelection(ToolKind.LinkOneWay));
            AddTool("Switch targets", new ToolSelection(ToolKind.SwitchTargets));
            foreach (EntityType type in EditorPalette.Allowed)
            {
                AddTool(EntityLabel(type), new ToolSelection(ToolKind.Entity, type));
            }

            AddAction("Room <", _host.PreviousRoom);
            AddAction("Room >", _host.NextRoom);
            AddAction("Add Room", _host.ToggleAddRoomMode);
            AddAction("Move Room", _host.ToggleMoveRoomMode);
            AddPresetButton();
            AddAction("Apply Preset", _host.RequestApplyPreset);
            AddAction("Save as Preset", _host.SaveRoomAsPreset);
            AddAction("Delete Room", _host.RemoveCurrentRoom);
            AddAction("Undo", _host.Undo);
            AddAction("Redo", _host.Redo);
            AddAction("Solve", () => _host.Solve());
            AddAction("Test Play", () => _host.BeginTestPlay());
            AddAction("Save", () => _host.Save());
            AddAction("Save Draft", () => _host.SaveDraft());
            AddAction("Load Draft", () => _host.LoadDraft());
            AddAction("Open Saved", () => _host.OpenSaved());
        }

        private static string EntityLabel(EntityType type)
        {
            switch (type)
            {
                case EntityType.KeySmall: return "Key";
                case EntityType.KeyBoss: return "Boss Key";
                case EntityType.DoorLocked: return "Locked Door";
                case EntityType.Switch: return "Switch";
                case EntityType.DoorSwitch: return "Switch Door";
                case EntityType.PushBlock: return "Push Block";
                case EntityType.BombWall: return "Bomb Wall";
                case EntityType.ItemBomb: return "Bomb";
                case EntityType.EnemyBasic: return "Enemy";
                case EntityType.Boss: return "Boss";
                case EntityType.BlockReset: return "Block Reset";
                default: return type.ToString();
            }
        }

        /// <summary>프리셋 선택 버튼: 라벨과 현재 선택한 프리셋의 썸네일. 누르면 팝업이 열린다.</summary>
        private void AddPresetButton()
        {
            GameObject go = MakeButton("Preset", _panel, new Vector2(CellW, CellH), _host.TogglePresetPopup);
            _buttonCount++;
            var thumb = new GameObject("Thumb");
            thumb.transform.SetParent(go.transform, false);
            _presetThumb = thumb.AddComponent<RawImage>();
            _presetThumb.raycastTarget = false;
            RectTransform tr = _presetThumb.rectTransform;
            tr.anchorMin = new Vector2(1f, 0.5f);
            tr.anchorMax = new Vector2(1f, 0.5f);
            tr.pivot = new Vector2(1f, 0.5f);
            tr.anchoredPosition = new Vector2(-4f, 0f);
            tr.sizeDelta = new Vector2(22f, 22f);
            _presetThumb.enabled = false;
        }

        private void AddTool(string label, ToolSelection selection)
        {
            AddAction(label, () => _host.SelectTool(selection));
        }

        private void AddAction(string label, Action onClick)
        {
            MakeButton(label, _panel, new Vector2(CellW, CellH), onClick);
            _buttonCount++;
        }

        private GameObject MakeButton(string label, Transform parent, Vector2 size, Action onClick)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.25f, 0.3f, 0.42f, 1f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => onClick());
            ((RectTransform)go.transform).sizeDelta = size;

            Text text = MakeText("Label", go.transform, 12, TextAnchor.MiddleCenter);
            text.text = label;
            RectTransform tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
            return go;
        }

        private Text MakeText(string name, Transform parent, int size, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            InputSystemUIInputModule module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }
    }
}
