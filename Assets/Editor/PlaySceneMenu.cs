using DBV.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Create Play Scene: 빈 씬에 PlayBootstrap을 놓고 first_dungeon을 지정해 Assets/Scenes/PlayScene.unity로 저장한다.
    /// 씬 YAML을 직접 쓰지 않기 위한 도구다 (docs/specs/_archive/m4-unity-view.md §8).
    /// </summary>
    public static class PlaySceneMenu
    {
        private const string ScenePath = "Assets/Scenes/PlayScene.unity";
        private const string DungeonPath = "Assets/Content/Dungeons/first_dungeon.json";

        [MenuItem("DBV/Create Play Scene")]
        public static void Create()
        {
            var dungeon = AssetDatabase.LoadAssetAtPath<TextAsset>(DungeonPath);
            if (dungeon == null)
            {
                Debug.LogError("DBV: dungeon asset not found: " + DungeonPath);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("PlayBootstrap");
            var bootstrap = go.AddComponent<PlayBootstrap>();
            var so = new SerializedObject(bootstrap);
            so.FindProperty("_dungeon").objectReferenceValue = dungeon;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("DBV: created " + ScenePath);
        }
    }
}
