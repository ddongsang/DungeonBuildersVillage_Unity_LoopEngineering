using UnityEngine.SceneManagement;

namespace DBV.Unity
{
    /// <summary>실제 씬 로드. 씬 이름은 여기 한 곳에만 둔다(빌드 씬 목록에 같은 이름으로 등록해야 한다).</summary>
    public sealed class UnitySceneLoader : ISceneLoader
    {
        public const string VillageSceneName = "VillageScene";
        public const string EditorSceneName = "EditorScene";
        public const string PlaySceneName = "PlayScene";

        public static string NameOf(SceneId scene)
        {
            switch (scene)
            {
                case SceneId.Village:
                    return VillageSceneName;
                case SceneId.Editor:
                    return EditorSceneName;
                default:
                    return PlaySceneName;
            }
        }

        public void Load(SceneId scene)
        {
            SceneManager.LoadScene(NameOf(scene));
        }
    }
}
