using System;
using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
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
        private Font _font;
        private readonly List<KeyValuePair<Text, string>> _labels = new List<KeyValuePair<Text, string>>();
        private readonly GameObject _canvas;
        private readonly RectTransform _panel;
        private readonly GameObject _exitButton;
        private readonly GameObject _languageButton;
        private readonly GameObject _rotateButton;
        private GameObject _repeatButton;
        private readonly Text _status;
        private readonly EditorMinimap _minimap;
        private PresetPopup _popup;
        private ConfirmDialog _dialog;
        private int _buttonCount;

        public EditorUi(EditorBootstrap host, Transform parent)
        {
            _host = host;
            _font = UiFonts.Get();

            UiKit.EnsureEventSystem();
            _canvas = UiKit.CreateCanvas("EditorCanvas", parent);

            var panelGo = new GameObject("ToolPanel");
            panelGo.transform.SetParent(_canvas.transform, false);
            _panel = panelGo.AddComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(8f, -8f);
            Image bg = panelGo.AddComponent<Image>();
            bg.color = UiTheme.Dim;
            UiKit.SkinPanel(bg);
            GridLayoutGroup grid = panelGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellW, CellH);
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            BuildButtons();

            int rows = (_buttonCount + Columns - 1) / Columns;
            _panel.sizeDelta = new Vector2(Columns * CellW + (Columns - 1) * Gap + 8f, rows * CellH + (rows - 1) * Gap + 8f);

            _status = MakeText("Status", _canvas.transform, UiTheme.FontStatus, TextAnchor.UpperRight);
            RectTransform sr = _status.rectTransform;
            sr.anchorMin = new Vector2(1f, 1f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.pivot = new Vector2(1f, 1f);
            sr.anchoredPosition = new Vector2(-8f, -8f);
            sr.sizeDelta = new Vector2(720f, 140f);

            _exitButton = MakeButton("editor.btn.exit_test", _canvas.transform, new Vector2(140f, 30f), host.EndTestPlay);
            RectTransform er = (RectTransform)_exitButton.transform;
            er.anchorMin = new Vector2(0f, 1f);
            er.anchorMax = new Vector2(0f, 1f);
            er.pivot = new Vector2(0f, 1f);
            er.anchoredPosition = new Vector2(8f, -40f);
            _exitButton.SetActive(false);

            // 언어 전환 버튼은 도구 패널 밖(왼쪽 아래)에 둔다. 테스트 플레이 중에는 패널과 함께 숨긴다.
            _languageButton = MakeButton("lang.switch", _canvas.transform, UiTheme.ButtonToggle, host.ToggleLanguage);
            RectTransform lr = (RectTransform)_languageButton.transform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(0f, 0f);
            lr.pivot = new Vector2(0f, 0f);
            lr.anchoredPosition = new Vector2(8f, 8f);

            // 회전 버튼도 패널 밖(언어 버튼 위)에 둔다. 회전할 수 있는 엔티티를 선택했을 때만 보인다(entity-facing §4.5).
            _rotateButton = MakeButton("editor.btn.rotate", _canvas.transform, UiTheme.ButtonToggle, () => host.Rotate());
            RectTransform rr = (RectTransform)_rotateButton.transform;
            rr.anchorMin = new Vector2(0f, 0f);
            rr.anchorMax = new Vector2(0f, 0f);
            rr.pivot = new Vector2(0f, 0f);
            rr.anchoredPosition = new Vector2(8f, 8f + UiTheme.ButtonToggle.y + Gap);
            _rotateButton.SetActive(false);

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

        /// <summary>회전 버튼이 보이는가(회전할 수 있는 엔티티가 선택돼 있을 때만).</summary>
        public bool RotateButtonVisible
        {
            get { return _rotateButton.activeSelf; }
        }

        /// <summary>연속 놓기 버튼이 눌린(켜진) 상태로 칠해져 있는가.</summary>
        public bool RepeatButtonActive { get; private set; }

        /// <summary>연속 놓기 버튼을 켜짐/꺼짐 색으로 칠한다(docs/specs/_archive/entity-placement.md §4.6).</summary>
        public void SetRepeatActive(bool active)
        {
            RepeatButtonActive = active;
            Image image = _repeatButton != null ? _repeatButton.GetComponent<Image>() : null;
            if (image != null)
            {
                image.color = active ? UiTheme.ButtonActive : UiTheme.Button;
            }
        }

        public void SetRotateVisible(bool visible)
        {
            if (_rotateButton.activeSelf != visible)
            {
                _rotateButton.SetActive(visible);
            }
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
            _languageButton.SetActive(!testPlay);
            _minimap.SetVisible(!testPlay);
            if (testPlay)
            {
                _rotateButton.SetActive(false);
                _popup.SetVisible(false);
                _dialog.Cancel();
            }
        }

        private void BuildButtons()
        {
            AddAction("editor.btn.pan", _host.SelectPanTool);
            AddTool("editor.btn.select", new ToolSelection(ToolKind.Select));
            _repeatButton = AddAction("editor.btn.repeat", _host.ToggleRepeatPlacement);
            AddTool("editor.btn.floor", new ToolSelection(ToolKind.Floor));
            AddTool("editor.btn.wall", new ToolSelection(ToolKind.Wall));
            AddTool("editor.btn.pit", new ToolSelection(ToolKind.Pit));
            AddTool("editor.btn.erase", new ToolSelection(ToolKind.Erase));
            AddTool("editor.btn.start", new ToolSelection(ToolKind.Start));
            AddTool("editor.btn.goal_exit", new ToolSelection(ToolKind.GoalExit));
            AddTool("editor.btn.goal_boss", new ToolSelection(ToolKind.GoalBoss));
            AddTool("editor.btn.link", new ToolSelection(ToolKind.Link));
            AddTool("editor.btn.link_oneway", new ToolSelection(ToolKind.LinkOneWay));
            AddTool("editor.btn.switch_targets", new ToolSelection(ToolKind.SwitchTargets));
            foreach (EntityType type in EditorPalette.Allowed)
            {
                AddTool(EntityLabelKey(type), new ToolSelection(ToolKind.Entity, type));
            }

            AddAction("editor.btn.room_prev", _host.PreviousRoom);
            AddAction("editor.btn.room_next", _host.NextRoom);
            AddAction("editor.btn.add_room", _host.ToggleAddRoomMode);
            AddAction("editor.btn.move_room", _host.ToggleMoveRoomMode);
            AddAction("editor.btn.load_preset", _host.TogglePresetPopup);
            AddAction("editor.btn.save_preset", _host.SaveRoomAsPreset);
            AddAction("editor.btn.theme", _host.CycleRoomTheme);
            AddAction("editor.btn.delete_room", _host.RemoveCurrentRoom);
            AddAction("editor.btn.undo", _host.Undo);
            AddAction("editor.btn.redo", _host.Redo);
            AddAction("editor.btn.solve", () => _host.Solve());
            AddAction("editor.btn.test_play", () => _host.BeginTestPlay());
            AddAction("editor.btn.save", () => _host.Save());
            AddAction("editor.btn.save_draft", () => _host.SaveDraft());
            AddAction("editor.btn.load_draft", () => _host.LoadDraft());
            AddAction("editor.btn.open_saved", () => _host.OpenSaved());
            AddAction("editor.btn.copy_code", () => _host.CopyCode());
            AddAction("editor.btn.export_file", () => _host.ExportFile());
            AddAction("editor.btn.back_village", _host.RequestBackToVillage);
        }

        /// <summary>상태 줄의 도구 이름 키. 도구 버튼과 같은 문구를 쓰고, 개체 도구만 따로 있다(개체 이름은 뒤에 붙는다).</summary>
        internal static string ToolLabelKey(ToolKind kind)
        {
            switch (kind)
            {
                case ToolKind.Floor: return "editor.btn.floor";
                case ToolKind.Wall: return "editor.btn.wall";
                case ToolKind.Pit: return "editor.btn.pit";
                case ToolKind.Entity: return "editor.status.tool_entity";
                case ToolKind.Erase: return "editor.btn.erase";
                case ToolKind.Start: return "editor.btn.start";
                case ToolKind.GoalExit: return "editor.btn.goal_exit";
                case ToolKind.GoalBoss: return "editor.btn.goal_boss";
                case ToolKind.Link: return "editor.btn.link";
                case ToolKind.LinkOneWay: return "editor.btn.link_oneway";
                case ToolKind.SwitchTargets: return "editor.btn.switch_targets";
                case ToolKind.Select: return "editor.btn.select";
                default: return kind.ToString();
            }
        }

        /// <summary>개체 도구 버튼의 문구 키. 목록에 없는 종류는 영어 이름 그대로 키 자리에 쓴다(UiText가 키를 그대로 돌려줌).</summary>
        internal static string EntityLabelKey(EntityType type)
        {
            switch (type)
            {
                case EntityType.KeySmall: return "editor.entity.key";
                case EntityType.KeyBoss: return "editor.entity.boss_key";
                case EntityType.DoorLocked: return "editor.entity.locked_door";
                case EntityType.Switch: return "editor.entity.switch";
                case EntityType.DoorSwitch: return "editor.entity.switch_door";
                case EntityType.PushBlock: return "editor.entity.push_block";
                case EntityType.BombWall: return "editor.entity.bomb_wall";
                case EntityType.ItemBomb: return "editor.entity.bomb";
                case EntityType.EnemyBasic: return "editor.entity.enemy";
                case EntityType.Boss: return "editor.entity.boss";
                case EntityType.BlockReset: return "editor.entity.block_reset";
                default: return type.ToString();
            }
        }

        /// <summary>UI 언어가 바뀌면 버튼 문구, 글꼴, 하위 팝업/대화창/미니맵을 다시 적용한다.</summary>
        public void ApplyLanguage()
        {
            _font = UiFonts.Get();
            foreach (KeyValuePair<Text, string> pair in _labels)
            {
                pair.Key.text = UiText.Get(pair.Value);
            }

            UiKit.ApplyFont(_canvas.transform, _font);
            _minimap.SetFont(_font);
            _popup.ApplyLanguage(_font);
            _dialog.ApplyLanguage(_font);
        }

        private void AddTool(string labelKey, ToolSelection selection)
        {
            AddAction(labelKey, () => _host.SelectTool(selection));
        }

        private GameObject AddAction(string labelKey, Action onClick)
        {
            GameObject go = MakeButton(labelKey, _panel, new Vector2(CellW, CellH), onClick);
            _buttonCount++;
            return go;
        }

        /// <summary>버튼을 만든다. 오브젝트 이름은 언어와 무관하게 영문이고, 글자는 현재 언어다(언어가 바뀌면 ApplyLanguage가 다시 쓴다).</summary>
        private GameObject MakeButton(string labelKey, Transform parent, Vector2 size, Action onClick)
        {
            Button button = UiKit.Button(UiText.English(labelKey), parent, _font, UiText.Get(labelKey), size, UiTheme.Button, onClick);
            _labels.Add(new KeyValuePair<Text, string>(button.GetComponentInChildren<Text>(true), labelKey));
            return button.gameObject;
        }

        private Text MakeText(string name, Transform parent, int size, TextAnchor anchor)
        {
            return UiKit.Label(name, parent, _font, size, anchor);
        }
    }
}
