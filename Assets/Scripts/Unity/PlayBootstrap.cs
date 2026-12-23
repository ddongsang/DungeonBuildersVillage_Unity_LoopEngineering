using System.Collections.Generic;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DBV.Unity
{
    /// <summary>
    /// 던전 1개를 플레이하는 진입점 (docs/specs/_archive/m4-unity-view.md §4.3, 자유 이동과 전투는 docs/specs/_archive/combat-and-look.md).
    /// 규칙은 전부 DungeonSession/PlayerMotion/CombatSession(Core)이 답하고, 이 클래스는 입력을 틱으로 바꾸고 결과를 화면에 반영만 한다.
    /// </summary>
    public sealed class PlayBootstrap : MonoBehaviour
    {
        [SerializeField] private TextAsset _dungeon;
        [SerializeField] private Camera _camera;

        /// <summary>끄면 FixedUpdate에서 자동으로 틱하지 않는다(테스트가 Tick을 직접 호출).</summary>
        public bool AutoTick = true;

        /// <summary>
        /// 전투를 멈추고 칸 규칙만 따른다(적은 움직이지 않고 보스 목표 칸도 막지 않는다). 퍼즐 흐름만 보는 시험과 시연용. 기본은 꺼짐.
        /// Initialize 전에 정한다.
        /// </summary>
        public bool Peaceful;

        /// <summary>[임시] 전투 난수 시드(보스 공격 고르기). 같은 입력이면 같은 전투가 된다.</summary>
        public const ulong CombatSeed = 20261216;

        private IPlayerInput _input;
        private ViewState _viewState;
        private RoomView _roomView;
        private CombatView _combatView;
        private CombatFeel _feel;
        private FeelPanel _feelPanel;

        /// <summary>맞는 순간의 효과(시험용).</summary>
        public CombatFeel Feel { get { return _feel; } }

        /// <summary>효과 비교용 임시 패널. 에디터와 개발 빌드가 아니면 null.</summary>
        public FeelPanel FeelToggles { get { return _feelPanel; } }
        private Renderer[] _playerRenderers;
        private Light _light;
        private CharacterAnimator _playerAnim;
        private bool _swingStarted;
        private int _lastHp;
        private readonly Dictionary<string, int> _dying = new Dictionary<string, int>();

        /// <summary>[임시] 쓰러진 적을 화면에서 없애기 전에 쓰러지는 동작을 보여 주는 틱 수(0.8초).</summary>
        public const int EnemyFadeTicks = 40;

        /// <summary>플레이어 동작(시험용). 플레이스홀더라 붙지 않았으면 null.</summary>
        public CharacterAnimator PlayerAnimator { get { return _playerAnim; } }
        private readonly HashSet<string> _enemyIds = new HashSet<string>();
        private GameObject _player;
        private string _hud = string.Empty;
        private PlayHud _playHud;
        private readonly StringBuilder _hudBuilder = new StringBuilder();

        public DungeonSession Session { get; private set; }

        public PlayerMotion Motion { get; private set; }

        /// <summary>전투 계층(Peaceful이면 만들기는 하지만 틱하지 않는다).</summary>
        public CombatSession Combat { get; private set; }

        private System.Func<string, int, int, string> _defaultTerrain;
        private static readonly System.Func<string, int, int, string> AllIce = (room, x, y) => "ice";

        public CombatView CombatFx { get { return _combatView; } }

        public RoomView Room { get { return _roomView; } }

        public ViewState View { get { return _viewState; } }

        public GameObject PlayerObject { get { return _player; } }

        public Camera ViewCamera { get { return _camera; } }

        /// <summary>도착 이벤트로 클리어를 화면에 반영했는가.</summary>
        public bool ClearedShown { get; private set; }

        /// <summary>
        /// 처음 클리어한 행동까지의 기록에서 왕복 구간을 잘라낸 증명(에디터의 테스트 플레이가 클리어 증명으로 쓴다).
        /// 클리어 전에는 null, Restart와 사망 후 재시작이 지운다.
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
            Combat = new CombatSession(Session, Motion, new SplitMixRandom(CombatSeed), CombatDataLoader.Load());
            _defaultTerrain = Combat.TerrainOf;
            if (Peaceful)
            {
                Motion.ExtraBlocked = null;
                Motion.BodyBlocked = null; // 전투를 멈추면 적의 몸도 막지 않는다(칸 규칙 흐름만 본다)
            }

            _enemyIds.Clear();
            foreach (CombatEnemy e in Combat.Enemies)
            {
                _enemyIds.Add(e.Id);
            }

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

            if (_combatView == null)
            {
                _combatView = new CombatView(transform);
            }

            if (_feel == null)
            {
                _feel = new CombatFeel(transform);
            }

            if (_feelPanel == null && ViewSetting.CycleAllowed && !Peaceful)
            {
                _feelPanel = new FeelPanel(transform);
            }

            if (_playHud == null)
            {
                _playHud = new PlayHud(transform);
            }

            if (_player == null)
            {
                _player = ArtManifest.Create(ArtManifest.Player, "Player", transform, Vector3.zero);
                _playerRenderers = _player.GetComponentsInChildren<Renderer>(true);
                _playerAnim = CharacterAnimator.Attach(_player);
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
            // 시점 비교용 순환 키(docs/specs/_archive/viewpoint.md §4.1): 에디터와 개발 빌드에서만 [임시].
            if (ViewSetting.CycleAllowed && Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                ViewSetting.Cycle();
            }

            Pump(Time.deltaTime);
        }

        private int _cameraRoomW;
        private int _cameraRoomH;
        private Vector3 _cameraFocus;

        /// <summary>카메라를 지금 방과 플레이어에 맞춘다. snap이면 바로 옮기고, 아니면 dt만큼 부드럽게 따라간다.</summary>
        private void UpdateCamera(float dt, bool snap)
        {
            if (_camera == null || _cameraRoomW <= 0)
            {
                return;
            }

            Vector3 player = _player != null && Session.RoomId == _roomView.RoomId
                ? UnitsToWorld(Motion.X, Motion.Y)
                : new Vector3((_cameraRoomW - 1) * 0.5f, 0f, -(_cameraRoomH - 1) * 0.5f);
            Vector3 target = QuarterViewCamera.PlayFocus(_cameraRoomW, _cameraRoomH, player);
            float t = snap ? 1f : 1f - Mathf.Exp(-QuarterViewCamera.FollowSharpness * Mathf.Max(0f, dt));
            _cameraFocus = Vector3.Lerp(_cameraFocus, target, t);
            QuarterViewCamera.Apply(_camera, QuarterViewCamera.PlayFrame(_cameraFocus, _camera.aspect));
            _camera.farClipPlane = 100f;
        }

        /// <summary>
        /// 프레임마다 하는 화면 갱신: 플레이어 위치, 카메라, 전투 표시. 테스트는 dt를 직접 주고 부른다.
        /// </summary>
        public void Pump(float dt)
        {
            UpdatePlayerTransform();
            if (Session == null || _roomView == null)
            {
                return;
            }

            float time = _feel.HitStopTicks > 0 ? 0f : dt; // 히트 스톱 중에는 동작도 멈춘다
            UpdateCamera(dt, false);
            if (!Peaceful)
            {
                _combatView.Sync(_roomView, Combat, time);
            }

            UpdatePlayerLook(time);
            if (!Peaceful)
            {
                IReadOnlyList<CombatEnemy> enemies = Combat.Enemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    CombatEnemy e = enemies[i];
                    if (e.RoomId == _roomView.RoomId)
                    {
                        _feel.SetBodySignal(_roomView.EntityObject(e.Id), e.Alive && e.State == EnemyState.Telegraph);
                    }
                }
            }

            _feel.Advance(dt);
            ApplyShake();
            if (_playHud != null)
            {
                _playHud.SetPrompt(InteractPromptVisible ? InteractPromptText : null);
            }
        }

        /// <summary>흔들림은 따라가기 결과에만 더한다(초점 _cameraFocus에는 섞지 않는다).</summary>
        private void ApplyShake()
        {
            Vector2 shake = _feel.ShakeOffset;
            if (_camera != null && shake != Vector2.zero)
            {
                Transform t = _camera.transform;
                t.position += t.right * shake.x + t.up * shake.y;
            }
        }

        /// <summary>전투 이벤트의 맞는 순간 효과를 낸다(시험은 이벤트를 만들어 직접 부른다).</summary>
        public void ApplyFeel(IReadOnlyList<CombatEvent> events)
        {
            if (!Peaceful)
            {
                _feel.Handle(events, Combat, _roomView, _player);
            }
        }

        /// <summary>플레이어의 방향과 무적 깜빡임(코드 효과, docs/specs/_archive/combat-and-look.md §4.5).</summary>
        private void UpdatePlayerLook(float dt)
        {
            if (_player == null || Motion == null)
            {
                return;
            }

            int fx = Combat != null && Combat.Swinging ? Combat.SwingFaceX : Motion.FacingX;
            int fy = Combat != null && Combat.Swinging ? Combat.SwingFaceY : Motion.FacingY;
            bool dead = Combat != null && !Peaceful && Combat.PlayerDead;
            // 동작이 없으면(플레이스홀더) 쓰러짐은 옆으로 눕히는 코드 효과로 대신한다.
            float roll = dead && _playerAnim == null ? 80f : 0f;
            _player.transform.localRotation = Quaternion.Euler(0f, CombatView.YawOf(fx, fy), roll);
            if (_playerAnim != null)
            {
                if (dead)
                {
                    _playerAnim.Request(CharacterAnimator.Pose.Death);
                }
                else
                {
                    if (_swingStarted)
                    {
                        _playerAnim.Request(CharacterAnimator.Pose.Attack, true);
                    }

                    if (Combat != null && Combat.PlayerHp < _lastHp)
                    {
                        _playerAnim.Request(CharacterAnimator.Pose.Hit, true);
                    }

                    if (_playerAnim.OneShotDone)
                    {
                        _playerAnim.Request(Motion.Walking ? CharacterAnimator.Pose.Walk : CharacterAnimator.Pose.Idle);
                    }
                }

                _playerAnim.Advance(dt);
            }

            _swingStarted = false;
            _lastHp = Combat != null ? Combat.PlayerHp : 0;
            bool visible = Combat == null || Peaceful || !Combat.Invulnerable || !FeelSetting.Get(_feel.LastHurt, FeelEffect.Blink)
                || (Combat.InvulnerableTicksLeft / 4) % 2 == 0;
            if (Combat != null && Combat.PlayerDead)
            {
                visible = true;
            }

            for (int i = 0; i < _playerRenderers.Length; i++)
            {
                if (_playerRenderers[i] != null && _playerRenderers[i].enabled != visible)
                {
                    _playerRenderers[i].enabled = visible;
                }
            }
        }

        /// <summary>플레이어가 보이는가(무적 깜빡임, 시험용).</summary>
        public bool PlayerVisible { get { return _playerRenderers == null || _playerRenderers.Length == 0 || _playerRenderers[0].enabled; } }

        /// <summary>F 안내를 보일 때인가: block_reset과 접촉 중이고(블록을 따라 들어가는 중이 아님) 아직 클리어 전이다.</summary>
        public bool InteractPromptVisible
        {
            get { return Session != null && !Motion.IsFollowing && !ClearedShown && !(Combat != null && Combat.PlayerDead) && Session.CanInteract; }
        }

        /// <summary>
        /// 상호작용(F)을 한다. 이동 중이거나 규칙이 거부하면(접촉 중이 아님, 바뀔 것이 없음, 옮길 빈 칸이 없음) 아무 일도 없다.
        /// 규칙은 Core가 답하고 이 메서드는 이벤트를 화면에 반영만 한다: 돌아간 블록을 옮기고 플레이어 위치를 맞춘다.
        /// </summary>
        public bool Interact()
        {
            if (Session == null || Motion.IsFollowing || (Combat != null && Combat.PlayerDead))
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

            if (_feel.ConsumeHitStop())
            {
                return; // 눌린 입력은 Consume하지 않아 다음 틱까지 남는다.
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
            _feel.StopsAllowed = true;
            Tick(x, y, _input.ConsumeAttack());
            _feel.StopsAllowed = false;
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

        /// <summary>주어진 이동 입력(그리드 축마다 -1/0/1)으로 공격 없이 한 틱.</summary>
        public void Tick(int inputX, int inputY)
        {
            Tick(inputX, inputY, false);
        }

        /// <summary>주어진 입력으로 한 틱 진행한다(시험과 Tick()이 함께 쓴다). 전투가 이동을 함께 돌린다.</summary>
        public void Tick(int inputX, int inputY, bool attack)
        {
            if (Session == null)
            {
                return;
            }

            if (_roomView != null)
            {
                _roomView.StepSlides();
            }

            int historyBefore = Session.History.Count;
            if (Peaceful)
            {
                ApplyMotionEvents(Motion.Tick(inputX, inputY), historyBefore);
                return;
            }

            Combat.TerrainOf = FeelSetting.IceGround ? AllIce : _defaultTerrain; // 임시 지면 토글(docs/specs/_archive/m6-7-knockback-slide.md §4.5)
            Combat.EnemyKnockback = FeelSetting.Get(FeelSituation.HitNormal, FeelEffect.Knockback);
            Combat.PlayerKnockbackFromEnemy = FeelSetting.Get(FeelSituation.HurtByNormal, FeelEffect.Knockback);
            Combat.PlayerKnockbackFromBossSlash = FeelSetting.Get(FeelSituation.HurtByBossSlash, FeelEffect.Knockback);
            Combat.PlayerKnockbackFromBossSlam = FeelSetting.Get(FeelSituation.HurtByBossSlam, FeelEffect.Knockback);
            List<CombatEvent> combat = Combat.Tick(inputX, inputY, attack);
            for (int i = 0; i < combat.Count; i++)
            {
                if (combat[i].Type == CombatEventType.Restarted)
                {
                    ResetView();
                    return;
                }
            }

            for (int i = 0; i < combat.Count; i++)
            {
                if (combat[i].Type == CombatEventType.Swing)
                {
                    _swingStarted = true;
                }
            }

            ApplyMotionEvents(Motion.Events, historyBefore);
            ApplyFeel(combat); // 방이 바뀌었다면 화면을 새로 그린 뒤에
            // 처치된 적은 전투 상태를 기준으로 화면에서 뺀다(이벤트가 아니라 상태와 맞춘다). 쓰러지는 동작을 EnemyFadeTicks 동안 보여 준 뒤 없앤다.
            IReadOnlyList<CombatEnemy> enemies = Combat.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                CombatEnemy e = enemies[i];
                if (e.Alive || _viewState.Gone.Contains(e.Id))
                {
                    continue;
                }

                int left;
                if (!_dying.TryGetValue(e.Id, out left))
                {
                    left = EnemyFadeTicks;
                }

                left--;
                if (left > 0)
                {
                    _dying[e.Id] = left;
                    if (left <= FeelTuning.SinkTicks)
                    {
                        _feel.Sink(_roomView.EntityObject(e.Id), (float)left / FeelTuning.SinkTicks);
                    }
                }
                else
                {
                    _dying.Remove(e.Id);
                    _viewState.Gone.Add(e.Id);
                    _roomView.OnEntityGone(e.Id);
                }
            }

            if (combat.Count > 0)
            {
                RefreshHud();
            }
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

            Combat.Restart();
            ResetView();
        }

        /// <summary>던전을 처음부터 다시 그린다(재시작과 사망 후 재시작).</summary>
        private void ResetView()
        {
            _dying.Clear();
            _viewState.ResetFrom(Session);
            _lastHp = Combat != null ? Combat.PlayerHp : 0;
            if (_playerAnim != null)
            {
                _playerAnim.Request(CharacterAnimator.Pose.Idle, true);
            }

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
                        if (_enemyIds.Contains(e.EntityId))
                        {
                            break; // 적의 생사는 전투 계층이 가진다(docs/specs/_archive/combat-and-look.md §4.3): 칸 규칙의 처치는 화면에서 무시한다.
                        }

                        _viewState.Gone.Add(e.EntityId);
                        _roomView.OnEntityGone(e.EntityId);
                        break;
                    case SessionEventType.SwitchPressed:
                    case SessionEventType.DoorOpened:
                        _viewState.Gone.Add(e.EntityId);
                        _roomView.OnEntityGone(e.EntityId);
                        break;
                    case SessionEventType.BlockPushed:
                        _viewState.Blocks[e.EntityId] = e.To;
                        _roomView.MoveBlock(e.EntityId, e.To, true); // 밀린 블록은 화면에서 미끄러진다(규칙상은 이미 도착 칸)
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

        /// <summary>클리어한 행동까지의 기록에서 왕복 구간을 잘라 증명을 만든다(docs/specs/_archive/combat-and-look.md §4.1).</summary>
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
            if (_feel != null)
            {
                _feel.Clear(); // 다시 그리기 전에 바꾼 값을 되돌린다
            }

            // 쓰러지는 중이던 적은 방을 떠나면 바로 없앤 것으로 친다(새로 그릴 방에 다시 나타나지 않게).
            foreach (string id in _dying.Keys)
            {
                _viewState.Gone.Add(id);
            }

            _dying.Clear();
            DungeonData d = Session.Dungeon;
            foreach (RoomData room in d.Rooms)
            {
                if (room.Id == roomId)
                {
                    _roomView.Build(d, room, _viewState);
                    _combatView.Rebuild(room.Id);
                    _cameraRoomW = room.Size.W;
                    _cameraRoomH = room.Size.H;
                    UpdateCamera(0f, true);
                    ApplyThemeLight(room.Theme);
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

            _light = Object.FindFirstObjectByType<Light>();
            if (_light == null)
            {
                var lightGo = new GameObject("DBV Light");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                _light = lightGo.AddComponent<Light>();
                _light.type = LightType.Directional;
            }

            // 방향광 그림자(docs/specs/_archive/combat-and-look.md §4.5, 코드로 설정. 파이프라인 에셋은 그림자를 이미 지원한다).
            _light.shadows = LightShadows.Soft;
            _light.shadowStrength = ShadowStrength;

            EnsurePostProcess();
        }

        /// <summary>[임시] 방향광 그림자 진하기.</summary>
        public const float ShadowStrength = 0.75f;

        /// <summary>[임시] 색 보정 대비(-100..100).</summary>
        public const float GradeContrast = 12f;

        /// <summary>[임시] 색 보정 채도(-100..100).</summary>
        public const float GradeSaturation = 10f;

        /// <summary>[임시] 색 보정 노출(EV).</summary>
        public const float GradeExposure = 0.1f;

        private UnityEngine.Rendering.Volume _volume;
        private UnityEngine.Rendering.VolumeProfile _volumeProfile;

        /// <summary>색 보정 볼륨(시험용).</summary>
        public UnityEngine.Rendering.Volume GradeVolume { get { return _volume; } }

        /// <summary>카메라가 FXAA와 후처리를 쓰는지(시험용, 시험 어셈블리에 URP 참조를 두지 않으려고).</summary>
        public bool CameraUsesFxaa
        {
            get
            {
                if (_camera == null)
                {
                    return false;
                }

                var data = _camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                return data != null
                    && data.antialiasing == UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing
                    && data.renderPostProcessing;
            }
        }

        /// <summary>전역 색 보정 볼륨이 켜져 있고 대비·채도가 걸렸는지(시험용).</summary>
        public bool ColorGradeActive
        {
            get
            {
                if (_volume == null || !_volume.isGlobal || _volume.sharedProfile == null)
                {
                    return false;
                }

                UnityEngine.Rendering.Universal.ColorAdjustments grade;
                return _volume.sharedProfile.TryGet(out grade)
                    && grade.active
                    && grade.contrast.overrideState && grade.contrast.value == GradeContrast
                    && grade.saturation.overrideState && grade.saturation.value == GradeSaturation;
            }
        }

        /// <summary>
        /// 카메라 FXAA와 색 보정(docs/specs/_archive/combat-and-look.md §4.5). 파이프라인 에셋은 건드리지 않고
        /// 카메라 추가 데이터와 실행 중에 만든 전역 볼륨으로만 설정한다.
        /// </summary>
        private void EnsurePostProcess()
        {
            if (_camera != null)
            {
                var data = _camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data == null)
                {
                    data = _camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                }

                data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
                data.renderPostProcessing = true;
            }

            if (_volume != null)
            {
                return;
            }

            _volumeProfile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            _volumeProfile.name = "DBV Grade";
            var grade = _volumeProfile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            grade.contrast.Override(GradeContrast);
            grade.saturation.Override(GradeSaturation);
            grade.postExposure.Override(GradeExposure);

            var volumeGo = new GameObject("DBV Grade Volume");
            volumeGo.transform.SetParent(transform, false);
            _volume = volumeGo.AddComponent<UnityEngine.Rendering.Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _volume.sharedProfile = _volumeProfile;
        }

        private void OnDestroy()
        {
            if (_volumeProfile != null)
            {
                Destroy(_volumeProfile);
                _volumeProfile = null;
            }
        }

        /// <summary>방향광(시험용).</summary>
        public Light SunLight { get { return _light; } }

        /// <summary>방 컨셉의 주변광, 배경색, 방향광 색(docs/specs/_archive/combat-and-look.md §4.4). 방을 새로 그릴 때 한 번.</summary>
        private void ApplyThemeLight(string theme)
        {
            ArtManifest.ThemeLook look = ArtManifest.LookFor(theme);
            if (_camera != null)
            {
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = look.Background;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = look.Ambient;
            if (_light != null)
            {
                _light.color = look.LightColor;
                _light.intensity = look.LightIntensity;
            }

            AppliedTheme = RoomTheme.Resolve(theme);
        }

        /// <summary>마지막으로 빛을 맞춘 방 컨셉(시험용).</summary>
        public string AppliedTheme { get; private set; }

        private void RefreshHud()
        {
            // 상태 줄: 열쇠, 보스 열쇠, 폭탄, 이동 수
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
            string status = _hudBuilder.ToString();

            bool showHp = !Peaceful && Combat != null;
            string hpLabel = showHp ? UiText.Format("play.hud.hp", Combat.PlayerHp, Combat.PlayerMaxHp) : string.Empty;
            bool dead = Combat != null && Combat.PlayerDead;
            string overlay = dead ? UiText.Get("play.hud.dead") : (ClearedShown ? UiText.Get("play.hud.cleared") : null);
            string controls = UiText.Get("play.hud.controls");

            // 시험과 기록용 한 줄 요약(HudText): 체력, 상태, 그리고 사망/클리어 문구 또는 조작 안내.
            _hudBuilder.Length = 0;
            if (showHp)
            {
                _hudBuilder.Append(hpLabel).Append(' ', 3);
            }

            _hudBuilder.Append(status).Append('\n').Append(overlay ?? controls);
            _hud = _hudBuilder.ToString();

            if (_playHud != null)
            {
                _playHud.Set(showHp ? Combat.PlayerHp : -1, showHp ? Combat.PlayerMaxHp : 0, hpLabel, status, controls, overlay, dead);
            }
        }

        /// <summary>블록 리셋 접촉 안내 문구(현재 언어).</summary>
        public static string InteractPromptText { get { return UiText.Get("play.prompt.reset"); } }

        /// <summary>uGUI 플레이 HUD(시험용).</summary>
        public PlayHud Hud { get { return _playHud; } }
    }
}
