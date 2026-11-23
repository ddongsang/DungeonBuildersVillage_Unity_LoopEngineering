using DBV.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Create Editor Scene: 빈 씬에 EditorBootstrap만 놓고(자동 시작 켬) Assets/Scenes/EditorScene.unity로 저장한다.
    /// 씬 YAML을 직접 쓰지 않기 위한 도구다 (docs/specs/_archive/m5-editor.md §4.5).
    /// </summary>
    public static class EditorSceneMenu
    {
        private const string ScenePath = "Assets/Scenes/EditorScene.unity";

        [MenuItem("DBV/Create Editor Scene")]
        public static void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("EditorBootstrap");
            var bootstrap = go.AddComponent<EditorBootstrap>();
            var so = new SerializedObject(bootstrap);
            so.FindProperty("_autoStart").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("DBV: created " + ScenePath);
        }
    }
}
