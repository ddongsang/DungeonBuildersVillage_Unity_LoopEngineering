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
    /// 던전 에디터 진입점 (docs/specs/m5-editor.md §4.5). 편집 규칙, 비용, 저장 게이트는 전부 Core가 답하고,
    /// 이 클래스는 포인터 입력을 칸 클릭으로 바꾸고 결과를 화면과 상태 문구에 반영만 한다.
    /// 마을과 연결하기 전까지 샌드박스 원장(EditorSandbox)을 쓴다.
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
        private int _builtRevision = -1;
        private int _roomW;
        private int _roomH;
        private DungeonData _baseline;
        private bool _statusDirty = true;
        private readonly StringBuilder _status = new StringBuilder();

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
                Initialize(DungeonEditor.NewDungeon(rng, "local", "Player"), FileDungeonStorage.CreateDefault(),
                    new InputSystemEditorPointer(), EditorSandbox.StartingBalance);
            }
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

            PollTestPlay();
        }

        /// <summary>편집기, 저장소, 포인터, 샌드박스 잔액으로 시작한다. 다시 부르면 처음 상태로 돌아간다.</summary>
        public void Initialize(DungeonEditor editor, IDungeonStorage storage, IEditorPointer pointer, DBV.Core.Economy.Resources startingBalance)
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

            Clock = new UnityClock();
            Ledger = new Ledger(Clock, startingBalance);
            Storage = storage;
            Pointer = pointer;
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

            EditResult r = Tools.Click(CurrentRoomId, x, y);
            Message = r.Ok ? string.Empty : "Edit failed: " + r.Error;
            Refresh();
            return r;
        }

        public void SelectTool(ToolSelection selection)
        {
            Tools.Select(selection);
            Refresh();
        }

        /// <summary>포인터가 가리키는 칸을 커서로 보이고, 눌렀으면 클릭한다. 취소 입력은 대기 중인 2단계 도구를 푼다.</summary>
        public void UpdateEditor()
        {
            if (Mode != EditorMode.Edit || Editor == null || Pointer == null || _camera == null)
            {
                return;
            }

            if (Pointer.CancelPressedThisFrame)
            {
                Tools.Cancel();
                Refresh();
            }

            int x = -1;
            int y = -1;
            bool hit = !Pointer.IsOverUi && TryCellAt(Pointer.Position, out x, out y);
            _view.SetCursor(hit, x, y);
            if (hit && Pointer.PressedThisFrame)
            {
                ClickCell(x, y);
            }
        }

        /// <summary>화면 점이 가리키는 현재 방의 칸.</summary>
        public bool TryCellAt(Vector2 screenPoint, out int x, out int y)
        {
            x = -1;
            y = -1;
            if (_camera == null || _roomW <= 0)
            {
                return false;
            }

            float w = _camera.pixelWidth;
            float h = _camera.pixelHeight;
            CameraFrame frame = QuarterViewCamera.Frame(_roomW, _roomH, h > 0f ? w / h : 0f);
            return EditPointer.TryScreenToCell(frame, _roomW, _roomH, screenPoint, w, h, out x, out y);
        }

        public void Undo()
        {
            Report(Editor.Undo(), "Undo");
        }

        public void Redo()
        {
            Report(Editor.Redo(), "Redo");
        }

        public void SelectRoom(string roomId)
        {
            foreach (string id in Editor.RoomIds())
            {
                if (id == roomId)
                {
                    // 대기 중인 링크/스위치 대상 지정은 유지한다: 방 사이 링크는 첫 클릭 뒤 방을 바꿔 둘째 클릭을 해야 만들어진다.
                    CurrentRoomId = id;
                    Refresh();
                    return;
                }
            }
        }

        public void NextRoom()
        {
            StepRoom(1);
        }

        public void PreviousRoom()
        {
            StepRoom(-1);
        }

        public void AddRoom()
        {
            EditResult r = Editor.AddRoom(DefaultRoomWidth, DefaultRoomHeight);
            if (r.Ok)
            {
                CurrentRoomId = r.NewId;
            }

            Report(r, "Add room");
        }

        public void RemoveCurrentRoom()
        {
            EditResult r = Editor.RemoveRoom(CurrentRoomId);
            Tools.Cancel();
            Report(r, "Remove room");
        }

        // ---- 분석, 저장 ----

        public SolveResult Solve()
        {
            SolveResult s = Editor.Solve(new SolverOptions(), Clock);
            switch (s.Status)
            {
                case SolveStatus.Solvable:
                    Message = "Solvable in " + s.Path.Count + " moves";
                    break;
                case SolveStatus.Unsolvable:
                    Message = "Unsolvable: " + s.UnsolvableReason;
                    break;
                default:
                    Message = "Unknown: " + s.UnknownReason;
                    break;
            }

            _statusDirty = true;
            Refresh();
            return s;
        }

        public DraftError SaveDraft()
        {
            DraftError e = DungeonDrafts.Save(Editor.Snapshot(), Storage);
            Message = e == DraftError.None ? "Draft saved" : "Draft save failed: " + e;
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
                Message = "No draft found";
                _statusDirty = true;
                Refresh();
                return DraftError.NotFound;
            }

            DraftLoadResult r = DungeonDrafts.Load(Storage, key);
            if (r.Error == DraftError.None)
            {
                ReplaceEditor(r.Editor, null);
                Message = "Draft loaded: " + key;
                _statusDirty = true;
                Refresh();
            }
            else
            {
                Message = "Draft load failed: " + r.Error;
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
                Message = "No saved dungeon found";
                _statusDirty = true;
                Refresh();
                return DraftError.NotFound;
            }

            OpenSavedResult r = DungeonDrafts.OpenSaved(Storage, key);
            if (r.Error == DraftError.None)
            {
                ReplaceEditor(r.Editor, r.Proof);
                Message = "Opened saved: " + key + " (proof " + r.ProofState + ")";
            }
            else
            {
                Message = "Open failed: " + r.Error;
            }

            _statusDirty = true;
            Refresh();
            return r.Error;
        }

        /// <summary>클리어 후 저장. 검사와 차감은 전부 DungeonSaver가 한다.</summary>
        public SaveResult Save()
        {
            SaveResult r = DungeonSaver.SaveCleared(Editor.Snapshot(), Proof, Ledger, Storage, Clock);
            LastSave = r;
            if (r.Ok)
            {
                Message = "Saved. Charged " + r.Quote.Charge;
                RefreshBaseline();
            }
            else
            {
                Message = "Save failed: " + Describe(r);
            }

            _statusDirty = true;
            Refresh();
            return r;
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
                Message = "Cannot test play: " + errors[0];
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
                Message = "Cannot test play";
                _statusDirty = true;
                Refresh();
                return false;
            }

            _play = play;
            Mode = EditorMode.TestPlay;
            Tools.Cancel();
            _view.SetActive(false);
            if (_ui != null)
            {
                _ui.SetTestPlay(true);
            }

            Message = "Test play: reach the goal";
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

            _builtRevision = -1;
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
            Message = "Cleared! Proof recorded (" + Proof.Moves.Length + " moves)";
            EndTestPlay();
        }

        // ---- 내부 ----

        private void ReplaceEditor(DungeonEditor editor, ClearProof proof)
        {
            ToolSelection previous = Tools != null ? Tools.Selection : new ToolSelection(ToolKind.Floor);
            Editor = editor;
            Tools = new EditorToolController(editor);
            Tools.Select(previous);
            Proof = proof;
            IReadOnlyList<string> ids = editor.RoomIds();
            CurrentRoomId = editor.Snapshot().Start.Room;
            if (ids.Count > 0 && !ContainsId(ids, CurrentRoomId))
            {
                CurrentRoomId = ids[0];
            }

            _builtRevision = -1;
            RefreshBaseline();
            _statusDirty = true;
            Refresh();
        }

        private void Report(EditResult r, string what)
        {
            Message = r.Ok ? string.Empty : what + " failed: " + r.Error;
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
            }

            if (Mode == EditorMode.Edit && (Editor.Revision != _builtRevision || _view.RoomId != CurrentRoomId))
            {
                DungeonData d = Editor.Snapshot();
                foreach (RoomData room in d.Rooms)
                {
                    if (room.Id == CurrentRoomId)
                    {
                        _view.Build(d, room);
                        _roomW = room.Size.W;
                        _roomH = room.Size.H;
                        QuarterViewCamera.Apply(_camera, room.Size.W, room.Size.H);
                        break;
                    }
                }

                _builtRevision = Editor.Revision;
                _statusDirty = true;
            }

            RefreshPending();
            if (_statusDirty)
            {
                RebuildStatus();
            }
        }

        private void RefreshPending()
        {
            if (Mode != EditorMode.Edit)
            {
                return;
            }

            if (Tools.HasPendingLink && Tools.PendingFrom.RoomId == CurrentRoomId)
            {
                _view.SetPending(true, Tools.PendingFrom.X, Tools.PendingFrom.Y);
                return;
            }

            if (Tools.PendingSwitch != null)
            {
                EntityType type;
                string room;
                GridPos pos;
                if (Editor.TryGetEntity(Tools.PendingSwitch, out type, out room, out pos) && room == CurrentRoomId)
                {
                    _view.SetPending(true, pos.X, pos.Y);
                    return;
                }
            }

            _view.SetPending(false, 0, 0);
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
            _status.Append(EditorSandbox.Label).Append("  ").Append(Ledger.Balances).Append('\n');
            _status.Append("Room ").Append(CurrentRoomId).Append(" (").Append(_roomW).Append('x').Append(_roomH)
                .Append(")  Rev ").Append(Editor.Revision).Append("  Tool: ").Append(Tools.Selection.Kind);
            if (Tools.Selection.Kind == ToolKind.Entity)
            {
                _status.Append(' ').Append(Tools.Selection.Entity);
            }

            if (Tools.HasPending)
            {
                _status.Append("  (pending: click again, Esc cancels)");
            }

            _status.Append('\n');
            _status.Append("Cost ").Append(Quote.Total).Append("  Charge ").Append(Quote.Charge)
                .Append("  Upkeep/h ").Append(Quote.UpkeepPerHour).Append('\n');
            _status.Append("Check: ");
            if (errors.Count == 0)
            {
                _status.Append("OK");
            }
            else
            {
                _status.Append(errors.Count).Append(" error(s), first: ").Append(errors[0]);
            }

            _status.Append("   Proof: ").Append(Proof == null ? "none" : (ProofIsValid ? "valid" : "invalid")).Append('\n');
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
                    return "invalid dungeon id";
                case SaveError.InvalidDungeon:
                    return r.ValidationErrors.Count > 0 ? "invalid dungeon: " + r.ValidationErrors[0] : "invalid dungeon";
                case SaveError.NotSolvable:
                    return "the dungeon is unsolvable";
                case SaveError.NotCleared:
                    return "clear it yourself first (proof: " + (r.Proof != null ? r.Proof.Reason.ToString() : "none") + ")";
                case SaveError.InsufficientFunds:
                    return "not enough resources (need " + r.Quote.Charge + ")";
                case SaveError.StorageFailed:
                    return "could not write the file";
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
                _camera.backgroundColor = new Color(0.12f, 0.12f, 0.16f);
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
