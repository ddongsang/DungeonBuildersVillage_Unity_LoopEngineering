using System;
using System.Collections.Generic;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Economy;
using UnityEngine;

namespace DBV.Unity
{
    public enum EditorMode
    {
        Edit,
        TestPlay
    }

    /// <summary>
    /// 던전 에디터 진입점 (docs/specs/_archive/m5-editor.md §4.5). 편집 규칙, 비용, 저장 게이트는 전부 Core가 답하고,
    /// 이 클래스는 포인터 입력을 칸 클릭으로 바꾸고 결과를 화면과 상태 문구에 반영만 한다.
    /// 실행 경로는 마을 원장(VillageGame)을 쓰고, 시험은 샌드박스 잔액(EditorSandbox 등)으로 시작할 수 있다.
    /// </summary>
    public sealed class EditorBootstrap : MonoBehaviour
    {
        /// <summary>[임시] 방 추가 버튼이 만드는 방 크기.</summary>
        public const int DefaultRoomWidth = 9;

        public const int DefaultRoomHeight = 7;

        [SerializeField] private bool _autoStart;
        [SerializeField] private Camera _camera;

        /// <summary>끄면 Update가 포인터를 읽지 않는다(테스트가 UpdateEditor를 직접 부르거나 ClickCell을 쓴다).</summary>
        public bool AutoPointer = true;

        /// <summary>끄면 테스트 플레이가 실제 키보드 입력을 만들지 않는다(테스트가 Tick(held)를 직접 부른다).</summary>
        public bool TestPlayUsesRealInput = true;

        /// <summary>끄면 uGUI를 만들지 않는다.</summary>
        public bool BuildUi = true;

        private EditGridView _view;
        private EditorUi _ui;
        private PlayBootstrap _play;
        private int _roomW;
        private int _roomH;
        private DungeonData _baseline;
        private bool _statusDirty = true;

        // 포인터가 지금 가리키는 칸(미리보기용)과 마지막으로 가리킨 칸(R 키로 놓을 방향을 돌릴 때의 기준 칸)
        private bool _ctrlRepeatShown;
        private string _hoverRoom;
        private int _hoverX;
        private int _hoverY;
        private string _lastPickRoom;
        private int _lastPickX;
        private int _lastPickY;
        private IClipboard _clipboard;
        private IShareFiles _shareFiles;
        private IJobRunner _runner;
        private ThreadPoolJobRunner _pool;
        private ShareJobs _jobs;
        private SceneFlow _flow;
        private ShareExportActions _export;
        private readonly StringBuilder _status = new StringBuilder();

        private readonly EditorCameraRig _rig = new EditorCameraRig();
        private Func<RoomPlacement, bool> _isVisible;
        private int _lastRigVersion = -1;
        private DungeonEditor _snapEditor;
        private int _snapRevision = -1;
        private DungeonData _snap;
        private List<RoomPlacement> _placements = new List<RoomPlacement>();
        private ConnectionLabelSet _labels = new ConnectionLabelSet();
        private int _editorSerial;
        private string _miniKey;
        private float _miniPanX;
        private float _miniPanY;
        private bool _miniEase;

        /// <summary>Pan 도구가 선택돼 있는가(편집 도구와 배타). 그러면 한 포인터 드래그가 카메라 이동이다.</summary>
        public bool PanTool { get; private set; }

        /// <summary>방 추가 모드: 미니맵의 빈 슬롯(+)을 눌러 방을 만든다.</summary>
        public bool AddRoomMode { get; private set; }

        /// <summary>방 이동 모드(M5.2): 미니맵의 빈 슬롯(+)이면 활성 방이 이동하고, 다른 방이면 두 방이 자리를 바꾼다.</summary>
        public bool MoveRoomMode { get; private set; }

        /// <summary>사용자 프리셋 모음(저장소 위). 내장 프리셋은 RoomPresets.</summary>
        public PresetLibrary Presets { get; private set; }

        private string _pickedPresetId;

        /// <summary>
        /// 프리셋 모드에서 고른 프리셋 id. 프리셋 모드가 아니면 null이다(고른 프리셋은 그 모드 안에서만 존재하고, 모드가 끝나면 사라진다).
        /// 던전 파일에는 저장하지 않는다.
        /// </summary>
        public string SelectedPresetId
        {
            get { return OverwritePresetMode ? _pickedPresetId : null; }
        }

        /// <summary>프리셋 팝업 탭(PresetPopup.TabBuiltIn / TabCustom).</summary>
        public int PresetTab { get; private set; }

        public bool PresetPopupOpen { get; private set; }

        private bool _presetMode;

        /// <summary>프리셋 모드: 팝업에서 프리셋을 골라 켜진 방 추가 모드. 미니맵의 기존 방을 누르면 선택한 프리셋으로 덮어쓸지 묻는다.</summary>
        public bool OverwritePresetMode
        {
            get { return AddRoomMode && _presetMode; }
        }

        private readonly PresetThumbnailCache _thumbs = new PresetThumbnailCache();
        private List<RoomPreset> _userPresets = new List<RoomPreset>();

        public MinimapModel Minimap { get; private set; }

        public EditorCameraRig CameraRig { get { return _rig; } }

        public ConnectionLabelSet Labels { get { return _labels; } }

        public IReadOnlyList<RoomPlacement> Placements { get { return _placements; } }

        public DungeonEditor Editor { get; private set; }

        public EditorToolController Tools { get; private set; }

        public ILedger Ledger { get; private set; }

        public IDungeonStorage Storage { get; private set; }

        public IEditorPointer Pointer { get; private set; }

        public IClock Clock { get; private set; }

        public EditorMode Mode { get; private set; }

        public string CurrentRoomId { get; private set; }

        /// <summary>테스트 플레이로 얻은(또는 저장본에서 연) 클리어 증명. 저장 때 현재 던전에 재생해 판정한다.</summary>
        public ClearProof Proof { get; private set; }

        public SaveResult LastSave { get; private set; }

        public string Message { get; private set; }

        public string StatusText { get; private set; }

        public BudgetQuote Quote { get; private set; }

        public int ValidationErrorCount { get; private set; }

        public bool ProofIsValid { get; private set; }

        public EditGridView View { get { return _view; } }

        public EditorUi Ui { get { return _ui; } }

        public PlayBootstrap Play { get { return _play; } }

        public Camera ViewCamera { get { return _camera; } }

        private void Awake()
        {
            if (_autoStart)
            {
                var rng = new SplitMixRandom((ulong)DateTime.UtcNow.Ticks);
                // 실행 경로는 마을 원장을 쓴다(docs/specs/_archive/village-economy.md §4.6). 씬마다 파일에서 새로 읽는다.
                FileDungeonStorage storage = FileDungeonStorage.CreateDefault();
                VillageGame village = VillageGame.Load(FileVillageStore.CreateDefault(), DebugClock.Create(), storage);
                Initialize(DungeonEditor.NewDungeon(rng, "local", "Player"), storage,
                    new InputSystemEditorPointer(), village, FilePresetStorage.CreateDefault());
            }
        }

        private void OnDestroy()
        {
            _thumbs.Clear();
        }

        private void Update()
        {
            if (Editor == null)
            {
                return;
            }

            if (AutoPointer)
            {
                UpdateEditor();
            }

            // 시점 비교용 순환 키(docs/specs/_archive/viewpoint.md §4.1): 에디터와 개발 빌드에서만 [임시].
            if (ViewSetting.CycleAllowed && UnityEngine.InputSystem.Keyboard.current != null
                && UnityEngine.InputSystem.Keyboard.current.f3Key.wasPressedThisFrame)
            {
                ViewSetting.Cycle();
            }

            TickCamera(Time.deltaTime);
            TickMinimap(Time.deltaTime);
            PollTestPlay();
            if (_pool != null)
            {
                _pool.Pump();
            }
        }

