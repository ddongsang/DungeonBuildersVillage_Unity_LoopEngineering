using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 테스트용 Windows 빌드 (docs/specs/_archive/combat-and-look.md §4.7). 메뉴 DBV/Build/Windows 또는 배치모드
    /// <c>-executeMethod DBV.EditorTools.BuildMenu.BuildWindows</c>. 출력은 Builds/Windows/(git 제외).
    /// 씬은 마을(시작) → 에디터 → 플레이 순서로 명시한다(ProjectSettings를 바꾸지 않는다). 실패하면 배치모드 종료 코드 1.
    /// </summary>
    public static class BuildMenu
    {
        public const string OutputDir = "Builds/Windows";
        public const string ExeName = "DungeonBuildersVillage.exe";

        /// <summary>빌드에 넣는 씬(첫 씬이 시작 화면). SceneFlow의 씬 이름과 같아야 한다.</summary>
        public static readonly string[] Scenes =
        {
            "Assets/Scenes/VillageScene.unity",
            "Assets/Scenes/EditorScene.unity",
            "Assets/Scenes/PlayScene.unity",
        };

        [MenuItem("DBV/Build/Windows")]
        public static void BuildWindows()
        {
            Directory.CreateDirectory(OutputDir);
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = Path.Combine(OutputDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log("DBV: build " + summary.result + " (" + summary.totalErrors + " errors, " + summary.totalSize + " bytes) -> " + options.locationPathName);
            if (Application.isBatchMode)
            {
                int code = summary.result == BuildResult.Succeeded ? 0 : 1;
                // 판정 문구(docs/specs/_archive/combat-and-look.md §5 조건 8): 테스트 실행과 같은 형식으로 남긴다.
                Debug.Log("Exiting with code " + code);
                EditorApplication.Exit(code);
            }
        }
    }
}
