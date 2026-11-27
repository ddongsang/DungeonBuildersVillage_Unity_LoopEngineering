using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 마을 씬 진입점 (docs/specs/m6-2-share-ui.md §4.3, §4.6). 버튼 두 개(Build Dungeon, Imported Dungeons)와 상태 문구뿐이고,
    /// 가져온 던전 팝업을 연다. 규칙은 ShareImportActions/SceneFlow가 갖고 이 클래스는 화면과 입력만 맡는다. 마을 내용물(자원, 건물)은 없다.
    /// 씬에는 이 컴포넌트를 붙인 빈 오브젝트 하나(_autoStart 켬)만 있으면 된다.
    /// </summary>
    public sealed class VillageBootstrap : MonoBehaviour
    {
        [SerializeField] private bool _autoStart = true;

        /// <summary>끄면 uGUI를 만들지 않는다.</summary>
        public bool BuildUi = true;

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
            if (BuildUi && _popup == null)
            {
                BuildCanvas();
            }

            _initialized = true;
            string notice = SceneArgs.TakeNotice();
            Message = notice ?? string.Empty;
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

            _dialog.Show("Delete this imported dungeon?\n" + name + "\nThis cannot be undone.", null, "Delete", () => _actions.Delete(key, Report, RefreshUi));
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
            if (Camera.main != null || Object.FindFirstObjectByType<Camera>() != null)
            {
                return;
            }

            var go = new GameObject("DBV Camera");
            go.transform.SetParent(transform, false);
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.12f, 0.16f);
        }

        private void BuildCanvas()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                InputSystemUIInputModule module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }

            var canvasGo = new GameObject("VillageCanvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            canvasGo.AddComponent<GraphicRaycaster>();

            _buildButton = UiKit.Button("BuildDungeon", canvasGo.transform, font, "Build Dungeon", new Vector2(200f, 44f),
                new Color(0.25f, 0.3f, 0.42f, 1f), BuildDungeon);
            PlaceTopLeft((RectTransform)_buildButton.transform, 16f, -16f);
            _importedButton = UiKit.Button("ImportedDungeons", canvasGo.transform, font, "Imported Dungeons", new Vector2(200f, 44f),
                new Color(0.25f, 0.3f, 0.42f, 1f), TogglePopup);
            PlaceTopLeft((RectTransform)_importedButton.transform, 16f, -68f);

            _statusText = UiKit.Label("Status", canvasGo.transform, font, 14, TextAnchor.LowerLeft);
            _statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _statusText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _statusText.rectTransform.pivot = new Vector2(0f, 0f);
            _statusText.rectTransform.anchoredPosition = new Vector2(16f, 12f);
            _statusText.rectTransform.sizeDelta = new Vector2(-32f, 60f);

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