        /// <summary>부드러운 카메라 이동을 진행하고, 바뀌었으면 카메라와 방 뷰(보이는 방)를 맞춘다.</summary>
        public void TickCamera(float dt)
        {
            if (Mode != EditorMode.Edit || Editor == null)
            {
                return;
            }

            _rig.Tick(dt);
            if (_viewVersion != ViewSetting.Version)
            {
                // 시점이 바뀌었다: 카메라, 방 뷰(벽 높이와 라벨), 미니맵을 새 시점에 맞춘다.
                _viewVersion = ViewSetting.Version;
                _lastRigVersion = -1;
                if (_ui != null)
                {
                    _ui.Minimap.ApplyView();
                }

                _miniKey = null;
                RefreshMinimap();
            }

            if (_rig.Version != _lastRigVersion)
            {
                ApplyCameraAndSync();
            }
        }

        private int _viewVersion = ViewSetting.Version;

        /// <summary>편집기, 저장소, 포인터, 샌드박스 잔액으로 시작한다(시험용: 마을 자원과 상관없다). 다시 부르면 처음 상태로 돌아간다.</summary>
        public void Initialize(DungeonEditor editor, IDungeonStorage storage, IEditorPointer pointer, DBV.Core.Economy.Resources startingBalance,
            IPresetStorage presetStorage = null)
        {
            var clock = new UnityClock();
            Begin(editor, storage, pointer, clock, new Ledger(clock, startingBalance), null, presetStorage);
        }

        /// <summary>
        /// 마을 원장으로 시작한다(docs/specs/_archive/village-economy.md §4.6). 던전 저장 비용이 마을 자원에서 나가고,
        /// 저장에 성공하면 마을 파일도 바로 저장한다. 다시 부르면 처음 상태로 돌아간다.
        /// </summary>
        public void Initialize(DungeonEditor editor, IDungeonStorage storage, IEditorPointer pointer, VillageGame village,
            IPresetStorage presetStorage = null)
        {
            if (village == null)
            {
                throw new ArgumentNullException("village");
            }

            Begin(editor, storage, pointer, village.Clock, village.Ledger, village, presetStorage);
            if (village.Outcome == VillageLoadOutcome.SaveDisabled)
            {
                Message = UiText.Get("village.save.disabled");
            }
            else if (village.Outcome == VillageLoadOutcome.Recovered)
            {
                Message = UiText.Format("village.save.recovered", village.AsideName);
            }

            _statusDirty = true;
            Refresh();
        }

        /// <summary>마을과 연결된 경우의 마을(시험용 샌드박스로 시작했으면 null).</summary>
        public VillageGame Village { get; private set; }

        private void Begin(DungeonEditor editor, IDungeonStorage storage, IEditorPointer pointer, IClock clock, ILedger ledger,
            VillageGame village, IPresetStorage presetStorage)
        {
            if (editor == null)
            {
                throw new ArgumentNullException("editor");
            }

            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            if (Mode == EditorMode.TestPlay)
            {
                EndTestPlay();
            }

            Clock = clock;
            Ledger = ledger;
            Village = village;
            Storage = storage;
            Pointer = pointer;
            EnsureShare();
            // 프리셋 저장소를 주지 않으면(테스트) 메모리 저장소라 디스크에 쓰지 않는다.
            if (Presets == null || presetStorage != null)
            {
                Presets = new PresetLibrary(presetStorage ?? new MemoryPresetStorage());
            }

            _userPresets = Presets.Load();
            EnsureCameraAndLight();
            if (_view == null)
            {
                _view = new EditGridView(transform);
            }

            if (BuildUi && _ui == null)
            {
                _ui = new EditorUi(this, transform);
            }

            LastSave = null;
            Message = string.Empty;
            ReplaceEditor(editor, null);
        }

        // ---- 편집 ----

        /// <summary>현재 방의 칸을 도구로 클릭한다(포인터와 테스트가 같이 쓴다).</summary>
        public EditResult ClickCell(int x, int y)
        {
            if (Mode != EditorMode.Edit || Editor == null)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            // Ctrl을 누른 채 놓으면 이번 한 번은 엔티티를 놓은 뒤에도 도구가 유지된다(docs/specs/_archive/entity-placement.md §4.1, §4.6).
            EditResult r = Tools.Click(CurrentRoomId, x, y, Pointer != null && Pointer.RepeatHeld);
            Message = r.Ok ? string.Empty : UiText.Format("editor.msg.edit_failed", r.Error);
            if (r.Ok && r.AutoLinkedId != null)
            {
                Message = ConnectionLabels.LinkedMessage(ConnectionLabels.Compute(Editor.Snapshot()), r.NewId, r.AutoLinkedId) ?? string.Empty;
            }

            Refresh();
            return r;
        }

        /// <summary>지정한 방의 칸을 클릭한다. 그 방이 활성 방이 된다(카메라는 움직이지 않는다).</summary>
        public EditResult ClickCell(string roomId, int x, int y)
        {
            if (Mode != EditorMode.Edit || Editor == null)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            ActivateRoom(roomId);
            return ClickCell(x, y);
        }

        /// <summary>활성 방에서 선택된 엔티티 id(없으면 null). 선택은 엔티티가 지워지거나 다른 방으로 가면 저절로 풀린다.</summary>
        public string SelectedEntityId
        {
            get { return Tools != null && Editor != null ? Tools.SelectedEntityIn(CurrentRoomId) : null; }
        }

        /// <summary>선택된 판 모양 엔티티를 90도 돌린다(R 키와 회전 버튼이 같이 쓴다). 선택이 없으면 아무 일도 하지 않고 UnknownEntity.</summary>
        public EditResult RotateSelected()
        {
            if (Mode != EditorMode.Edit || Editor == null)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            string id = SelectedEntityId;
            if (id == null)
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            EditResult r = Editor.RotateEntity(id);
            Report(r, "editor.act.rotate");
            return r;
        }

        /// <summary>
        /// 회전 키(R)와 회전 버튼이 부른다(docs/specs/_archive/entity-placement.md §4.5). 엔티티 놓기 도구가 방향을 가질 수 있는 종류면
        /// 놓을 방향을 돌리고, 아니면 선택된 엔티티를 돌린다.
        /// </summary>
        public EditResult Rotate()
        {
            if (Mode != EditorMode.Edit || Editor == null)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            if (Tools.Selection.Kind == ToolKind.Entity && EntityFacing.IsAllowed(Tools.Selection.Entity))
            {
                // 기준 칸: 마지막으로 가리킨 칸, 없으면 활성 방의 (0,0)의 자동 규칙 [임시]
                string room = _lastPickRoom != null && ContainsId(Editor.RoomIds(), _lastPickRoom) ? _lastPickRoom : CurrentRoomId;
                bool known = room == _lastPickRoom;
                EditResult r = Tools.RotatePlacement(room, known ? _lastPickX : 0, known ? _lastPickY : 0);
                Refresh();
                return r;
            }

            return RotateSelected();
        }

        /// <summary>연속 놓기 모드를 켜고 끈다(버튼). 도구를 바꿔도 유지된다.</summary>
        public void ToggleRepeatPlacement()
        {
            Tools.RepeatPlacement = !Tools.RepeatPlacement;
            if (_ui != null)
            {
                _ui.SetRepeatActive(Tools.RepeatPlacement);
            }

            Refresh();
        }

        public void SelectTool(ToolSelection selection)
        {
            PanTool = false;
            Tools.Select(selection);
            Refresh();
        }

        /// <summary>Pan 도구를 고른다: 한 포인터 드래그가 카메라 이동이고 칸 클릭은 편집하지 않는다.</summary>
        public void SelectPanTool()
        {
            PanTool = true;
            Tools.Cancel();
            Refresh();
        }

