using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace DBV.Core.Tests.Dungeon
{
    /// <summary>
    /// Assets/Tests/Core/Samples/dungeon 의 샘플 파일 접근. 경로는 [CallerFilePath]로 찾는다(순수 NUnit, csproj/asmdef 변경 불필요).
    /// invalid/read_&lt;ReadErrorCode&gt;_*.json, invalid/validate_&lt;ValidationCode&gt;_*.json 은 파일명에서 기대 코드를 읽는다.
    /// </summary>
    internal static class SampleFiles
    {
        private static readonly string Root = Resolve();

        private static string Resolve([CallerFilePath] string thisFile = "")
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "Samples", "dungeon"));
        }

        public static IEnumerable<string> Valid()
        {
            return Names("valid", "*.json");
        }

        public static IEnumerable<string> InvalidRead()
        {
            return Names("invalid", "read_*.json");
        }

        public static IEnumerable<string> InvalidValidate()
        {
            return Names("invalid", "validate_*.json");
        }

        public static string ReadValid(string name)
        {
            return File.ReadAllText(Path.Combine(Root, "valid", name));
        }

        public static string ReadInvalid(string name)
        {
            return File.ReadAllText(Path.Combine(Root, "invalid", name));
        }

        /// <summary>파일명 read_Code_desc.json / validate_Code_desc.json 에서 코드 이름을 꺼낸다.</summary>
        public static string ExpectedCode(string fileName)
        {
            return fileName.Split('_')[1];
        }

        private static IEnumerable<string> Names(string dir, string pattern)
        {
            return Directory.GetFiles(Path.Combine(Root, dir), pattern)
                .Select(Path.GetFileName)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
        }
    }
}
