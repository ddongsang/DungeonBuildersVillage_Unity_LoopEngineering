using System.Collections.Generic;
using System.IO;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-3-ui-art.md §5 조건 6: 화면 파일은 색 리터럴을 직접 쓰지 않고 UiTheme를 거친다.</summary>
    public class UiThemeTests
    {
        // 색 리터럴을 직접 써도 되는 파일: 테마 자신, 월드 쪽 색(ArtManifest, WorldLabels), 지도 전용 색(EditorMinimap).
        private static readonly HashSet<string> Allowed = new HashSet<string>
        {
            "UiTheme.cs", "ArtManifest.cs", "WorldLabels.cs", "EditorMinimap.cs",
        };

        [Test]
        public void ScreenFiles_DoNotUseColorLiterals()
        {
            string root = Path.Combine(Application.dataPath, "Scripts", "Unity");
            Assert.IsTrue(Directory.Exists(root), root);
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (Allowed.Contains(Path.GetFileName(path)))
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimStart();
                    if (line.StartsWith("//") || line.StartsWith("///"))
                    {
                        continue;
                    }

                    if (line.Contains("new Color("))
                    {
                        offenders.Add(Path.GetFileName(path) + ":" + (i + 1));
                    }
                }
            }

            Assert.IsEmpty(offenders, "use UiTheme instead of color literals: " + string.Join(", ", offenders));
        }

        [Test]
        public void Theme_ValuesAreStable()
        {
            // 화면이 바뀌지 않게 값을 묶어 두는 단계(②a)이므로 대표 값이 예전 리터럴과 같아야 한다.
            Assert.AreEqual(new Color(0.25f, 0.3f, 0.42f, 1f), UiTheme.Button);
            Assert.AreEqual(new Color(0.08f, 0.09f, 0.13f, 0.96f), UiTheme.PanelBackground);
            Assert.AreEqual(new Color(0f, 0f, 0f, 0.55f), UiTheme.Dim);
            Assert.AreEqual(14, UiTheme.FontSmall); // docs/specs/_archive/combat-and-look.md §4.6 UI 스킨에서 키움
            Assert.AreEqual(new Vector2(200f, 44f), UiTheme.ButtonMain);
        }
    }
}