        /// <summary>
        /// 포인터가 가리키는 칸을 커서로 보이고, 눌렀으면 클릭한다. 카메라 제스처(Pan 도구/가운데 버튼 드래그, 휠, 핀치, 두 손가락)는
        /// 칸 클릭으로 치지 않는다. 취소 입력은 방 추가 모드, 아니면 대기 중인 2단계 도구를 푼다.
        /// </summary>
        public void UpdateEditor()
        {
            if (Mode != EditorMode.Edit || Editor == null || Pointer == null || _camera == null)
            {
                return;
            }

            if (Pointer.CancelPressedThisFrame)
            {
                if (DialogOpen)
                {
                    _ui.Dialog.Cancel();
                }
                else if (PresetPopupOpen)
                {
                    ClosePresetPopup();
                }
                else if (AddRoomMode)
                {
                    CancelAddRoomMode();
                }
                else if (MoveRoomMode)
                {
                    CancelMoveRoomMode();
                }
                else
                {
                    // 한 번에 한 단계: 대기 중 취소 → 놓기 도구에서 선택 도구로 → 선택 해제(entity-placement §4.2)
                    Tools.CancelOrDeselect();
                    Refresh();
                }
            }

            // Ctrl을 누를 때마다 연속 모드가 토글된다(연속 버튼과 같다). 누르고 있는 동안의 클릭도 도구를 유지한다(ClickCell).
            bool ctrlHeld = Pointer.RepeatHeld;
            if (ctrlHeld && !_ctrlRepeatShown && !DialogOpen)
            {
                ToggleRepeatPlacement();
            }

            _ctrlRepeatShown = ctrlHeld;

            if (DialogOpen)
            {
                // 확인 대화창이 떠 있는 동안 뒤쪽 편집과 카메라 입력은 막는다.
                _view.SetCursor(false, null, -1, -1);
                _hoverRoom = null;
                RefreshPreview();
                return;
            }

            if (Pointer.RotatePressedThisFrame && !PresetPopupOpen && !AddRoomMode && !MoveRoomMode)
            {
                Rotate();
            }

            bool gesture = _rig.HandleInput(Pointer, PanTool, _camera.pixelWidth, _camera.pixelHeight);
            if (_rig.Version != _lastRigVersion)
            {
                ApplyCameraAndSync();
            }

            string roomId = null;
            int x = -1;
            int y = -1;
            bool hit = !gesture && !PanTool && !Pointer.IsOverUi && TryPick(Pointer.Position, out roomId, out x, out y);
            _view.SetCursor(hit, roomId, x, y);
            if (hit)
            {
                _hoverRoom = roomId;
                _hoverX = x;
                _hoverY = y;
                _lastPickRoom = roomId;
                _lastPickX = x;
                _lastPickY = y;
            }
            else
            {
                _hoverRoom = null;
            }

            RefreshPreview();
            if (!PanTool && _rig.ClickConfirmed)
            {
                // 클릭은 누른 자리에서 움직이지 않고 뗄 때 확정된다(움직이면 카메라 이동 드래그).
                string clickRoom;
                int cx;
                int cy;
                if (TryPick(_rig.ClickPosition, out clickRoom, out cx, out cy))
                {
                    ClickCell(clickRoom, cx, cy);
                }
            }
        }

        /// <summary>화면 점이 가리키는 방과 칸(모든 방이 배치 좌표대로 그려져 있다).</summary>
        public bool TryPick(Vector2 screenPoint, out string roomId, out int x, out int y)
        {
            roomId = null;
            x = -1;
            y = -1;
            if (_camera == null)
            {
                return false;
            }

            float w = _camera.pixelWidth;
            float h = _camera.pixelHeight;
            CameraFrame frame = _rig.Frame();
            Ray ray;
            if (_view != null && EditPointer.TryScreenToRay(frame, screenPoint, w, h, out ray)
                && _view.TryPickModel(ray, out roomId, out x, out y))
            {
                return true;
            }

            Vector3 ground;
            if (!EditPointer.TryScreenToGround(frame, screenPoint, w, h, out ground))
            {
                return false;
            }

            int index;
            if (!EditWorld.TryPick(_placements, ground, out index, out x, out y))
            {
                return false;
            }

            roomId = _placements[index].Id;
            return true;
        }

        /// <summary>UI 언어를 바꾸고 저장한다. 버튼, 팝업, 상태 줄을 바로 새 언어로 다시 그린다(이미 떠 있는 메시지는 그대로 둔다).</summary>
        public void ToggleLanguage()
        {
            UiLanguage next = UiLanguageSetting.Other(UiText.Current);
            UiText.Current = next;
            UiLanguageSetting.Save(next);
            if (_ui != null)
            {
                _ui.ApplyLanguage();
            }

            _statusDirty = true;
            Refresh();
        }

        public void Undo()
        {
            Report(Editor.Undo(), "editor.act.undo");
        }

        public void Redo()
        {
            Report(Editor.Redo(), "editor.act.redo");
        }

        /// <summary>방을 활성화하고 카메라가 그 방 중앙으로 부드럽게 이동한다(미니맵 클릭, 방 이전/다음 버튼).</summary>
        public void SelectRoom(string roomId)
        {
            if (ActivateRoom(roomId))
            {
                FocusRoom(roomId, false);
                Refresh();
            }
        }

        /// <summary>
        /// 활성 방만 바꾼다(카메라는 그대로). 대기 중인 링크/스위치 대상 지정은 유지한다: 방 사이 링크는 첫 클릭 뒤 방을 바꿔 둘째 클릭을 해야 만들어진다.
        /// </summary>
        private bool ActivateRoom(string roomId)
        {
            foreach (string id in Editor.RoomIds())
            {
                if (id == roomId)
                {
                    string previous = CurrentRoomId;
                    CurrentRoomId = id;
                    if (previous != id)
                    {
                        EaseMinimapToActiveRoom(previous, id);
                    }

                    Refresh();
                    return true;
                }
            }

            return false;
        }

        /// <summary>카메라를 방 중앙으로, 방 전체가 보이는 크기로 옮긴다. snap이면 즉시, 아니면 부드럽게.</summary>
        private void FocusRoom(string roomId, bool snap)
        {
            CurrentData();
            RoomPlacement p;
            if (!EditWorld.TryFind(_placements, roomId, out p))
            {
                return;
            }

            float aspect = Aspect();
            Vector3 center = EditWorld.SlotCenter(p.SlotX, p.SlotY);
            float ortho = QuarterViewCamera.Frame(p.W, p.H, aspect).OrthoSize;
            if (snap)
            {
                _rig.Snap(center, ortho);
            }
            else
            {
                _rig.FlyTo(center, ortho);
            }
        }

        private float Aspect()
        {
            if (_camera == null || _camera.pixelHeight <= 0)
            {
                return 16f / 9f;
            }

            return (float)_camera.pixelWidth / _camera.pixelHeight;
        }

        public void NextRoom()
        {
            StepRoom(1);
        }

        public void PreviousRoom()
        {
            StepRoom(-1);
        }

        /// <summary>기본 슬롯(마지막 방 오른쪽, 막히면 가장 가까운 빈 슬롯)에 빈 방을 바로 추가한다(프리셋과 무관).</summary>
        public void AddRoom()
        {
            EditResult r = Editor.AddRoom(DefaultRoomWidth, DefaultRoomHeight);
            if (r.Ok)
            {
                CurrentRoomId = r.NewId;
                FocusRoom(r.NewId, false);
            }

            Report(r, "editor.act.add_room");
        }

        /// <summary>방 추가 모드를 켜고 끈다. 켜면 미니맵에 빈 슬롯(+)이 나타난다.</summary>
        public void ToggleAddRoomMode()
        {
            AddRoomMode = !AddRoomMode;
            _presetMode = false;
            MoveRoomMode = false;
            Message = AddRoomMode ? UiText.Get("editor.msg.add_room_pick") : string.Empty;
            _statusDirty = true;
            Refresh();
        }

        public void CancelAddRoomMode()
        {
            if (!AddRoomMode)
            {
                return;
            }

            AddRoomMode = false;
            Message = string.Empty;
            _statusDirty = true;
            Refresh();
        }

        /// <summary>방 이동 모드를 켜고 끈다. 옮길 빈 슬롯도 맞바꿀 다른 방도 없으면 켜지 않고 알린다.</summary>
        public void ToggleMoveRoomMode()
        {
            if (MoveRoomMode)
            {
                CancelMoveRoomMode();
                return;
            }

            MinimapModel probe = MinimapLayout.Build(CurrentData(), CurrentRoomId, _miniPanX, _miniPanY, true, EditorMinimap.BoxWidth, MinimapCell);
            if (probe.EmptySlots.Count == 0 && Editor.RoomIds().Count < 2)
            {
                Message = UiText.Get("editor.msg.no_slot");
                _statusDirty = true;
                Refresh();
                return;
            }

            MoveRoomMode = true;
            AddRoomMode = false;
            Message = UiText.Get("editor.msg.move_pick");
            _statusDirty = true;
            Refresh();
        }

