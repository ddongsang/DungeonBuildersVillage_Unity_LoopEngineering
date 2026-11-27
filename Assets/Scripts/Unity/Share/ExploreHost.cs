using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DBV.Unity
{
    /// <summary>
    /// 가져온 던전 탐험 (docs/specs/m6-2-share-ui.md §4.3). PlayScene에서 PlayBootstrap으로 가져온 던전을 시작하고,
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

        /// <summary>
        /// 가져온 던전을 읽어 플레이를 시작한다. 키가 틀렸거나 파일을 읽을 수 없거나 검증을 통과하지 못하면(디스크 파일도 믿지 않는다)
        /// 시작하지 않고 알림과 함께 마을로 돌아간다. play가 null이면 씬의 PlayBootstrap을 찾고, 없으면 만든다.
        /// </summary>
        public bool Begin(IDungeonStorage storage, SceneFlow flow, PlayBootstrap play, string key, bool buildUi)
        {
            _flow = flow;
            if (buildUi)
            {
                BuildExitButton();
            }

            string dungeonJson = null;
            string proofJson;
            bool ok = StorageKey.IsValid(key) && storage.TryRead(StorageKind.Imported, key, out dungeonJson, out proofJson);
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

        /// <summary>클리어했으면 마을로 돌아간다(Update가 매 프레임 부른다).</summary>
        public void Poll()
        {
            if (!_begun || Finished || _play == null || _play.ClearedProof == null)
            {
                return;
            }

            Finish("Cleared! (" + _play.ClearedProof.Moves.Length + " moves)");
        }

        /// <summary>탐험을 그만두고 마을로 돌아간다(알림 없음).</summary>
        public void Exit()
        {
            if (!_begun || Finished)
            {
                return;
            }

            Finish(null);
        }

        private void Finish(string notice)
        {
            Finished = true;
            _flow.ToVillage(notice);
        }

        private void BuildExitButton()
        {
            ShareUiHelpers.EnsureEventSystem();
            GameObject canvas = ShareUiHelpers.CreateCanvas("ExploreCanvas", transform);
            ExitButton = UiKit.Button("ExitExplore", canvas.transform, ShareUiHelpers.DefaultFont(), "Exit Explore (Esc)", new Vector2(160f, 30f),
                new Color(0.25f, 0.3f, 0.42f, 1f), Exit);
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

            string key = SceneArgs.TakeExploreKey();
            var go = new GameObject("ExploreHost");
            go.AddComponent<ExploreHost>().Begin(FileDungeonStorage.CreateDefault(), new SceneFlow(new UnitySceneLoader()), null, key, true);
        }
    }
}
