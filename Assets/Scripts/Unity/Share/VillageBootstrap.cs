using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Village;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity
{
    /// <summary>
    /// 마을 씬 진입점 (docs/specs/_archive/m6-2-share-ui.md §4.3, §4.6, docs/specs/_archive/village-3d.md, docs/specs/_archive/village-terrain.md). 버튼 두 개(Build Dungeon, Imported Dungeons)와 상태 문구,
    /// 3D 마을 뷰(VillageView, 보기만)와 경제 HUD(VillageHud, docs/specs/_archive/village-economy.md)를 갖고 가져온 던전 팝업을 연다. 규칙은 ShareImportActions/SceneFlow/VillageModel이 갖고
    /// 이 클래스는 화면과 입력만 맡는다. 경제 상태는 VillageGame이 읽고 저장한다.
    /// 씬에는 이 컴포넌트를 붙인 빈 오브젝트 하나(_autoStart 켬)만 있으면 된다.
    /// </summary>
    public sealed class VillageBootstrap : MonoBehaviour
    {
        [SerializeField] private bool _autoStart = true;

        /// <summary>끄면 uGUI를 만들지 않는다.</summary>
        public bool BuildUi = true;

        /// <summary>끄면 3D 마을을 만들지 않고 카메라도 건드리지 않는다.</summary>
        public bool BuildWorld = true;

        private VillageView _view;
        private VillageFloaters _floaters;
        private float _framedAspect;

        /// <summary>떠오르는 결과 글자(docs/specs/_archive/village-feedback.md §4.4). BuildWorld가 꺼져 있으면 null.</summary>
        public VillageFloaters Floaters
        {
            get { return _floaters; }
        }

        /// <summary>마을 3D 뷰. BuildWorld가 꺼져 있으면 null.</summary>
        public VillageView View
        {
            get { return _view; }
        }

        /// <summary>마을을 비추는 카메라.</summary>
        public Camera WorldCamera { get; private set; }

        /// <summary>미수령 표시를 다시 계산하는 간격(초) [임시].</summary>
        public const float EconomyRefreshSeconds = 0.5f;

        /// <summary>마을 화면이 열려 있는 동안 던전을 정산하는 간격(초) [임시].</summary>
        public const float DungeonSettleSeconds = 60f;

        /// <summary>개발용 시간 건너뛰기 버튼의 시간 단위(Unity Editor에서만, docs/specs/_archive/village-economy.md §4.7) [임시].</summary>
        public static readonly int[] TimeSkipHours = { 1, 8 };

        private OffsetClock _offsetClock;
        private Button[] _skipButtons;

        private VillageGame _game;
        private VillageHud _hud;
        private float _nextEconomyRefresh;
        private float _nextDungeonSettle;

        /// <summary>마을 경제(원장, 마을 모델, 저장소). Initialize 전에는 null.</summary>
        public VillageGame Game
        {
            get { return _game; }
        }

        /// <summary>경제 HUD. BuildUi가 꺼져 있으면 null.</summary>
        public VillageHud Hud
        {
            get { return _hud; }
        }

        private IDungeonStorage _storage;
        private IShareFiles _files;
        private ThreadPoolJobRunner _pool;
        private ShareJobs _jobs;
        private SceneFlow _flow;
        private ShareImportActions _actions;
        private readonly ImportedCatalog _catalog = new ImportedCatalog();
        private SharePopup _popup;
        private ConfirmDialog _dialog;
        private Text _statusText;
        private Button _buildButton;
        private Button _importedButton;
        private Button _languageButton;
        private Button _mineButton;
        private MyDungeonsPopup _minePopup;
        private int _shownDormant;

        /// <summary>지난 갱신 때의 건설 상태(BuildingType 순). Building → Ready로 바뀐 것만 알린다.</summary>
        private readonly BuildPhase[] _lastPhases = new BuildPhase[2];
        private Transform _canvasRoot;
        private bool _lastBusy;
        private bool _initialized;

        public ImportedCatalog Catalog
        {
            get { return _catalog; }
        }

        public SharePopup Popup
        {
            get { return _popup; }
        }

        public ConfirmDialog Dialog
        {
            get { return _dialog; }
        }

        public string Message { get; private set; }

        /// <summary>마을에 들어올 때 받은 알림(탐험 결과 등)을 화면 위쪽에 크게 보여 주는 시간(초).</summary>
        public const float BannerSeconds = 5f;

        /// <summary>떠오르는 글자가 시작하는 높이(건물 바닥 기준, 미수령 아이콘 위) [임시].</summary>
        private const float FloaterStartHeight = 8.6f;

        /// <summary>지금 배너에 떠 있는 문구. 시간이 지나면 빈 문자열.</summary>
        public string BannerText { get; private set; } = string.Empty;

        private Text _bannerLabel;
        private float _bannerUntil;

        public MyDungeonsPopup MinePopup
        {
            get { return _minePopup; }
        }

        public bool MineOpen { get; private set; }

        public int Tab { get; private set; }

        public bool PopupOpen { get; private set; }

        public bool Busy
        {
            get { return _jobs != null && _jobs.Busy; }
        }

        public bool DialogOpen
        {
            get { return _dialog != null && _dialog.IsOpen; }
        }

        private void Start()
        {
            if (_autoStart && !_initialized)
            {
                Initialize();
            }
        }

        /// <summary>실제 저장소, 클립보드, 공유 폴더, 스레드 풀, 씬 로더로 시작한다.</summary>
        public void Initialize()
        {
            UiLanguageSetting.LoadIntoUiText();
            Initialize(FileDungeonStorage.CreateDefault(), new SystemClipboard(), FileShareFiles.CreateDefault(), new ThreadPoolJobRunner(),
                new UnitySceneLoader(), DebugClock.Create(), FileVillageStore.CreateDefault());
        }

        /// <summary>
        /// 경계를 주입해서 시작한다(테스트는 가짜를 넣는다). 다시 부르면 처음 상태로 돌아간다.
        /// 마을 저장소를 주지 않으면 메모리 저장소를 쓴다(시험이 실제 저장 파일을 건드리지 않도록).
        /// </summary>
        public void Initialize(IDungeonStorage storage, IClipboard clipboard, IShareFiles files, IJobRunner runner, ISceneLoader loader, IClock clock,
            IVillageStore villageStore = null, BuildTimeTable buildTimes = null)
        {
            _game = VillageGame.Load(villageStore ?? new MemoryVillageStore(), clock, storage, buildTimes);
            _offsetClock = clock as OffsetClock;
            if (_jobs != null)
            {
                _jobs.Cancel();
            }

            _storage = storage;
            _files = files;
            _pool = runner as ThreadPoolJobRunner;
            _jobs = new ShareJobs(runner);
            _flow = new SceneFlow(loader);
            _actions = new ShareImportActions(storage, clock, clipboard, files, _jobs, _catalog, _flow);
            Tab = SharePopup.TabImported;
            PopupOpen = false;
            MineOpen = false;
            _lastBusy = false;
            CloseBuildingMenu();
            _catalog.Refresh(_storage);

            EnsureCamera();
            if (BuildWorld)
            {
                BuildVillage();
            }

            if (BuildUi && _popup == null)
            {
                BuildCanvas();
            }

            ShowTimeSkip();

            _initialized = true;
            string notice = JoinNotice(SceneArgs.TakeNotice(), LoadNotice(_game));
            _shownDormant = _game.DormantCount();
            if (_shownDormant > 0)
            {
                notice = JoinNotice(notice, DormantNotice(_shownDormant));
            }

            Message = notice ?? string.Empty;
            BannerText = notice ?? string.Empty;
            _bannerUntil = Time.unscaledTime + BannerSeconds;
            _nextEconomyRefresh = Time.unscaledTime + EconomyRefreshSeconds;
            _nextDungeonSettle = Time.unscaledTime + DungeonSettleSeconds;
            // 읽었을 때 이미 완료 대기인 건물은 알리지 않고 아이콘만 보인다.
            _lastPhases[(int)BuildingType.LumberYard] = _game.Model.Phase(BuildingType.LumberYard);
            _lastPhases[(int)BuildingType.Quarry] = _game.Model.Phase(BuildingType.Quarry);
            RefreshEconomy();
            RefreshUi();
        }

        /// <summary>저장 파일을 읽은 결과 중 사람에게 알릴 것(손상 복구, 저장 꺼짐). 없으면 null.</summary>
        private static string LoadNotice(VillageGame game)
        {
            switch (game.Outcome)
            {
                case VillageLoadOutcome.Recovered: return UiText.Format("village.save.recovered", game.AsideName);
                case VillageLoadOutcome.SaveDisabled: return UiText.Get("village.save.disabled");
                default: return game.LastSaveFailed ? UiText.Get("village.save.failed") : null;
            }
        }

        private static string JoinNotice(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return string.IsNullOrEmpty(b) ? null : b;
            return string.IsNullOrEmpty(b) ? a : a + "\n" + b;
        }

        private static string DormantNotice(int count)
        {
            return UiText.Format("village.dormant", count);
        }

        /// <summary>휴면 던전 수가 바뀌면 버튼 문구를 갱신하고, 늘었으면 배너로 알린다.</summary>
        private void CheckDormant()
        {
            int count = _game.DormantCount();
            if (count == _shownDormant)
            {
                return;
            }

            if (count > _shownDormant)
            {
                BannerText = DormantNotice(count);
                _bannerUntil = Time.unscaledTime + BannerSeconds;
            }

            _shownDormant = count;
            RefreshUi();
        }

        private string MineButtonText()
        {
            return _shownDormant > 0 ? UiText.Format("village.mine.dormant", _shownDormant) : UiText.Get("village.mine");
        }

        private void OnDestroy()
        {
            if (_jobs != null)
            {
                _jobs.Cancel();
            }
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (_pool != null)
            {
                _pool.Pump();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleEscape();
            }

            PollWorldClick();

            if (BannerText.Length > 0 && Time.unscaledTime >= _bannerUntil)
            {
                BannerText = string.Empty;
                RefreshUi();
            }

            if (_view != null && WorldCamera != null && !Mathf.Approximately(WorldCamera.aspect, _framedAspect))
            {
                FrameCamera();
            }

            if (_view != null)
            {
                UpdateBuildMarkers();
                _view.Tick(Time.unscaledTime);
                _floaters.Tick(Time.unscaledTime);
                _view.HideMarkersOf(_hud != null ? _hud.MenuType : null);
                PlaceBuildingMenu();
            }

            if (Time.unscaledTime >= _nextDungeonSettle)
            {
                _nextDungeonSettle = Time.unscaledTime + DungeonSettleSeconds;
                SettleDungeons();
            }

            if (Time.unscaledTime >= _nextEconomyRefresh)
            {
                _nextEconomyRefresh = Time.unscaledTime + EconomyRefreshSeconds;
                RefreshEconomy();
            }

            if (Busy != _lastBusy)
            {
                _lastBusy = Busy;
                RefreshUi();
            }
        }

        // ---- 경제 (docs/specs/_archive/village-economy.md §4.5) ----

        /// <summary>쌓인 생산을 수령한다. 받은 것이 없으면 아무 일도 없다.</summary>
        public void Collect()
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            CoreResources got = _game.Collect();
            if (!got.IsZero)
            {
                Report(_game.LastSaveFailed ? UiText.Get("village.save.failed") : UiText.Format("village.collected", got.Wood, got.Stone));
                PopGain(BuildingType.LumberYard, got.Wood);
                PopGain(BuildingType.Quarry, got.Stone);
                PopSaveFailure();
            }

            RefreshEconomy();
        }

        /// <summary>건물 건설이나 업그레이드를 시작한다(Core가 먼저 수령한다). 시작할 수 없으면 아무 일도 없다.</summary>
        public void StartBuild(BuildingType type)
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            if (_game.TryStartBuild(type))
            {
                string started = UiText.Format("village.build.started", VillageHud.BuildingName(type),
                    VillageHud.TimeText(_game.Model.BuildRemaining(type)));
                Report(_game.LastSaveFailed ? UiText.Get("village.save.failed") : started);
                PopSaveFailure();
            }

            RefreshEconomy();
        }

        /// <summary>완료 대기인 건물을 완료한다: 전체 수령 뒤 레벨이 오른다(docs/specs/_archive/village-build-time.md §4.6). 완료 대기가 아니면 아무 일도 없다.</summary>
        public void CompleteBuild(BuildingType type)
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            CoreResources got;
            if (_game.CompleteBuild(type, out got))
            {
                int level = _game.Model.Level(type);
                string name = VillageHud.BuildingName(type);
                string done = level == 1 ? UiText.Format("village.built", name) : UiText.Format("village.upgraded", name, level);
                Report(_game.LastSaveFailed ? UiText.Get("village.save.failed") : done);
                PopGain(BuildingType.LumberYard, got.Wood);
                PopGain(BuildingType.Quarry, got.Stone);
                Pop(type, done, UiTheme.FloaterGain, 1f);
                PopSaveFailure();
            }

            RefreshEconomy();
        }

        /// <summary>HUD 건물 줄 버튼: 완료 대기면 완료, 아니면 건설 시작.</summary>
        private void OnRowButton(BuildingType type)
        {
            if (_game != null && _game.Model.Phase(type) == BuildPhase.Ready)
            {
                CompleteBuild(type);
            }
            else
            {
                StartBuild(type);
            }
        }

        /// <summary>정산할 시간이 찬 던전이 있으면 정산하고 경제 표시를 갱신한다.</summary>
        public void SettleDungeons()
        {
            if (!_initialized || !_game.SettleDungeons())
            {
                return;
            }

            PopSaveFailure();
            RefreshEconomy();
        }

        // ---- 떠오르는 글자 (docs/specs/_archive/village-feedback.md §4.4) ----

        private Vector3 PopOrigin(BuildingType type)
        {
            return _view.BuildingCenter(type) + new Vector3(0f, FloaterStartHeight, 0f);
        }

        private void Pop(BuildingType type, string text, Color color, float lifeScale)
        {
            if (_floaters != null)
            {
                _floaters.Spawn(PopOrigin(type), text, color, Time.unscaledTime, lifeScale);
            }
        }

        private void PopGain(BuildingType type, long amount)
        {
            if (amount > 0)
            {
                Pop(type, UiText.Format("village.pending.icon", amount), UiTheme.FloaterGain, 1f);
            }
        }

        /// <summary>마을 파일 쓰기가 실패했으면 두 건물 사이 위에 경고를 오래 띄운다.</summary>
        private void PopSaveFailure()
        {
            if (_floaters == null || !_game.LastSaveFailed)
            {
                return;
            }

            Vector3 mid = (PopOrigin(BuildingType.LumberYard) + PopOrigin(BuildingType.Quarry)) * 0.5f;
            _floaters.Spawn(mid, UiText.Get("village.save.failed"), UiTheme.FloaterWarn, Time.unscaledTime, 2f);
        }

        // ---- 건물 눌러 동작 (docs/specs/_archive/village-feedback.md §4.3) ----

        /// <summary>
        /// 화면 좌표를 눌렀을 때의 동작(docs/specs/m6-8-ui-skin.md §4.6). 완료 아이콘이나 완료 대기 건물은 바로 완료,
        /// 미수령 아이콘은 바로 전체 수령, 지어진 건물은 전체 수령 + 메뉴 열기, 빈 터는 메뉴만 연다.
        /// 누르는 것만으로는 자원을 쓰지 않는다. 건물이나 아이콘을 눌렀으면 true, 그 밖은 메뉴를 닫고 false.
        /// </summary>
        public bool ClickWorld(Vector2 screenPosition)
        {
            if (!_initialized || DialogOpen || _view == null || WorldCamera == null)
            {
                return false;
            }

            Ray ray = WorldCamera.ScreenPointToRay(screenPosition);
            BuildingType type;
            bool readyIcon;
            if (_view.PickIcon(ray, out type, out readyIcon))
            {
                CloseBuildingMenu();
                if (readyIcon)
                {
                    CompleteBuild(type);
                }
                else
                {
                    Collect();
                }

                return true;
            }

            if (!_view.PickBuilding(ray, out type))
            {
                CloseBuildingMenu();
                return false;
            }

            BuildPhase phase = _game.Model.Phase(type);
            if (phase == BuildPhase.Ready)
            {
                CloseBuildingMenu();
                CompleteBuild(type);
                return true;
            }

            // 남은 시간은 처음 짓는 터에서만 알린다. 지어진 건물은 수령 문구를 남기고, 남은 시간은 메뉴 이름표가 보여 준다.
            // 지어진 건물은 누르는 것으로 수령까지 끝낸다. 자원을 쓰는 건설과 업그레이드는 메뉴의 버튼을 눌러야 한다.
            if (_game.Model.Level(type) > 0)
            {
                Collect();
            }
            else if (phase == BuildPhase.Building)
            {
                Report(UiText.Format("village.build.remaining", VillageHud.TimeText(_game.Model.BuildRemaining(type))));
            }

            OpenBuildingMenu(type);
            return true;
        }

        private void OpenBuildingMenu(BuildingType type)
        {
            if (_hud == null || PopupOpen || MineOpen)
            {
                return;
            }

            _hud.OpenMenu(type);
            _view.HideMarkersOf(type);
            PlaceBuildingMenu();
        }

        private void CloseBuildingMenu()
        {
            if (_hud != null)
            {
                _hud.CloseMenu();
            }

            if (_view != null)
            {
                _view.HideMarkersOf(null);
            }
        }

        private void PlaceBuildingMenu()
        {
            if (_hud == null || !_hud.MenuType.HasValue || _view == null || WorldCamera == null)
            {
                return;
            }

            BuildingType type = _hud.MenuType.Value;
            Vector3 center = _view.BuildingCenter(type);
            _hud.PlaceMenu(WorldCamera.WorldToScreenPoint(center + Vector3.up * _view.BuildingPickHeight(type)),
                WorldCamera.WorldToScreenPoint(center));
        }

        private void PollWorldClick()
        {
            Vector2 position;
            Mouse mouse = Mouse.current;
            Touchscreen touch = Touchscreen.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                position = mouse.position.ReadValue();
            }
            else if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                position = touch.primaryTouch.position.ReadValue();
            }
            else
            {
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            ClickWorld(position);
        }

        // ---- 개발용 시간 건너뛰기 (docs/specs/_archive/village-economy.md §4.7) ----

        /// <summary>시간 건너뛰기 버튼이 보이는가(Unity Editor이고 시계가 OffsetClock일 때만).</summary>
        public bool HasTimeSkip
        {
            get { return _skipButtons != null && _offsetClock != null && _skipButtons[0].gameObject.activeSelf; }
        }

        /// <summary>시계를 hours만큼 앞으로 보내고 경제 표시를 바로 갱신한다. OffsetClock이 아니면 아무 일도 없다.</summary>
        public void SkipTime(int hours)
        {
            if (!_initialized || _offsetClock == null || DialogOpen || hours <= 0)
            {
                return;
            }

            _offsetClock.Skip(System.TimeSpan.FromHours(hours));
            Report(UiText.Format("village.debug.skipped", hours, (int)_offsetClock.Offset.TotalHours));
            SettleDungeons();
            RefreshEconomy();
        }

        private void BuildTimeSkip(Transform parent, Font font)
        {
#if UNITY_EDITOR
            _skipButtons = new Button[TimeSkipHours.Length];
            for (int i = 0; i < TimeSkipHours.Length; i++)
            {
                int hours = TimeSkipHours[i];
                _skipButtons[i] = UiKit.Button("TimeSkip" + hours, parent, font, UiText.Format("village.debug.skip", hours),
                    UiTheme.VillageDebugButton, UiTheme.Button, () => SkipTime(hours));
                PlaceTopLeft((RectTransform)_skipButtons[i].transform, 16f + i * (UiTheme.VillageDebugButton.x + 8f), -60f);
            }
#endif
        }

        private void ShowTimeSkip()
        {
            if (_skipButtons == null)
            {
                return;
            }

            foreach (Button b in _skipButtons)
            {
                b.gameObject.SetActive(_offsetClock != null);
            }
        }

        /// <summary>자원, 미수령, 건물 줄, 건물 외형을 다시 그린다(0.5초마다, 동작 직후, 시험에서 시간을 흘린 뒤).</summary>
        public void RefreshEconomy()
        {
            if (_game == null)
            {
                return;
            }

            CoreResources pending = _game.Pending();
            if (_view != null)
            {
                _view.SetLevel(BuildingType.LumberYard, _game.Model.Level(BuildingType.LumberYard));
                _view.SetLevel(BuildingType.Quarry, _game.Model.Level(BuildingType.Quarry));
                _view.SetPending(BuildingType.LumberYard, pending.Wood);
                _view.SetPending(BuildingType.Quarry, pending.Stone);
                UpdateBuildMarkers();
            }

            if (_hud != null)
            {
                _hud.Refresh(_game.Model, _game.Balances, pending);
            }

            CheckDormant();
            CheckBuildDone();
        }

        /// <summary>
        /// 앱이 열려 있는 동안 건설이 끝난 건물을 배너로 알린다(docs/specs/_archive/village-build-time.md §4.6).
        /// 이미 떠 있는 배너(휴면 알림, 다른 건물의 완료)는 지우지 않고 뒤에 붙인다.
        /// </summary>
        private void CheckBuildDone()
        {
            string notice = null;
            NoticeIfDone(BuildingType.LumberYard, ref notice);
            NoticeIfDone(BuildingType.Quarry, ref notice);
            if (notice == null)
            {
                return;
            }

            BannerText = BannerText.Length > 0 ? JoinNotice(BannerText, notice) : notice;
            _bannerUntil = Time.unscaledTime + BannerSeconds;
            RefreshUi();
        }

        private void NoticeIfDone(BuildingType type, ref string notice)
        {
            BuildPhase phase = _game.Model.Phase(type);
            if (_lastPhases[(int)type] == BuildPhase.Building && phase == BuildPhase.Ready)
            {
                notice = JoinNotice(notice, UiText.Format("village.build.done_notice", VillageHud.BuildingName(type)));
            }

            _lastPhases[(int)type] = phase;
        }

        /// <summary>진행 막대와 완료 아이콘을 지금 시각에 맞춘다. 막대가 부드럽게 차도록 매 프레임 부른다.</summary>
        private void UpdateBuildMarkers()
        {
            if (_game == null)
            {
                return;
            }

            UpdateBuildMarker(BuildingType.LumberYard);
            UpdateBuildMarker(BuildingType.Quarry);
        }

        private void UpdateBuildMarker(BuildingType type)
        {
            _view.SetBuild(type, _game.Model.Phase(type), (float)_game.Model.BuildProgress(type));
        }

        // ---- 동작 ----

        public void BuildDungeon()
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            _jobs.Cancel();
            _flow.ToEditor();
        }

        public void TogglePopup()
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            CloseBuildingMenu();
            PopupOpen = !PopupOpen;
            if (PopupOpen)
            {
                MineOpen = false;
                _catalog.Refresh(_storage);
            }

            RefreshUi();
        }

        // ---- 내 던전 (docs/specs/_archive/dungeon-operation.md §4.7) ----

        public void ToggleMyDungeons()
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            CloseBuildingMenu();
            MineOpen = !MineOpen;
            if (MineOpen)
            {
                PopupOpen = false;
                SettleDungeons();
            }

            RefreshUi();
        }

        public bool MoveDungeon(string key, bool up)
        {
            if (!_initialized || DialogOpen || !_game.MoveDungeon(key, up))
            {
                return false;
            }

            PopSaveFailure();
            RefreshEconomy();
            RefreshUi();
            return true;
        }

        public bool ResumeDungeon(string key)
        {
            if (!_initialized || DialogOpen)
            {
                return false;
            }

            bool resumed = _game.TryResumeDungeon(key);
            string text = !resumed ? UiText.Get("mydungeons.resume_failed")
                : _game.LastSaveFailed ? UiText.Get("village.save.failed") : UiText.Get("mydungeons.resumed");
            RefreshEconomy();
            Report(text);
            return resumed;
        }

        /// <summary>내 던전을 탐험하러 간다. 휴면이면 가지 않는다. 증명, 자원, 기록은 바뀌지 않는다.</summary>
        public bool ExploreMine(string key)
        {
            if (!_initialized || DialogOpen)
            {
                return false;
            }

            SettleDungeons();
            if (!_game.CanExploreDungeon(key))
            {
                Report(UiText.Get("mydungeons.cannot_explore"));
                return false;
            }

            _jobs.Cancel();
            return _flow.Explore(key, StorageKind.Saved);
        }

        public void SetTab(int tab)
        {
            if (!_initialized || DialogOpen || tab < 0 || tab >= SharePopup.TabCount)
            {
                return;
            }

            Tab = tab;
            RefreshUi();
        }

        public bool PasteCode()
        {
            return _initialized && !DialogOpen && _actions.PasteCode(Report, RefreshUi);
        }

        public bool ImportInbox(string fileName)
        {
            return _initialized && !DialogOpen && _actions.ImportInbox(fileName, Report, RefreshUi);
        }

        public bool Explore(string key)
        {
            return _initialized && !DialogOpen && _actions.Explore(key, Report, RefreshUi);
        }

        /// <summary>삭제 확인 대화창을 띄운다. 목록에 없는 키면 아무 일도 없다.</summary>
        public void RequestDelete(string key)
        {
            if (!_initialized || _dialog == null || DialogOpen || Busy)
            {
                return;
            }

            string name = null;
            foreach (ImportedEntry entry in _catalog.Entries)
            {
                if (entry.Key == key)
                {
                    name = entry.DisplayName;
                }
            }

            if (name == null)
            {
                return;
            }

            CloseBuildingMenu();
            _dialog.Show(UiText.Format("village.delete.message", name), null, UiText.Get("common.delete"), () => _actions.Delete(key, Report, RefreshUi));
        }

        /// <summary>UI 언어를 바꾸고 저장한다. 글꼴과 고정 문구를 바로 다시 적용한다(이미 떠 있는 상태 문구는 그대로 둔다).</summary>
        public void ToggleLanguage()
        {
            if (!_initialized || DialogOpen)
            {
                return;
            }

            UiLanguage next = UiLanguageSetting.Other(UiText.Current);
            UiText.Current = next;
            UiLanguageSetting.Save(next);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            if (_view != null)
            {
                _view.ApplyLanguage();
            }

            if (_buildButton == null)
            {
                return;
            }

            Font font = UiFonts.Get();
            UiKit.ApplyFont(_canvasRoot, font);
            UiKit.SetButtonText(_buildButton, UiText.Get("village.build"));
            UiKit.SetButtonText(_importedButton, UiText.Get("village.imported"));
            UiKit.SetButtonText(_languageButton, UiText.Get("lang.switch"));
            UiKit.SetButtonText(_mineButton, MineButtonText());
            _minePopup.ApplyLanguage(font);
            _popup.ApplyLanguage(font);
            _dialog.ApplyLanguage(font);
            RefreshEconomy();
            RefreshUi();
        }

        /// <summary>Esc: 대화창 → 팝업 순으로 닫는다.</summary>
        public void HandleEscape()
        {
            if (DialogOpen)
            {
                _dialog.Cancel();
                return;
            }

            if (PopupOpen || MineOpen)
            {
                PopupOpen = false;
                MineOpen = false;
                RefreshUi();
                return;
            }

            CloseBuildingMenu();
        }

        private void Report(string text)
        {
            Message = text;
            RefreshUi();
        }

        // ---- 화면 ----

        private void RefreshUi()
        {
            if (_statusText != null)
            {
                _statusText.text = Message ?? string.Empty;
            }

            if (_bannerLabel != null)
            {
                _bannerLabel.text = BannerText;
            }

            if (_popup == null)
            {
                return;
            }

            UiKit.SetButtonText(_mineButton, MineButtonText());
            _minePopup.SetVisible(MineOpen);
            if (MineOpen)
            {
                _minePopup.Rebuild(_game.ListDungeons());
            }

            _popup.SetVisible(PopupOpen);
            if (PopupOpen)
            {
                _popup.Rebuild(Tab, _catalog.Entries, Tab == SharePopup.TabInbox ? _files.ListInbox() : new ShareFileInfo[0], _files.InboxDirectory);
                _popup.SetInteractable(!Busy);
            }

            _buildButton.interactable = true;
            _importedButton.interactable = true;
        }

        private void EnsureCamera()
        {
            if (WorldCamera != null)
            {
                return;
            }

            WorldCamera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (WorldCamera != null)
            {
                return;
            }

            var go = new GameObject("DBV Camera");
            go.transform.SetParent(transform, false);
            WorldCamera = go.AddComponent<Camera>();
            WorldCamera.clearFlags = CameraClearFlags.SolidColor;
            WorldCamera.backgroundColor = UiTheme.CameraBackground;
        }

        private void BuildVillage()
        {
            if (_view == null)
            {
                _view = new VillageView(transform);
                _floaters = new VillageFloaters(_view.Root);
            }

            _view.ApplyLanguage();
            _view.EnsureLight();
            WorldCamera.clearFlags = CameraClearFlags.SolidColor;
            WorldCamera.backgroundColor = UiTheme.VillageSky;
            FrameCamera();
        }

        private void FrameCamera()
        {
            _framedAspect = WorldCamera.aspect;
            VillageView.ApplyCamera(WorldCamera, _framedAspect);
        }

        private void BuildCanvas()
        {
            Font font = UiFonts.Get();
            UiKit.EnsureEventSystem();
            GameObject canvasGo = UiKit.CreateCanvas("VillageCanvas", transform);
            _canvasRoot = canvasGo.transform;

            _mineButton = MenuIconButton("MyDungeons", font, UiText.Get("village.mine"), ArtManifest.UiSkinIconMine, 16f, ToggleMyDungeons);
            _importedButton = MenuIconButton("ImportedDungeons", font, UiText.Get("village.imported"), ArtManifest.UiSkinIconImported,
                176f, TogglePopup);

            _buildButton = UiKit.SkinButton("BuildDungeon", canvasGo.transform, font, UiText.Get("village.build"), UiTheme.VillageBuildButton,
                ArtManifest.UiSkinButtonPrimary, BuildDungeon);
            RectTransform build = (RectTransform)_buildButton.transform;
            build.anchorMin = build.anchorMax = build.pivot = new Vector2(1f, 0f);
            build.anchoredPosition = new Vector2(-16f, 16f);
            _buildButton.GetComponentInChildren<Text>(true).rectTransform.offsetMin = new Vector2(72f, 0f);
            _buildButton.GetComponentInChildren<Text>(true).fontSize = UiTheme.FontMenuTitle;
            RectTransform hammer = UiKit.Icon("Icon", build, ArtManifest.UiSkinIconBuild, UiTheme.VillageBuildIcon).rectTransform;
            hammer.anchorMin = hammer.anchorMax = new Vector2(0f, 0.5f);
            hammer.anchoredPosition = new Vector2(46f, 2f);

            BuildTimeSkip(canvasGo.transform, font);

            _languageButton = UiKit.SkinButton("Language", canvasGo.transform, font, UiText.Get("lang.switch"), UiTheme.VillageLanguageButton,
                ArtManifest.UiSkinButton, ToggleLanguage);
            PlaceTopLeft((RectTransform)_languageButton.transform, 16f, -16f);

            _statusText = UiKit.Label("Status", canvasGo.transform, font, UiTheme.FontMenuSmall, TextAnchor.LowerLeft);
            _statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _statusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _statusText.rectTransform.pivot = new Vector2(0f, 0f);
            _statusText.rectTransform.anchoredPosition = new Vector2(16f, 136f);
            _statusText.rectTransform.sizeDelta = new Vector2(-32f, 60f);
            UiKit.AddOutline(_statusText);

            _bannerLabel = UiKit.Label("Banner", canvasGo.transform, font, UiTheme.FontBanner, TextAnchor.MiddleCenter);
            _bannerLabel.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.anchoredPosition = new Vector2(0f, -68f);
            _bannerLabel.rectTransform.sizeDelta = new Vector2(800f, 60f);
            UiKit.AddOutline(_bannerLabel);

            // 팝업과 대화창은 HUD보다 나중에 만들어 위에 그린다.
            _hud = new VillageHud(canvasGo.transform, font, Collect, OnRowButton);
            _popup = new SharePopup(this, canvasGo.transform, font);
            _minePopup = new MyDungeonsPopup(this, canvasGo.transform, font);
            _dialog = new ConfirmDialog(canvasGo.transform, font);
        }

        /// <summary>왼쪽 아래 메뉴의 글자가 누름을 받는지(시험 훅).</summary>
        public bool MenuLabelsClickable
        {
            get
            {
                return _mineButton.GetComponentInChildren<Text>(true).raycastTarget
                    && _importedButton.GetComponentInChildren<Text>(true).raycastTarget;
            }
        }

        /// <summary>상자 없이 아이콘과 아래 글자로 된 왼쪽 아래 메뉴 버튼.</summary>
        private Button MenuIconButton(string name, Font font, string label, string iconId, float x, System.Action onClick)
        {
            Button button = UiKit.Button(name, _canvasRoot, font, label, UiTheme.VillageMenuIcon, Color.white, onClick);
            Image image = (Image)button.targetGraphic;
            image.sprite = ArtManifest.UiSprite(iconId);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            RectTransform r = (RectTransform)button.transform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.zero;
            r.anchoredPosition = new Vector2(x + 32f, 40f);

            Text text = button.GetComponentInChildren<Text>(true);
            text.fontSize = UiTheme.FontMenu;
            text.raycastTarget = true; // 아이콘 밖으로 나온 글자를 눌러도 버튼이 눌리게
            text.rectTransform.offsetMin = new Vector2(-48f, -28f);
            text.rectTransform.offsetMax = new Vector2(48f, -UiTheme.VillageMenuIcon.y + 4f);
            UiKit.AddOutline(text);
            return button;
        }

        private static void PlaceTopLeft(RectTransform r, float x, float y)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, y);
        }

        public string StatusText
        {
            get { return _statusText != null ? _statusText.text : Message; }
        }
    }
}