        public void CancelMoveRoomMode()
        {
            if (!MoveRoomMode)
            {
                return;
            }

            MoveRoomMode = false;
            Message = string.Empty;
            _statusDirty = true;
            Refresh();
        }

        /// <summary>이동 모드에서 미니맵에서 고른 빈 슬롯으로 활성 방을 옮긴다. 성공하면 이동 모드가 끝난다.</summary>
        public EditResult MoveRoomToSlot(int slotX, int slotY)
        {
            EditResult r = Editor.SetRoomLayout(CurrentRoomId, slotX, slotY);
            if (r.Ok)
            {
                MoveRoomMode = false;
                FocusRoom(CurrentRoomId, false);
            }

            Report(r, "editor.act.move_room");
            return r;
        }

        /// <summary>이동 모드에서 활성 방과 다른 방의 슬롯을 맞바꾼다. 성공하면 이동 모드가 끝난다. 활성 방 자신이면 아무것도 안 한다.</summary>
        public EditResult SwapWithRoom(string roomId)
        {
            if (roomId == CurrentRoomId)
            {
                return EditResult.Success();
            }

            EditResult r = Editor.SwapRoomLayouts(CurrentRoomId, roomId);
            if (r.Ok)
            {
                MoveRoomMode = false;
                FocusRoom(CurrentRoomId, false);
            }

            Report(r, "editor.act.swap_rooms");
            return r;
        }

        /// <summary>미니맵 방 사각형 클릭: 이동 모드면 교환, 아니면 그 방을 활성화한다.</summary>
        public void OnMinimapRoomClicked(string roomId)
        {
            if (MoveRoomMode)
            {
                SwapWithRoom(roomId);
                return;
            }

            if (OverwritePresetMode)
            {
                RequestApplyPreset(roomId);
                return;
            }

            SelectRoom(roomId);
        }

        /// <summary>미니맵에서 고른 빈 슬롯에 방을 만든다(프리셋 모드면 고른 프리셋, 아니면 빈 방). 성공하면 방 추가 모드가 끝나고 새 방이 활성 방이 된다.</summary>
        public EditResult AddRoomAtSlot(int slotX, int slotY)
        {
            RoomPreset picked = SelectedPreset;
            EditResult r = picked != null
                ? Editor.AddRoomFromPreset(picked, slotX, slotY)
                : Editor.AddRoom(DefaultRoomWidth, DefaultRoomHeight, slotX, slotY);
            if (r.Ok)
            {
                AddRoomMode = false;
                string previous = CurrentRoomId;
                CurrentRoomId = r.NewId;
                EaseMinimapToActiveRoom(previous, r.NewId);
                FocusRoom(r.NewId, false);
            }

            Report(r, "editor.act.add_room");
            return r;
        }

        /// <summary>미니맵 확대/축소: 칸 크기에 factor를 곱한다(범위로 제한). 박스는 고정이라 보이는 슬롯 수가 바뀐다.</summary>
        public void ZoomMinimap(float factor)
        {
            float cell = Mathf.Clamp(MinimapCell * factor, MinimapLayout.MinCell, MinimapLayout.MaxCell);
            if (Mathf.Approximately(cell, MinimapCell))
            {
                return;
            }

            MinimapCell = cell;
            Refresh();
        }

        /// <summary>미니맵 칸 크기(픽셀). 확대/축소 상태.</summary>
        public float MinimapCell { get; private set; } = MinimapLayout.DefaultCell;

        /// <summary>미니맵 시점을 슬롯 단위(소수 가능)로 옮긴다(드래그). 방들의 경계 밖으로는 못 나간다.</summary>
        public void PanMinimapBy(float dx, float dy)
        {
            if (dx == 0f && dy == 0f)
            {
                return;
            }

            _miniEase = false;
            _miniPanX += dx;
            _miniPanY += dy;
            RefreshMinimap();
        }

        /// <summary>
        /// 활성 방이 바뀌어도 미니맵 초점은 그 자리에 두고(이동량을 새 방 기준으로 다시 잡고), TickMinimap이 새 방 쪽으로 부드럽게 옮긴다.
        /// 두 방의 위치를 모르면 즉시 새 방 중심으로 둔다.
        /// </summary>
        private void EaseMinimapToActiveRoom(string oldId, string newId)
        {
            RoomPlacement from;
            RoomPlacement to;
            List<RoomPlacement> placements = EditWorld.Placements(CurrentData());
            if (EditWorld.TryFind(placements, oldId, out from) && EditWorld.TryFind(placements, newId, out to))
            {
                _miniPanX += from.SlotX - to.SlotX;
                _miniPanY += from.SlotY - to.SlotY;
                _miniEase = _miniPanX != 0f || _miniPanY != 0f;
                return;
            }

            _miniPanX = 0f;
            _miniPanY = 0f;
            _miniEase = false;
        }

        /// <summary>미니맵 초점을 활성 방 쪽으로 부드럽게 옮긴다(카메라와 같은 수렴 속도). 사용자가 끌기 시작하면 멈춘다.</summary>
        public void TickMinimap(float dt)
        {
            if (!_miniEase || Mode != EditorMode.Edit || Editor == null)
            {
                return;
            }

            float k = 1f - Mathf.Exp(-EditorCameraRig.SmoothRate * Mathf.Max(0f, dt));
            _miniPanX -= _miniPanX * k;
            _miniPanY -= _miniPanY * k;
            if (Mathf.Abs(_miniPanX) < 0.01f && Mathf.Abs(_miniPanY) < 0.01f)
            {
                _miniPanX = 0f;
                _miniPanY = 0f;
                _miniEase = false;
            }

            RefreshMinimap();
        }
        /// <summary>현재 방의 컨셉을 석조 → 숲 → 수중 순으로 바꾼다(docs/specs/_archive/combat-and-look.md §4.4, 실행 취소 대상).</summary>
        public void CycleRoomTheme()
        {
            if (Mode != EditorMode.Edit || Editor == null || DialogOpen)
            {
                return;
            }

            string next = RoomTheme.Next(Editor.RoomThemeOf(CurrentRoomId));
            EditResult r = Editor.SetRoomTheme(CurrentRoomId, next);
            Report(r, "editor.act.theme");
            if (r.Ok)
            {
                Message = UiText.Format("editor.msg.theme", UiText.Get("editor.theme." + next));
                _statusDirty = true;
            }
        }

        public void RemoveCurrentRoom()
        {
            EditResult r = Editor.RemoveRoom(CurrentRoomId);
            Tools.Cancel();
            Report(r, "editor.act.remove_room");
        }

        // ---- 분석, 저장 ----

        public SolveResult Solve()
        {
            SolveResult s = Editor.Solve(new SolverOptions(), Clock);
            switch (s.Status)
            {
                case SolveStatus.Solvable:
                    Message = UiText.Format("editor.msg.solvable", s.Path.Count);
                    break;
                case SolveStatus.Unsolvable:
                    Message = UiText.Format("editor.msg.unsolvable", s.UnsolvableReason);
                    break;
                default:
                    Message = UiText.Format("editor.msg.unknown", s.UnknownReason);
                    break;
            }

            _statusDirty = true;
            Refresh();
            return s;
        }

        public DraftError SaveDraft()
        {
            DraftError e = DungeonDrafts.Save(Editor.Snapshot(), Storage);
            Message = e == DraftError.None ? UiText.Get("editor.msg.draft_saved") : UiText.Format("editor.msg.draft_save_failed", e);
            _statusDirty = true;
            Refresh();
            return e;
        }

