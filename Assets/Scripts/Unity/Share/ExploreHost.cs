using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 던전 탐험 (docs/specs/_archive/m6-2-share-ui.md §4.3, 내 던전은 docs/specs/_archive/dungeon-operation.md §4.7).
    /// PlayScene에서 PlayBootstrap으로 가져온 던전이나 내 저장본을 시작하고,
    /// 클리어/Exit 버튼/Esc 중 하나면 마을로 돌아간다. 아무것도 저장하지 않는다(증명, 자원, 기록은 M7).
    /// 규칙은 PlayBootstrap(Core 세션)이 갖고 이 클래스는 시작과 종료만 맡는다.
    /// </summary>
    public sealed class ExploreHost : MonoBehaviour
    {
        private PlayBootstrap _play;
        private SceneFlow _flow;
        private bool _begun;

        /// <summary>마을로 돌아가는 요청을 이미 했는가(한 번만 한다).</summary>
        public bool Finished { get; private set; }

        public PlayBootstrap Play
        {
            get { return _play; }
        }

        public Button ExitButton { get; private set; }

        /// <summary>클리어했는가(결과 화면이 떠 있고 입력은 멈췄다).</summary>
        public bool Cleared { get; private set; }

        /// <summary>결과 화면의 마을 복귀 버튼. UI를 만들지 않았거나 아직 클리어 전이면 null.</summary>
        public Button ReturnButton { get; private set; }

        /// <summary>결과 화면의 문구. 없으면 빈 문자열.</summary>
        public string ResultText { get; private set; } = string.Empty;

        private string _clearNotice;
        private Transform _canvasRoot;

        /// <summary>
        /// 던전을 읽어 플레이를 시작한다. 키가 틀렸거나 파일을 읽을 수 없거나 검증을 통과하지 못하면(디스크 파일도 믿지 않는다)
        /// 시작하지 않고 알림과 함께 마을로 돌아간다. play가 null이면 씬의 PlayBootstrap을 찾고, 없으면 만든다.
        /// </summary>
        public bool Begin(IDungeonStorage storage, SceneFlow flow, PlayBootstrap play, string key, bool buildUi,
            StorageKind kind = StorageKind.Imported)
        {
            _flow = flow;
            if (buildUi)
            {
                BuildExitButton();
            }

            string dungeonJson = null;
            string proofJson;
            bool ok = StorageKey.IsValid(key) && storage.TryRead(kind, key, out dungeonJson, out proofJson);
            if (ok)
            {
                // Initialize가 오류를 로그로 남기지 않도록 먼저 검증한다.
                ok = DungeonLoader.Load(dungeonJson).Success;
            }

            if (ok)
            {
                _play = play != null ? play : FindOrCreatePlay();
                ok = _play.Initialize(dungeonJson, null);
            }

            if (!ok)
            {
                Finish(ShareImportActions.DamagedText);
                return false;
            }

            _begun = true;
            return true;
        }

        private static PlayBootstrap FindOrCreatePlay()
        {
            PlayBootstrap found = Object.FindFirstObjectByType<PlayBootstrap>();
            if (found != null)
            {
                return found;
            }

            return new GameObject("Play").AddComponent<PlayBootstrap>();
        }

        private void Update()
        {
            if (!_begun || Finished)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Exit();
                return;
            }

            Poll();
        }

        /// <summary>
        /// 클리어를 알아차리면 입력을 멈추고 결과 화면을 띄운다(Update가 매 프레임 부른다). 마을로는 Return 버튼/Esc로 돌아간다.
        /// </summary>
        public void Poll()
        {
            if (!_begun || Finished || Cleared || _play == null || _play.ClearedProof == null)
            {
                return;
            }

            Cleared = true;
            _clearNotice = UiText.Format("explore.cleared", _play.ClearedProof.Moves.Length);
            _play.AutoTick = false;
            if (ExitButton != null)
            {
                ExitButton.gameObject.SetActive(false);
            }

            BuildResultPanel();
        }

        /// <summary>
        /// 탐험을 끝내고 마을로 돌아간다. 클리어 뒤라면 클리어 알림과 함께, 도중이라면 알림 없이 돌아간다.
        /// </summary>
        public void Exit()
        {
            if (!_begun || Finished)
            {
                return;
            }

            Finish(Cleared ? _clearNotice : null);
        }

        private void Finish(string notice)
        {
            Finished = true;
            _flow.ToVillage(notice);
        }

        /// <summary>클리어 결과 화면: 화면을 덮는 반투명 판, 결과 문구, 마을 복귀 버튼. UI를 만들지 않은 경우는 문구만 기록한다.</summary>
        private void BuildResultPanel()
        {
            ResultText = _clearNotice + "\n" + UiText.Get("explore.result_hint");
            if (_canvasRoot == null)
            {
                return;
            }

            Font font = UiFonts.Get();
            var panel = new GameObject("ResultPanel");
            panel.transform.SetParent(_canvasRoot, false);
            RectTransform pr = panel.AddComponent<RectTransform>();
            pr.anchorMin = Vector2.zero;
            pr.anchorMax = Vector2.one;
            pr.offsetMin = Vector2.zero;
            pr.offsetMax = Vector2.zero;
            Image dim = panel.AddComponent<Image>();
            dim.color = UiTheme.Dim;

            Text title = UiKit.Label("ResultTitle", panel.transform, font, UiTheme.FontTitle, TextAnchor.MiddleCenter);
            title.text = _clearNotice;
            title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(800f, 80f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 40f);

            ReturnButton = UiKit.Button("ReturnToVillage", panel.transform, font, UiText.Get("explore.return"), new Vector2(280f, 48f),
                UiTheme.Success, Exit);
            RectTransform br = (RectTransform)ReturnButton.transform;
            br.anchorMin = new Vector2(0.5f, 0.5f);
            br.anchorMax = new Vector2(0.5f, 0.5f);
            br.anchoredPosition = new Vector2(0f, -40f);
        }

        private void BuildExitButton()
        {
            UiKit.EnsureEventSystem();
            GameObject canvas = UiKit.CreateCanvas("ExploreCanvas", transform);
            _canvasRoot = canvas.transform;
            ExitButton = UiKit.Button("ExitExplore", canvas.transform, UiFonts.Get(), UiText.Get("explore.exit"), new Vector2(160f, 30f),
                UiTheme.Button, Exit);
            RectTransform r = (RectTransform)ExitButton.transform;
            r.anchorMin = new Vector2(1f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-12f, -12f);
        }
    }

    /// <summary>
    /// PlayScene이 열릴 때 탐험할 가져온 던전 키가 있으면 ExploreHost를 만든다. PlayScene 파일은 고치지 않는다.
    /// 키가 없으면 아무것도 하지 않으므로 PlayScene 단독 실행(인스펙터 던전)은 그대로다. 등록은 UnitySceneLoader.cs에서 한다.
    /// </summary>
    public static class ExploreInstaller
    {
        /// <summary>이 씬이 PlayScene이고 탐험 키가 대기 중인가.</summary>
        public static bool ShouldInstall(string sceneName, string pendingKey)
        {
            return pendingKey != null && sceneName == UnitySceneLoader.PlaySceneName;
        }

        public static void OnSceneLoaded(string sceneName)
        {
            if (!ShouldInstall(sceneName, SceneArgs.PendingExploreKey))
            {
                return;
            }

            StorageKind kind = SceneArgs.PendingExploreKind;
            string key = SceneArgs.TakeExploreKey();
            var go = new GameObject("ExploreHost");
            go.AddComponent<ExploreHost>().Begin(FileDungeonStorage.CreateDefault(), new SceneFlow(new UnitySceneLoader()), null, key, true, kind);
        }
    }
}
