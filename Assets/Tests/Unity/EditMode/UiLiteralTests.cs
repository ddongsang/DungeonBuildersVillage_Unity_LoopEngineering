using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>
    /// docs/specs/_archive/m6-3-ui-art.md §5 조건 3: 화면에 나가는 문구는 UiText 키를 거친다. 글자 2개 이상이 이어진 리터럴만 본다
    /// ("x", "+", "-" 같은 기호는 허용). 줄 단위 검사라 변수를 거치거나 삼항식에 숨긴 리터럴은 잡지 못한다.
    /// </summary>
    public class UiLiteralTests
    {
        private const string Literal = "\\s*[$@]*\"[^\"]*\\p{L}{2}";

        private static readonly Regex[] Patterns =
        {
            new Regex("\\.text\\s*=" + Literal),
            new Regex("(_hudBuilder|_status)\\b.*\\.Append\\(" + Literal),
            new Regex("GUI\\.(Label|Button|Box)\\(.*," + Literal),
            new Regex("UiKit\\.Button\\(.*?,\\s*_?font," + Literal),
            new Regex("SetButtonText\\([^,]+," + Literal),
            new Regex("(const|readonly) string \\w*(Text|Label|Message|Hint)\\w*\\s*=" + Literal),
        };

        private static bool IsOffending(string line)
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("//"))
            {
                return false;
            }

            foreach (Regex pattern in Patterns)
            {
                if (pattern.IsMatch(trimmed))
                {
                    return true;
                }
            }

            return false;
        }

        [TestCase("label.text = \"Build\";")]
        [TestCase("_status.text = $\"검사 {n}\";")]
        [TestCase("_hudBuilder.Append(\"Keys \").Append(n);")]
        [TestCase("_status.Append(x).Append(\"  Moves \");")]
        [TestCase("GUI.Label(new Rect(0f, 0f, 1f, 1f), \"Hello\");")]
        [TestCase("UiKit.Button(\"Name\", root, font, \"Paste\", size, color, null);")]
        [TestCase("UiKit.SetButtonText(button, \"Paste\");")]
        [TestCase("public const string InteractPromptText = \"F: Reset blocks\";")]
        public void Patterns_CatchLiteralLabels(string line)
        {
            Assert.IsTrue(IsOffending(line), line);
        }

        [TestCase("label.text = UiText.Get(\"village.build\");")]
        [TestCase("_status.Append(\"  \").Append(\"> \").Append('\\n');")]
        [TestCase("UiKit.Button(\"Delete\", row, _font, \"x\", size, color, null);")]
        [TestCase("// label.text = \"주석\";")]
        public void Patterns_AllowKeysAndSymbols(string line)
        {
            Assert.IsFalse(IsOffending(line), line);
        }

        [Test]
        public void ScreenFiles_DoNotUseLabelLiterals()
        {
            string root = Path.Combine(Application.dataPath, "Scripts", "Unity");
            Assert.IsTrue(Directory.Exists(root), root);
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(path).StartsWith("UiText"))
                {
                    continue; // 문구 표 자체
                }

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (IsOffending(lines[i]))
                    {
                        offenders.Add(Path.GetFileName(path) + ":" + (i + 1));
                    }
                }
            }

            Assert.IsEmpty(offenders, "use UiText keys instead of label literals: " + string.Join(", ", offenders));
        }
    }
}