        /// <summary>현재 던전 id의 초안을, 없으면 마지막 초안을 연다.</summary>
        public DraftError LoadDraft()
        {
            string key = PickKey(StorageKind.Draft);
            if (key == null)
            {
                Message = UiText.Get("editor.msg.no_draft");
                _statusDirty = true;
                Refresh();
                return DraftError.NotFound;
            }

            DraftLoadResult r = DungeonDrafts.Load(Storage, key);
            if (r.Error == DraftError.None)
            {
                ReplaceEditor(r.Editor, null);
                Message = UiText.Format("editor.msg.draft_loaded", key);
                _statusDirty = true;
                Refresh();
            }
            else
            {
                Message = UiText.Format("editor.msg.draft_load_failed", r.Error);
                _statusDirty = true;
                Refresh();
            }

            return r.Error;
        }

        /// <summary>저장본(현재 던전 id, 없으면 마지막 것)을 연다. 저장된 증명은 현재 던전에 재생해 판정한다.</summary>
        public DraftError OpenSaved()
        {
            string key = PickKey(StorageKind.Saved);
            if (key == null)
            {
                Message = UiText.Get("editor.msg.no_saved");
                _statusDirty = true;
                Refresh();
                return DraftError.NotFound;
            }

            OpenSavedResult r = DungeonDrafts.OpenSaved(Storage, key);
            if (r.Error == DraftError.None)
            {
                ReplaceEditor(r.Editor, r.Proof);
                Message = UiText.Format("editor.msg.opened_saved", key, r.ProofState);
            }
            else
            {
                Message = UiText.Format("editor.msg.open_failed", r.Error);
            }

            _statusDirty = true;
            Refresh();
            return r.Error;
        }

        /// <summary>클리어 후 저장. 검사와 차감은 전부 DungeonSaver가 한다.</summary>
        public SaveResult Save()
        {
            // 지난 시간은 이전 요율로 먼저 정산한다. 그다음에 건설비를 받는다(docs/specs/_archive/dungeon-operation.md §4.3).
            if (Village != null)
            {
                Village.SettleDungeons();
            }

            SaveResult r = DungeonSaver.SaveCleared(Editor.Snapshot(), Proof, Ledger, Storage, Clock);
            LastSave = r;
            if (r.Ok)
            {
                Message = UiText.Format("editor.msg.saved", r.Quote.Charge);
                RefreshBaseline();
                if (Village != null)
                {
                    Village.ApplySavedDungeon(Editor.Snapshot().Id);
                }

                // 차감은 원장에서 이미 끝났다. 마을 파일에 못 쓰면 다음 실행에서 차감이 사라지므로 알린다(되돌리지는 않는다).
                if (Village != null && !Village.Save())
                {
                    Message = UiText.Format("editor.msg.saved_village_failed", r.Quote.Charge);
                }
            }
            else
            {
                Message = UiText.Format("editor.msg.save_failed", Describe(r));
            }

            _statusDirty = true;
            Refresh();
            return r;
        }

        // ---- 방 프리셋 (docs/specs/_archive/m5-3-room-preset.md) ----

        /// <summary>확인 대화창이 떠 있는가. 떠 있는 동안 뒤쪽 편집/카메라 입력은 막힌다.</summary>
        public bool DialogOpen
        {
            get { return _ui != null && _ui.Dialog.IsOpen; }
        }

        /// <summary>프리셋 모드에서 고른 프리셋. 프리셋 모드가 아니거나 그 프리셋이 사라졌으면 null.</summary>
        public RoomPreset SelectedPreset
        {
            get { return FindPreset(SelectedPresetId); }
        }

        private RoomPreset FindPreset(string id)
        {
            if (id == null)
            {
                return null;
            }

            RoomPreset preset;
            if (RoomPresets.TryGet(id, out preset))
            {
                return preset;
            }

            foreach (RoomPreset user in _userPresets)
            {
                if (user.Id == id)
                {
                    return user;
                }
            }

            return null;
        }

        public IReadOnlyList<RoomPreset> UserPresets
        {
            get { return _userPresets; }
        }

        /// <summary>현재 탭이 보여 주는 프리셋 목록.</summary>
        public IReadOnlyList<RoomPreset> VisiblePresets
        {
            get { return PresetTab == PresetPopup.TabCustom ? (IReadOnlyList<RoomPreset>)_userPresets : RoomPresets.BuiltIn; }
        }

        public void TogglePresetPopup()
        {
            if (Mode != EditorMode.Edit || Editor == null || DialogOpen)
            {
                return;
            }

            PresetPopupOpen = !PresetPopupOpen;
            RefreshPresetUi();
        }

        public void ClosePresetPopup()
        {
            if (!PresetPopupOpen)
            {
                return;
            }

            PresetPopupOpen = false;
            RefreshPresetUi();
        }

        public void SetPresetTab(int tab)
        {
            if (tab < 0 || tab >= PresetPopup.TabCount || tab == PresetTab)
            {
                return;
            }

            PresetTab = tab;
            RefreshPresetUi();
        }

        /// <summary>
        /// 팝업에서 프리셋을 고른다: 팝업이 닫히고 방 추가 모드가 켜진다(프리셋 모드). 미니맵의 빈 슬롯(+)을 누르면 그 자리에
        /// 새 방이 생기고, 기존 방을 누르면 그 방을 덮어쓸지 묻는다. 고른 프리셋은 이 모드 안에서만 존재한다:
        /// 방이 만들어지거나 덮어쓰기가 끝나거나 Esc로 취소하거나 다른 모드로 가면 사라진다. 모르는 id면 false.
        /// </summary>
        public bool PickPreset(string id)
        {
            if (Mode != EditorMode.Edit || Editor == null || DialogOpen || FindPreset(id) == null)
            {
                return false;
            }

            _pickedPresetId = id;
            PresetPopupOpen = false;
            AddRoomMode = true;
            _presetMode = true;
            MoveRoomMode = false;
            Message = UiText.Get("editor.msg.preset_pick");
            _statusDirty = true;
            RefreshPresetUi();
            Refresh();
            return true;
        }

        /// <summary>
        /// 프리셋 모드에서 미니맵의 기존 방을 눌렀을 때: 방 밖과 이어진 방이면 대화창 없이 이유를 알리고, 아니면 확인 대화창을 띄운다.
        /// 대화창의 실행 버튼을 눌러야 덮어쓴다(UI가 없는 호스트는 바로 덮어쓴다).
        /// </summary>
        public void RequestApplyPreset(string roomId)
        {
            if (Mode != EditorMode.Edit || Editor == null || DialogOpen || SelectedPreset == null)
            {
                return;
            }

            PresetPopupOpen = false;
            EditError blocked = Editor.CanOverwriteRoom(roomId);
            if (blocked != EditError.None)
            {
                Message = OverwriteBlockedMessage(blocked);
                _statusDirty = true;
                RefreshPresetUi();
                Refresh();
                return;
            }

            if (_ui == null)
            {
                ApplyPreset(roomId);
                return;
            }

            RefreshPresetUi();
            string target = roomId;
            _ui.Dialog.Show(UiText.Format("editor.msg.overwrite_confirm", roomId), _thumbs.Get(SelectedPreset), UiText.Get("editor.msg.overwrite"), () => ApplyPreset(target));
            _statusDirty = true;
        }

        /// <summary>
        /// 선택한 프리셋으로 방을 덮어쓴다(확인 뒤). 실행 취소 한 단계.
        /// 성공하면 그 방이 활성 방이 되고 방 추가 모드(프리셋 모드)가 끝난다.
        /// </summary>
        public EditResult ApplyPreset(string roomId)
        {
            RoomPreset preset = SelectedPreset;
            if (preset == null)
            {
                return EditResult.Fail(EditError.UnknownPreset);
            }

            Tools.Cancel();
            EditResult r = Editor.ApplyPresetToRoom(roomId, preset);
            if (r.Ok)
            {
                AddRoomMode = false;
                _presetMode = false;
                string previous = CurrentRoomId;
                CurrentRoomId = roomId;
                EaseMinimapToActiveRoom(previous, roomId);
                FocusRoom(roomId, false);
            }

            Message = r.Ok ? string.Empty : OverwriteBlockedMessage(r.Error);
            _statusDirty = true;
            Refresh();
            return r;
        }

