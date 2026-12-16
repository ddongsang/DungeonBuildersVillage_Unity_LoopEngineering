using System.Collections.Generic;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 던전 1개를 플레이하는 진입점 (docs/specs/_archive/m4-unity-view.md §4.3). 규칙은 전부 DungeonSession/PlayerMotion(Core)이 답하고,
    /// 이 클래스는 입력을 틱으로 바꾸고 결과를 화면에 반영만 한다.
    /// </summary>
    public sealed class PlayBootstrap : MonoBehaviour
    {
        [SerializeField] private TextAsset _dungeon;
        [SerializeField] private Camera _camera;

        /// <summary>끄면 FixedUpdate에서 자동으로 틱하지 않는다(테스트가 Tick을 직접 호출).</summary>
        public bool AutoTick = true;

        private IPlayerInput _input;
        private ViewState _viewState;
        private RoomView _roomView;
        private GameObject _player;
        private string _hud = string.Empty;
        private GUIStyle _hudStyle;
        private readonly StringBuilder _hudBuilder = new StringBuilder();

        public DungeonSession Session { get; private set; }

        public PlayerMotion Motion { get; private set; }

        public RoomView Room { get { return _roomView; } }

        public ViewState View { get { return _viewState; } }

        public GameObject PlayerObject { get { return _player; } }

        public Camera ViewCamera { get { return _camera; } }

        /// <summary>도착 이벤트로 클리어를 화면에 반영했는가.</summary>
        public bool ClearedShown { get; private set; }

        /// <summary>
        /// 처음 클리어한 이동까지의 입력 기록(에디터의 테스트 플레이가 클리어 증명으로 쓴다). 클리어 전에는 null, Restart가 지운다.
        /// 클리어 이동이 도착하는 틱에 키를 계속 누르고 있으면 다음 이동이 같은 틱에 시작되므로 그 이동은 뺀다.
        /// </summary>
        public ClearProof ClearedProof { get; private set; }

        public string HudText { get { return _hud; } }

        private void Awake()
        {
            if (_dungeon != null)
            {
                Initialize(_dungeon.text, null);
            }
        }

        private void OnEnable()
        {
            if (_input != null)
            {
                _input.Enable();
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.Disable();
            }
        }

        /// <summary>던전 JSON을 읽어 화면을 만든다. 읽기/검증/세션 생성에 실패하면 화면을 만들지 않고 false.</summary>
        public bool Initialize(string json, IPlayerInput input)
        {
            DungeonLoadResult loaded = DungeonLoader.Load(json);
            if (!loaded.Success)
            {
                Debug.LogError("DBV: dungeon load failed (" + loaded.ReadErrors.Count + " read, " + loaded.ValidationErrors.Count + " validation errors)");
                return false;
            }

            SessionCreateResult created = DungeonSession.Create(loaded.Data);
            if (created.Session == null)
            {
                Debug.LogError("DBV: session create failed: " + created.Error);
                return false;
            }

            Session = created.Session;
            Motion = new PlayerMotion(Session);
            Time.fixedDeltaTime = 1f / PlayTuning.TicksPerSecond;
            _viewState = new ViewState();
            _viewState.ResetFrom(Session);

            if (_input != null)
            {
                _input.Disable();
            }

            _input = input;
            if (_input == null && AutoTick)
            {
                _input = new InputSystemPlayerInput();
            }

            if (_input != null && isActiveAndEnabled)
            {
                _input.Enable();
            }

            EnsureCameraAndLight();
            if (_roomView == null)
            {
                _roomView = new RoomView(transform);
            }

            if (_player == null)
            {
                _player = ArtManifest.Create(ArtManifest.Player, "Player", transform, Vector3.zero);
            }

            ShowRoom(Session.RoomId);
            RefreshHud();
            UpdatePlayerTransform();
            return true;
        }

        private void FixedUpdate()
        {
            if (AutoTick)
            {
                Tick();
            }
        }

        private void LateUpdate()
        {
            Pump(Time.deltaTime);
        }

        /// <summary>
        /// 프레임마다 하는 화면 갱신: 플레이어 위치, 벽 컷어웨이 목표(칸이 바뀔 때만), 벽 높이 보간. 테스트는 dt를 직접 주고 부른다.
        /// </summary>
        public void Pump(float dt)
        {
            UpdatePlayerTransform();
            if (Session == null || _roomView == null)
            {
                return;
            }

            if (Session.RoomId == _roomView.RoomId)
            {
                _roomView.SetPlayerCell(Motion.CenterCellX, Motion.CenterCellY, false);
            }

            _roomView.AnimateWalls(dt);
        }

        /// <summary>F 안내를 보일 때인가: block_reset과 접촉 중이고(블록을 따라 들어가는 중이 아님) 아직 클리어 전이다.</summary>
        public bool InteractPromptVisible
        {
            get { return Session != null && !Motion.IsFollowing && !ClearedShown && Session.CanInteract; }
        }

        /// <summary>
        /// 상호작용(F)을 한다. 이동 중이거나 규칙이 거부하면(접촉 중이 아님, 바뀔 것이 없음, 옮길 빈 칸이 없음) 아무 일도 없다.
        /// 규칙은 Core가 답하고 이 메서드는 이벤트를 화면에 반영만 한다: 돌아간 블록을 옮기고 플레이어가 옮겨졌으면 벽 컷어웨이를 다시 맞춘다.
        /// </summary>
        public bool Interact()
        {
            if (Session == null || Motion.IsFollowing)
            {
                return false;
            }

            InteractResult result = Session.TryInteract();
            if (!result.Performed)
            {
                return false;
            }

            for (int i = 0; i < result.Events.Count; i++)
            {
                SessionEvent e = result.Events[i];
                if (e.Type == SessionEventType.BlockPushed)
                {
                    _viewState.Blocks[e.EntityId] = e.To;
                    _roomView.MoveBlock(e.EntityId, e.To);
                }
            }

            UpdatePlayerTransform();
            RefreshHud();
            return true;
        }

        /// <summary>입력 장치에서 읽어 한 틱 진행한다.</summary>
        public void Tick()
        {
            if (Session == null || _input == null)
            {
                return;
            }

            if (_input.ConsumeRestart())
            {
                Restart();
                return;
            }

            if (_input.ConsumeInteract())
            {
                Interact();
            }

            int x, y;
            _input.ReadMove(out x, out y);
            Tick(x, y);
        }

        /// <summary>한 방향을 누른 채로 한 틱(단순한 호출과 시험용). null이면 아무것도 누르지 않음.</summary>
        public void Tick(MoveDirection? held)
        {
            int x = 0, y = 0;
            if (held.HasValue)
            {
                switch (held.Value)
                {
                    case MoveDirection.Up: y = -1; break;
                    case MoveDirection.Down: y = 1; break;
                    case MoveDirection.Right: x = 1; break;
                    default: x = -1; break;
                }
            }

            Tick(x, y);
        }

        /// <summary>주어진 입력(그리드 축마다 -1/0/1)으로 한 틱 진행한다(시험과 Tick()이 함께 쓴다).</summary>
        public void Tick(int inputX, int inputY)
        {
            if (Session == null)
            {
                return;
            }

            int historyBefore = Session.History.Count;
            List<MotionEvent> events = Motion.Tick(inputX, inputY);
            ApplyMotionEvents(events, historyBefore);
        }

        /// <summary>
        /// 칸 단위 행동 목록(솔버 경로, 증명)을 자유 이동 입력으로 따라간다(PathFollower). 시험과 시연용.
        /// 경로를 다 따라가거나 maxTicks가 지나면 멈춘다. 다 따라갔으면 true.
        /// </summary>
        public bool DrivePath(IList<PlayAction> path, int maxTicks = 0)
        {
            if (Session == null)
            {
                return false;
            }

            var follower = new PathFollower(Session, path);
            int limit = maxTicks > 0 ? maxTicks : 200 * (path.Count + 1);
            for (int t = 0; t < limit && !follower.Done; t++)
            {
                int x, y;
                bool interact;
                follower.Next(out x, out y, out interact);
                if (interact)
                {
                    Interact();
                }
                else
                {
                    Tick(x, y);
                }
            }

            return follower.Done;
        }

        private void ApplyMotionEvents(List<MotionEvent> events, int historyBefore)
        {
            int history = historyBefore;
            for (int i = 0; i < events.Count; i++)
            {
                history++;
                ApplyMove(events[i].Move, history);
            }
        }

        public void Restart()
        {
            if (Session == null)
            {
                return;
            }

            Session.Restart();
            Motion.Reset();
            _viewState.ResetFrom(Session);
            ClearedShown = false;
            ClearedProof = null;
            ShowRoom(Session.RoomId);
            RefreshHud();
            UpdatePlayerTransform();
        }

        /// <summary>정수 고정소수점 좌표(현재 방 기준)를 방 로컬 월드 좌표로. 칸 (x, y)의 중심이 RoomLayout.CellToWorld(x, y)다.</summary>
        public static Vector3 UnitsToWorld(int x, int y)
        {
            float fx = (float)x / PlayTuning.CellUnits - 0.5f;
            float fy = (float)y / PlayTuning.CellUnits - 0.5f;
            return new Vector3(fx, 0f, -fy);
        }

        /// <summary>플레이어 오브젝트를 자유 이동 좌표에 맞춘다.</summary>
        public void UpdatePlayerTransform()
        {
            if (Session == null || _player == null)
            {
                return;
            }

            _player.transform.localPosition = UnitsToWorld(Motion.X, Motion.Y) + new Vector3(0f, _player.transform.localScale.y, 0f);
        }

        private void ApplyMove(MoveResult move, int historyCount)
        {
            for (int i = 0; i < move.Events.Count; i++)
            {
                SessionEvent e = move.Events[i];
                switch (e.Type)
                {
                    case SessionEventType.EntityGone:
                    case SessionEventType.SwitchPressed:
                    case SessionEventType.DoorOpened:
                        _viewState.Gone.Add(e.EntityId);
                        _roomView.OnEntityGone(e.EntityId);
                        break;
                    case SessionEventType.BlockPushed:
                        _viewState.Blocks[e.EntityId] = e.To;
                        _roomView.MoveBlock(e.EntityId, e.To);
                        break;
                    case SessionEventType.Teleported:
                        ShowRoom(e.To.RoomId);
                        break;
                    case SessionEventType.Cleared:
                        ClearedShown = true;
                        if (ClearedProof == null)
                        {
                            RecordClearedProof(historyCount);
                        }

                        break;
                }
            }

            RefreshHud();
        }

        /// <summary>클리어한 행동까지의 기록에서 왕복 구간을 잘라 증명을 만든다(combat-and-look.md §4.1).</summary>
        private void RecordClearedProof(int historyCount)
        {
            int count = Mathf.Min(historyCount, Session.History.Count);
            if (count < 1)
            {
                return;
            }

            var moves = new List<PlayAction>(count);
            for (int i = 0; i < count; i++)
            {
                moves.Add(Session.History[i]);
            }

            List<PlayAction> compact = ClearProof.Compact(Session.Dungeon, moves);
            if (compact.Count < 1 || compact.Count > ClearProof.MaxMoves)
            {
                return;
            }

            ClearedProof = ClearProof.FromMoves(compact);
        }

        private void ShowRoom(string roomId)
        {
            DungeonData d = Session.Dungeon;
            foreach (RoomData room in d.Rooms)
            {
                if (room.Id == roomId)
                {
                    _roomView.Build(d, room, _viewState);
                    bool here = Session.RoomId == room.Id;
                    _roomView.SetPlayerCell(here ? Motion.CenterCellX : -100, here ? Motion.CenterCellY : -100, true);
                    QuarterViewCamera.Apply(_camera, room.Size.W, room.Size.H);
                    return;
                }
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
                var go = new GameObject("DBV Camera");
                go.transform.SetParent(transform, false);
                _camera = go.AddComponent<Camera>();
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = UiTheme.CameraBackground;
            }

            if (Object.FindFirstObjectByType<Light>() == null)
            {
                var lightGo = new GameObject("DBV Light");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                lightGo.AddComponent<Light>().type = LightType.Directional;
            }
        }

        private void RefreshHud()
        {
            _hudBuilder.Length = 0;
            _hudBuilder.Append(UiText.Format("play.hud.keys", Session.SmallKeys));
            if (Session.HasBossKey)
            {
                _hudBuilder.Append(UiText.Get("play.hud.boss_key"));
            }

            if (Session.HasBomb)
            {
                _hudBuilder.Append(UiText.Get("play.hud.bomb"));
            }

            _hudBuilder.Append(UiText.Format("play.hud.moves", Session.MoveCount));
            if (ClearedShown)
            {
                _hudBuilder.Append('\n').Append(UiText.Get("play.hud.cleared"));
            }
            else
            {
                _hudBuilder.Append('\n').Append(UiText.Get("play.hud.controls"));
            }

            _hud = _hudBuilder.ToString();
        }

        /// <summary>블록 리셋 접촉 안내 문구(현재 언어).</summary>
        public static string InteractPromptText { get { return UiText.Get("play.prompt.reset"); } }

        private void OnGUI()
        {
            // GUI.skin은 OnGUI 안에서만 읽을 수 있어 여기서 한 번 만든다. 글꼴은 언어를 따라간다.
            if (_hudStyle == null)
            {
                _hudStyle = new GUIStyle(GUI.skin.label) { fontSize = UiTheme.FontBody };
            }

            _hudStyle.font = UiFonts.Get();
            if (_hud.Length > 0)
            {
                GUI.Label(new Rect(12f, 10f, 600f, 60f), _hud, _hudStyle);
            }

            if (InteractPromptVisible)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 80f, Screen.height - 60f, 160f, 30f), InteractPromptText, _hudStyle);
            }
        }
    }
}
