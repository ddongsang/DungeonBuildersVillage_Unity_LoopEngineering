using DBV.Core.Dungeon.Edit;

namespace DBV.Unity
{
    public enum SceneId
    {
        Village,
        Editor,
        Play
    }

    /// <summary>씬 로드 경계. 실구현은 UnitySceneLoader, 시험은 가짜 로더.</summary>
    public interface ISceneLoader
    {
        void Load(SceneId scene);
    }

    /// <summary>
    /// 씬 사이로 넘기는 값은 이것뿐이다(docs/specs/_archive/m6-2-share-ui.md §4.3). 둘 다 한 번 꺼내면 비워진다.
    /// </summary>
    public static class SceneArgs
    {
        private static string _exploreKey;
        private static string _notice;

        /// <summary>탐험할 가져온 던전 키. 없으면 null.</summary>
        public static string PendingExploreKey
        {
            get { return _exploreKey; }
        }

        public static string Notice
        {
            get { return _notice; }
        }

        public static void SetExploreKey(string key)
        {
            _exploreKey = key;
        }

        public static void SetNotice(string notice)
        {
            _notice = notice;
        }

        /// <summary>탐험 키를 꺼내고 비운다.</summary>
        public static string TakeExploreKey()
        {
            string key = _exploreKey;
            _exploreKey = null;
            return key;
        }

        /// <summary>알림 문구를 꺼내고 비운다.</summary>
        public static string TakeNotice()
        {
            string notice = _notice;
            _notice = null;
            return notice;
        }

        public static void Reset()
        {
            _exploreKey = null;
            _notice = null;
        }
    }

    /// <summary>씬 이동 규칙의 유일한 자리. 마을/에디터/플레이 사이의 길이 여기에만 있다.</summary>
    public sealed class SceneFlow
    {
        private readonly ISceneLoader _loader;

        public SceneFlow(ISceneLoader loader)
        {
            _loader = loader;
        }

        public void ToEditor()
        {
            _loader.Load(SceneId.Editor);
        }

        /// <summary>마을로 돌아간다. 알림 문구가 있으면 마을이 한 번 보여 준다.</summary>
        public void ToVillage(string notice)
        {
            SceneArgs.SetNotice(string.IsNullOrEmpty(notice) ? null : notice);
            _loader.Load(SceneId.Village);
        }

        /// <summary>가져온 던전을 탐험한다. 키 형식이 틀리면 이동하지 않고 false.</summary>
        public bool Explore(string key)
        {
            if (!StorageKey.IsValid(key))
            {
                return false;
            }

            SceneArgs.SetExploreKey(key);
            _loader.Load(SceneId.Play);
            return true;
        }
    }
}