        /// <summary>Save as Preset 버튼: 활성 방을 사용자 프리셋으로 저장한다(쓰려면 팝업의 Custom 탭에서 고른다).</summary>
        public void SaveRoomAsPreset()
        {
            if (Mode != EditorMode.Edit || Editor == null || DialogOpen)
            {
                return;
            }

            string id = Presets.NextUserId();
            RoomPreset preset = Editor.CapturePreset(CurrentRoomId, id);
            if (preset == null)
            {
                Message = UiText.Get("editor.msg.preset_cannot_save");
            }
            else
            {
                PresetStoreResult result = Presets.Save(preset);
                if (result == PresetStoreResult.Ok)
                {
                    _thumbs.RemoveUser(id);
                    _userPresets = Presets.Load();
                    Message = UiText.Get("editor.msg.preset_saved");
                }
                else
                {
                    Message = result == PresetStoreResult.TooMany
                        ? UiText.Format("editor.msg.preset_too_many", DungeonLimits.MaxUserPresets)
                        : UiText.Format("editor.msg.preset_save_failed", result);
                }
            }

            _statusDirty = true;
            RefreshPresetUi();
            Refresh();
        }

        /// <summary>팝업의 x 버튼: 사용자 프리셋 삭제를 확인 대화창으로 묻는다. 내장이거나 모르는 id면 아무것도 안 한다.</summary>
        public void RequestDeletePreset(string id)
        {
            if (id == null || _ui == null || DialogOpen)
            {
                return;
            }

            RoomPreset target = null;
            foreach (RoomPreset user in _userPresets)
            {
                if (user.Id == id)
                {
                    target = user;
                }
            }

            if (target == null)
            {
                return;
            }

            PresetPopupOpen = false;
            RefreshPresetUi();
            _ui.Dialog.Show(UiText.Get("editor.msg.preset_delete_confirm"), _thumbs.Get(target), UiText.Get("common.delete"), () => DeletePreset(id));
        }

        /// <summary>사용자 프리셋을 지운다(확인 뒤). 지금 프리셋 모드에서 고른 프리셋이면 그 모드를 끝낸다.</summary>
        public PresetStoreResult DeletePreset(string id)
        {
            PresetStoreResult result = Presets.Delete(id);
            _thumbs.RemoveUser(id);
            _userPresets = Presets.Load();
            if (_pickedPresetId == id)
            {
                _pickedPresetId = null;
                if (OverwritePresetMode)
                {
                    AddRoomMode = false;
                }

                _presetMode = false;
            }

            Message = result == PresetStoreResult.Ok ? UiText.Get("editor.msg.preset_deleted") : UiText.Format("editor.msg.preset_delete_failed", result);
            _statusDirty = true;
            RefreshPresetUi();
            Refresh();
            return result;
        }

        private static string OverwriteBlockedMessage(EditError error)
        {
            switch (error)
            {
                case EditError.RoomHasStartOrGoal: return UiText.Get("editor.msg.overwrite_start_goal");
                case EditError.RoomHasLinks: return UiText.Get("editor.msg.overwrite_links");
                case EditError.RoomHasExternalTargets: return UiText.Get("editor.msg.overwrite_external");
                default: return UiText.Format("editor.msg.apply_failed", error);
            }
        }

        /// <summary>팝업 목록과 표시를 상태에 맞춘다.</summary>
        private void RefreshPresetUi()
        {
            if (_ui == null)
            {
                return;
            }

            _ui.Presets.Rebuild(PresetTab, VisiblePresets, SelectedPresetId, _thumbs);
            _ui.Presets.SetVisible(PresetPopupOpen && Mode == EditorMode.Edit);
        }

        // ---- 테스트 플레이 ----

        /// <summary>현재 던전을 직접 플레이한다. 구조 오류가 있으면 시작하지 않는다. 클리어하면 증명을 보관하고 편집으로 돌아온다.</summary>
        public bool BeginTestPlay(IPlayerInput input = null)
        {
            if (Mode == EditorMode.TestPlay || Editor == null)
            {
                return false;
            }

            List<ValidationError> errors = Editor.Validate();
            if (errors.Count > 0)
            {
                Message = UiText.Format("editor.msg.test_play_blocked", errors[0]);
                _statusDirty = true;
                Refresh();
                return false;
            }

            var go = new GameObject("TestPlay");
            go.transform.SetParent(transform, false);
            PlayBootstrap play = go.AddComponent<PlayBootstrap>();
            play.AutoTick = TestPlayUsesRealInput;
            if (!play.Initialize(DungeonWriter.Write(Editor.Snapshot()), input))
            {
                ViewObjects.Dispose(go);
                Message = UiText.Get("editor.msg.test_play_failed");
                _statusDirty = true;
                Refresh();
                return false;
            }

            _play = play;
            Mode = EditorMode.TestPlay;
            Tools.Cancel();
            AddRoomMode = false;
            MoveRoomMode = false;
            PresetPopupOpen = false;
            _view.SetActive(false);
            if (_ui != null)
            {
                _ui.SetTestPlay(true);
            }

            Message = UiText.Get("editor.msg.test_play_goal");
            _statusDirty = true;
            return true;
        }

        public void EndTestPlay()
        {
            if (Mode != EditorMode.TestPlay)
            {
                return;
            }

            if (_play != null)
            {
                ViewObjects.Dispose(_play.gameObject);
                _play = null;
            }

            Mode = EditorMode.Edit;
            _view.SetActive(true);
            if (_ui != null)
            {
                _ui.SetTestPlay(false);
            }

            _miniKey = null;
            _statusDirty = true;
            Refresh();
        }

        /// <summary>테스트 플레이가 클리어됐으면 증명을 보관하고 편집으로 돌아온다(Update가 매 프레임 부른다).</summary>
        public void PollTestPlay()
        {
            if (Mode != EditorMode.TestPlay || _play == null || _play.ClearedProof == null)
            {
                return;
            }

            Proof = _play.ClearedProof;
            Message = UiText.Format("editor.msg.cleared_proof", Proof.Moves.Length);
            EndTestPlay();
        }

        // ---- 공유와 마을 복귀 (docs/specs/_archive/m6-2-share-ui.md §4.3, §4.5) ----

        /// <summary>클립보드, 공유 파일, 작업 실행기, 씬 로더를 바꾼다(테스트용). Initialize 전에 부른다.</summary>
        public void ConfigureShare(IClipboard clipboard, IShareFiles files, IJobRunner runner, ISceneLoader loader)
        {
            _clipboard = clipboard;
            _shareFiles = files;
            _runner = runner;
            _pool = runner as ThreadPoolJobRunner;
            _jobs = new ShareJobs(runner);
            _flow = new SceneFlow(loader);
        }

        /// <summary>공유 작업이 실행 중인가.</summary>
        public bool ShareBusy
        {
            get { return _jobs != null && _jobs.Busy; }
        }

        /// <summary>마지막으로 저장한 뒤 바꾼 것이 있는가. 저장본이 없으면 되돌리기 기록이 있는지로 본다.</summary>
        public bool HasUnsavedEdits
        {
            get
            {
                if (Editor == null)
                {
                    return false;
                }

                if (_baseline == null)
                {
                    return Editor.CanUndo;
                }

                return DungeonWriter.Write(Editor.Snapshot()) != DungeonWriter.Write(_baseline);
            }
        }

        private void EnsureShare()
        {
            if (_clipboard == null)
            {
                _clipboard = new SystemClipboard();
            }

            if (_shareFiles == null)
            {
                _shareFiles = FileShareFiles.CreateDefault();
            }

            if (_runner == null)
            {
                _pool = new ThreadPoolJobRunner();
                _runner = _pool;
            }

            if (_jobs == null)
            {
                _jobs = new ShareJobs(_runner);
            }

            if (_flow == null)
            {
                _flow = new SceneFlow(new UnitySceneLoader());
            }

            _export = new ShareExportActions(Storage, Clock, _clipboard, _shareFiles, _jobs);
        }

