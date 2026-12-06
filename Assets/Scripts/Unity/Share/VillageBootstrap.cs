using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 마을 씬 진입점 (docs/specs/_archive/m6-2-share-ui.md §4.3, §4.6, docs/specs/_archive/village-3d.md, docs/specs/_archive/village-terrain.md). 버튼 두 개(Build Dungeon, Imported Dungeons)와 상태 문구,
    /// 3D 마을 뷰(VillageView, 보기만)를 갖고 가져온 던전 팝업을 연다. 규칙은 ShareImportActions/SceneFlow가 갖고 이 클래스는 화면과 입력만 맡는다. 경제(자원, 레벨)는 연결하지 않았다.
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
        private float _framedAspect;

        /// <summary>마을 3D 뷰. BuildWorld가 꺼져 있으면 null.</summary>
        public VillageView View
        {
            get { return _view; }
        }

        /// <summary>마을을 비추는 카메라.</summary>
        public Camera WorldCamera { get; private set; }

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

        /// <summary>지금 배너에 떠 있는 문구. 시간이 지나면 빈 문자열.</summary>
        public string BannerText { get; private set; } = string.Empty;

        private Text _bannerLabel;
        private float _bannerUntil;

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
                new UnitySceneLoader(), new UnityClock());
        }

        /// <summary>경계를 주입해서 시작한다(테스트는 가짜를 넣는다). 다시 부르면 처음 상태로 돌아간다.</summary>
        public void Initialize(IDungeonStorage storage, IClipboard clipboard, IShareFiles files, IJobRunner runner, ISceneLoader loader, IClock clock)
        {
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
            _lastBusy = false;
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

            _initialized = true;
            string notice = SceneArgs.TakeNotice();
            Message = notice ?? string.Empty;
            BannerText = notice ?? string.Empty;
            _bannerUntil = Time.unscaledTime + BannerSeconds;
            RefreshUi();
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

            if (BannerText.Length > 0 && Time.unscaledTime >= _bannerUntil)
            {
                BannerText = string.Empty;
                RefreshUi();
            }

            if (_view != null && WorldCamera != null && !Mathf.Approximately(WorldCamera.aspect, _framedAspect))
            {
                FrameCamera();
            }

            if (Busy != _lastBusy)
            {
                _lastBusy = Busy;
                RefreshUi();
            }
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

            PopupOpen = !PopupOpen;
            if (PopupOpen)
            {
                _catalog.Refresh(_storage);
            }

            RefreshUi();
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
            _popup.ApplyLanguage(font);
            _dialog.ApplyLanguage(font);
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

            if (PopupOpen)
            {
                PopupOpen = false;
                RefreshUi();
            }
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

            _buildButton = UiKit.Button("BuildDungeon", canvasGo.transform, font, UiText.Get("village.build"), UiTheme.ButtonMain,
                UiTheme.Button, BuildDungeon);
            PlaceTopLeft((RectTransform)_buildButton.transform, 16f, -16f);
            _importedButton = UiKit.Button("ImportedDungeons", canvasGo.transform, font, UiText.Get("village.imported"), UiTheme.ButtonMain,
                UiTheme.Button, TogglePopup);
            PlaceTopLeft((RectTransform)_importedButton.transform, 16f, -68f);

            _languageButton = UiKit.Button("Language", canvasGo.transform, font, UiText.Get("lang.switch"), UiTheme.ButtonToggle,
                UiTheme.Button, ToggleLanguage);
            RectTransform lr = (RectTransform)_languageButton.transform;
            lr.anchorMin = new Vector2(1f, 1f);
            lr.anchorMax = new Vector2(1f, 1f);
            lr.pivot = new Vector2(1f, 1f);
            lr.anchoredPosition = new Vector2(-16f, -16f);

            _statusText = UiKit.Label("Status", canvasGo.transform, font, UiTheme.FontBody, TextAnchor.LowerLeft);
            _statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _statusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _statusText.rectTransform.pivot = new Vector2(0f, 0f);
            _statusText.rectTransform.anchoredPosition = new Vector2(16f, 12f);
            _statusText.rectTransform.sizeDelta = new Vector2(-32f, 60f);

            _bannerLabel = UiKit.Label("Banner", canvasGo.transform, font, UiTheme.FontBanner, TextAnchor.MiddleCenter);
            _bannerLabel.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            _bannerLabel.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            _bannerLabel.rectTransform.sizeDelta = new Vector2(800f, 60f);

            _popup = new SharePopup(this, canvasGo.transform, font);
            _dialog = new ConfirmDialog(canvasGo.transform, font);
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