        /// <summary>현재 던전의 저장본 키. 현재 던전이 저장돼 있지 않으면 null(다른 던전을 대신 내보내지 않는다).</summary>
        private string CurrentSavedKey()
        {
            string id = Editor.Snapshot().Id;
            return ContainsId(Storage.List(StorageKind.Saved), id) ? id : null;
        }

        private void ReportShare(string text)
        {
            Message = text;
            _statusDirty = true;
            Refresh();
        }

        /// <summary>저장된 현재 던전을 공유 코드로 클립보드에 복사한다(백그라운드 실행).</summary>
        public bool CopyCode()
        {
            if (Editor == null || Mode != EditorMode.Edit || DialogOpen)
            {
                return false;
            }

            string key = CurrentSavedKey();
            return _export.CopyCode(key, key != null && HasUnsavedEdits, ReportShare);
        }

        /// <summary>저장된 현재 던전을 봉투 JSON 파일로 내보낸다(백그라운드 실행).</summary>
        public bool ExportFile()
        {
            if (Editor == null || Mode != EditorMode.Edit || DialogOpen)
            {
                return false;
            }

            string key = CurrentSavedKey();
            return _export.ExportFile(key, key != null && HasUnsavedEdits, ReportShare);
        }

        /// <summary>마을로 돌아간다. 저장하지 않은 편집이 있으면 확인 대화창을 먼저 띄운다.</summary>
        public void RequestBackToVillage()
        {
            if (Editor == null || Mode != EditorMode.Edit || DialogOpen)
            {
                return;
            }

            if (HasUnsavedEdits && _ui != null)
            {
                _ui.Dialog.Show(UiText.Get("editor.msg.leave_confirm"), null, UiText.Get("editor.msg.leave"), BackToVillage);
                return;
            }

            BackToVillage();
        }

        /// <summary>확인 없이 마을로 돌아간다. 진행 중인 공유 작업의 결과는 버린다.</summary>
        public void BackToVillage()
        {
            if (_jobs != null)
            {
                _jobs.Cancel();
            }

            _flow.ToVillage(null);
        }

        // ---- 내부 ----

        private void ReplaceEditor(DungeonEditor editor, ClearProof proof)
        {
            ToolSelection previous = Tools != null ? Tools.Selection : new ToolSelection(ToolKind.Floor);
            bool repeat = Tools != null && Tools.RepeatPlacement;
            Editor = editor;
            _editorSerial++;
            Tools = new EditorToolController(editor);
            Tools.Select(previous);
            Tools.RepeatPlacement = repeat;
            if (_ui != null)
            {
                _ui.SetRepeatActive(repeat);
            }

            Proof = proof;
            AddRoomMode = false;
            MoveRoomMode = false;
            _pickedPresetId = null;
            _presetMode = false;
            PresetPopupOpen = false;
            if (_ui != null)
            {
                _ui.Dialog.Cancel();
            }

            _miniPanX = 0;
            _miniPanY = 0;
            _miniKey = null;
            _view.Invalidate();
            IReadOnlyList<string> ids = editor.RoomIds();
            CurrentRoomId = editor.Snapshot().Start.Room;
            if (ids.Count > 0 && !ContainsId(ids, CurrentRoomId))
            {
                CurrentRoomId = ids[0];
            }

            FocusRoom(CurrentRoomId, true);
            RefreshBaseline();
            RefreshPresetUi();
            _statusDirty = true;
            Refresh();
        }

        /// <summary>실패하면 "{동작} failed: {오류}" 문구를 낸다. whatKey는 UiText 키(editor.act.*)다.</summary>
        private void Report(EditResult r, string whatKey)
        {
            Message = r.Ok ? string.Empty : UiText.Format("editor.msg.action_failed", UiText.Get(whatKey), r.Error);
            _statusDirty = true;
            Refresh();
        }

        private void StepRoom(int step)
        {
            IReadOnlyList<string> ids = Editor.RoomIds();
            int index = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == CurrentRoomId)
                {
                    index = i;
                }
            }

            SelectRoom(ids[(index + step + ids.Count) % ids.Count]);
        }

        private static bool ContainsId(IReadOnlyList<string> ids, string id)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (ids[i] == id)
                {
                    return true;
                }
            }

            return false;
        }

        private string PickKey(StorageKind kind)
        {
            IReadOnlyList<string> keys = Storage.List(kind);
            if (keys.Count == 0)
            {
                return null;
            }

            string current = Editor.Snapshot().Id;
            return ContainsId(keys, current) ? current : keys[keys.Count - 1];
        }

        /// <summary>저장 비용 견적의 기준이 되는 저장본(현재 던전 id)을 다시 읽는다.</summary>
        private void RefreshBaseline()
        {
            _baseline = null;
            string json;
            string proofJson;
            if (Storage.TryRead(StorageKind.Saved, Editor.Snapshot().Id, out json, out proofJson))
            {
                DungeonLoadResult loaded = DungeonLoader.Load(json);
                if (loaded.Success)
                {
                    _baseline = loaded.Data;
                }
            }
        }

        /// <summary>사용자 동작 뒤에만 부른다(프레임마다 부르지 않는다): 필요하면 방 뷰를 다시 만들고 상태 문구를 다시 계산한다.</summary>
        private void Refresh()
        {
            _statusDirty = true;
            IReadOnlyList<string> ids = Editor.RoomIds();
            if (!ContainsId(ids, CurrentRoomId))
            {
                CurrentRoomId = ids[0];
                _miniPanX = 0;
                _miniPanY = 0;
                FocusRoom(CurrentRoomId, false);
            }

            if (Mode == EditorMode.Edit)
            {
                ApplyCameraAndSync();
            }

            RefreshPending();
            RefreshSelection();
            RefreshPreview();
            RefreshMinimap();
            if (_statusDirty)
            {
                RebuildStatus();
            }
        }

        /// <summary>편집기의 현재 던전 스냅샷(Revision이 같으면 복사하지 않고 재사용)과 거기서 파생되는 배치/라벨을 맞춘다.</summary>
        private DungeonData CurrentData()
        {
            if (_snap == null || _snapEditor != Editor || _snapRevision != Editor.Revision)
            {
                _snap = Editor.Snapshot();
                _snapEditor = Editor;
                _snapRevision = Editor.Revision;
                _placements = EditWorld.Placements(_snap);
                _labels = ConnectionLabels.Compute(_snap);
            }

            return _snap;
        }

        private bool IsPlacementVisible(RoomPlacement p)
        {
            return EditWorld.IsSlotVisible(_rig.Focus, _rig.OrthoSize, Aspect(), p.SlotX, p.SlotY);
        }

        /// <summary>카메라를 장치 상태대로 놓고, 방 뷰를 던전과 보이는 범위에 맞춘다.</summary>
        private void ApplyCameraAndSync()
        {
            DungeonData d = CurrentData();
            if (_isVisible == null)
            {
                _isVisible = IsPlacementVisible;
            }

            _view.Sync(d, Editor.Revision, CurrentRoomId, _labels, _placements, _isVisible);
            RoomPlacement current;
            if (EditWorld.TryFind(_placements, CurrentRoomId, out current))
            {
                _roomW = current.W;
                _roomH = current.H;
            }

            if (_camera != null)
            {
                QuarterViewCamera.Apply(_camera, _rig.Frame());
            }

            _lastRigVersion = _rig.Version;
        }

        private void RefreshMinimap()
        {
            if (Mode != EditorMode.Edit)
            {
                return;
            }

            Minimap = MinimapLayout.Build(CurrentData(), CurrentRoomId, _miniPanX, _miniPanY, AddRoomMode || MoveRoomMode, EditorMinimap.BoxWidth, MinimapCell);
            // 범위 밖으로 쌓인 이동량은 버려서, 끝에서 반대로 끌었을 때 바로 반응하게 한다.
            _miniPanX = Minimap.PanX;
            _miniPanY = Minimap.PanY;
            if (_ui == null)
            {
                return;
            }

            // 슬롯 경계를 넘지 않은 드래그는 소수 오프셋만 바꾼다(다시 만들지 않는다).
            string key = _editorSerial + "|" + Editor.Revision + "|" + CurrentRoomId + "|" + AddRoomMode + "|" + MoveRoomMode + "|" + Minimap.StructureKey(AddRoomMode || MoveRoomMode);
            if (key == _miniKey)
            {
                _ui.SetMinimapOffset(Minimap);
                return;
            }

            _miniKey = key;
            _ui.SetMinimap(Minimap, AddRoomMode, MoveRoomMode);
        }

        private void RefreshPending()
        {
            if (Mode != EditorMode.Edit)
            {
                return;
            }

            if (Tools.HasPendingLink)
            {
                _view.SetPending(true, Tools.PendingFrom.RoomId, Tools.PendingFrom.X, Tools.PendingFrom.Y);
                return;
            }

            if (Tools.PendingSwitch != null)
            {
                EntityType type;
                string room;
                GridPos pos;
                if (Editor.TryGetEntity(Tools.PendingSwitch, out type, out room, out pos))
                {
                    _view.SetPending(true, room, pos.X, pos.Y);
                    return;
                }
            }

            _view.SetPending(false, null, 0, 0);
        }

        /// <summary>선택 표식과 회전 버튼을 선택 상태에 맞춘다(활성 방의 선택만 보인다).</summary>
        private void RefreshSelection()
        {
            if (Mode != EditorMode.Edit)
            {
                return;
            }

            EntityType type = EntityType.Unknown;
            string room = null;
            GridPos pos = default(GridPos);
            string id = Tools.SelectedEntityIn(CurrentRoomId);
            bool found = id != null && Editor.TryGetEntity(id, out type, out room, out pos);
            _view.SetSelected(found, room, pos.X, pos.Y);
            if (_ui != null)
            {
                // 놓기 도구가 방향을 가질 수 있는 종류면 놓을 방향을, 아니면 선택된 엔티티를 돌린다(entity-placement §4.5).
                bool placing = Tools.Selection.Kind == ToolKind.Entity && EntityFacing.IsAllowed(Tools.Selection.Entity);
                _ui.SetRotateVisible(placing || (found && EntityFacing.IsAllowed(type)));
            }
        }

        /// <summary>
        /// 커서 칸에 놓일 엔티티의 미리보기를 맞춘다(docs/specs/_archive/entity-placement.md §4.7). 엔티티 도구이고 포인터가 칸을 가리킬 때만 보이며,
        /// 놓을 수 없는 칸이면 빨간 틴트로 보인다. 프레임마다 불러도 가볍다(뷰가 같은 키면 위치만 옮긴다).
        /// </summary>
        private void RefreshPreview()
        {
            if (_view == null)
            {
                return;
            }

            bool show = Mode == EditorMode.Edit && Editor != null && !PanTool && _hoverRoom != null
                && Tools.Selection.Kind == ToolKind.Entity;
            if (!show)
            {
                _view.SetPreview(false, null, 0, 0, EntityType.Unknown, null, false);
                return;
            }

            EntityType type = Tools.Selection.Entity;
            bool blocked = Editor.CheckPlaceEntity(_hoverRoom, type, _hoverX, _hoverY) != EditError.None;
            _view.SetPreview(true, _hoverRoom, _hoverX, _hoverY, type, Tools.PlacementFacingAt(_hoverRoom, _hoverX, _hoverY), blocked);
        }

        private void RebuildStatus()
        {
            _statusDirty = false;
            DungeonData d = Editor.Snapshot();
            Quote = DungeonBudget.Quote(d, _baseline);
            List<ValidationError> errors = Editor.Validate();
            ValidationErrorCount = errors.Count;
            ProofIsValid = Proof != null && ClearProofVerifier.Verify(d, Proof).Valid;

            _status.Length = 0;
            if (Village != null)
            {
                DBV.Core.Economy.Resources b = Ledger.Balances;
                _status.Append(UiText.Format("village.resources", b.Wood, b.Stone, b.Gold)).Append('\n');
            }
            else
            {
                _status.Append(UiText.Get("editor.status.sandbox")).Append("  ").Append(Ledger.Balances).Append('\n');
            }
            _status.Append(UiText.Format("editor.status.room", CurrentRoomId, _roomW, _roomH, Editor.Revision,
                UiText.Get(PanTool ? "editor.btn.pan" : EditorUi.ToolLabelKey(Tools.Selection.Kind))));
            if (!PanTool && Tools.Selection.Kind == ToolKind.Entity)
            {
                _status.Append(' ').Append(UiText.Get(EditorUi.EntityLabelKey(Tools.Selection.Entity)));
                if (Tools.PlacementFacing.HasValue)
                {
                    _status.Append(UiText.Format("editor.status.placing_facing", Tools.PlacementFacing.Value));
                }

                if (Tools.RepeatPlacement)
                {
                    _status.Append(UiText.Get("editor.status.repeat"));
                }
            }

            if (Tools.HasPending)
            {
                _status.Append(UiText.Get("editor.status.pending"));
            }

            _status.Append('\n');
            string selected = Tools.SelectedEntityIn(CurrentRoomId);
            EntityType selectedType;
            string selectedRoom;
            GridPos selectedPos;
            if (selected != null && Editor.TryGetEntity(selected, out selectedType, out selectedRoom, out selectedPos))
            {
                string name = UiText.Get(EditorUi.EntityLabelKey(selectedType));
                int degrees;
                _status.Append(Editor.TryGetFacing(selected, out degrees)
                    ? UiText.Format("editor.status.selected_facing", name, selected, degrees)
                    : UiText.Format("editor.status.selected", name, selected)).Append('\n');
            }

            _status.Append(UiText.Format("editor.status.cost", Quote.Total, Quote.Charge, Quote.UpkeepPerHour)).Append('\n');
            _status.Append(UiText.Format("editor.status.check", errors.Count == 0
                ? UiText.Get("editor.status.check_ok")
                : UiText.Format("editor.status.check_errors", errors.Count, errors[0])));
            _status.Append(UiText.Format("editor.status.proof", Proof == null
                ? UiText.Get("editor.status.proof_none")
                : UiText.Get(ProofIsValid ? "editor.status.proof_valid" : "editor.status.proof_invalid"))).Append('\n');
            if (!string.IsNullOrEmpty(Message))
            {
                _status.Append("> ").Append(Message);
            }

            StatusText = _status.ToString();
            if (_ui != null)
            {
                _ui.SetStatus(StatusText);
            }
        }

        private static string Describe(SaveResult r)
        {
            switch (r.Error)
            {
                case SaveError.InvalidId:
                    return UiText.Get("editor.save.invalid_id");
                case SaveError.InvalidDungeon:
                    return r.ValidationErrors.Count > 0
                        ? UiText.Format("editor.save.invalid_dungeon_first", r.ValidationErrors[0])
                        : UiText.Get("editor.save.invalid_dungeon");
                case SaveError.NotSolvable:
                    return UiText.Get("editor.save.unsolvable");
                case SaveError.NotCleared:
                    return UiText.Format("editor.save.not_cleared", r.Proof != null ? r.Proof.Reason.ToString() : UiText.Get("editor.status.proof_none"));
                case SaveError.InsufficientFunds:
                    return UiText.Format("editor.save.insufficient", r.Quote.Charge);
                case SaveError.StorageFailed:
                    return UiText.Get("editor.save.storage_failed");
                case SaveError.TooManyDungeons:
                    return UiText.Format("editor.save.too_many", DBV.Core.Economy.EconomyTable.MaxDungeons);
                default:
                    return r.Error.ToString();
            }
        }

        private void EnsureCameraAndLight()
        {
            if (_camera == null)
            {
                _camera = Camera.main;
            }

            if (_camera == null)
            {
                var go = new GameObject("DBV Editor Camera");
                go.tag = "MainCamera";
                go.transform.SetParent(transform, false);
                _camera = go.AddComponent<Camera>();
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = UiTheme.CameraBackground;
            }

            if (UnityEngine.Object.FindFirstObjectByType<Light>() == null)
            {
                var lightGo = new GameObject("DBV Light");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                lightGo.AddComponent<Light>().type = LightType.Directional;
            }
        }
    }
}
