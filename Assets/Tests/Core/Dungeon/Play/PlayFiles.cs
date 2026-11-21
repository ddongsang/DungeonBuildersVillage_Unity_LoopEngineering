using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>M4 테스트용 파일 접근: 솔버 샘플(Samples/solver)과 콘텐츠 던전(Assets/Content/Dungeons).</summary>
    internal static class PlayFiles
    {
        public const string FirstDungeon = "first_dungeon.json";

        private static readonly string ThisDir = Dir();
        private static readonly string SolverRoot = Path.GetFullPath(Path.Combine(ThisDir, "..", "..", "Samples", "solver"));
        private static readonly string ContentRoot = Path.GetFullPath(Path.Combine(ThisDir, "..", "..", "..", "..", "Content", "Dungeons"));

        private static string Dir([CallerFilePath] string thisFile = "")
        {
            return Path.GetDirectoryName(thisFile);
        }

        public static DungeonData LoadSolverSample(string file)
        {
            return Load(Path.Combine(SolverRoot, file));
        }

        public static DungeonData LoadContent(string file)
        {
            return Load(Path.Combine(ContentRoot, file));
        }

        public static DungeonData Load(string path)
        {
            DungeonLoadResult r = DungeonLoader.Load(File.ReadAllText(path));
            Assert.IsTrue(r.Success, path + " failed to load: " + string.Join("; ", r.ReadErrors.Select(e => e.ToString())) +
                                    string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        /// <summary>manifest.json에서 expected가 solvable인 파일 이름.</summary>
        public static List<string> SolvableSolverSamples()
        {
            var list = new List<string>();
            foreach (JObject o in JArray.Parse(File.ReadAllText(Path.Combine(SolverRoot, "manifest.json"))))
            {
                if ((string)o["expected"] == "solvable")
                {
                    list.Add((string)o["file"]);
                }
            }

            return list;
        }

        /// <summary>manifest.json에서 expected가 unsolvable인 파일 이름.</summary>
        public static List<string> UnsolvableSolverSamples()
        {
            var list = new List<string>();
            foreach (JObject o in JArray.Parse(File.ReadAllText(Path.Combine(SolverRoot, "manifest.json"))))
            {
                if ((string)o["expected"] == "unsolvable")
                {
                    list.Add((string)o["file"]);
                }
            }

            return list;
        }

        /// <summary>manifest.json의 모든 파일 이름(미지원 엔티티 샘플 제외).</summary>
        public static List<string> PlayableSolverSamples()
        {
            var list = new List<string>();
            foreach (JObject o in JArray.Parse(File.ReadAllText(Path.Combine(SolverRoot, "manifest.json"))))
            {
                if ((string)o["label"] != "unsupported_hook")
                {
                    list.Add((string)o["file"]);
                }
            }

            return list;
        }

        public static SolveResult Solve(DungeonData d)
        {
            return DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc)));
        }

        public static string IdOf(DungeonData d, EntityType type)
        {
            foreach (RoomData room in d.Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e.Type == type)
                    {
                        return e.Id;
                    }
                }
            }

            return null;
        }

        /// <summary>고정 의사 난수열(LCG). Core 규칙이 아니라 테스트 입력 생성용이다.</summary>
        public static IEnumerable<MoveDirection> RandomMoves(int seed, int count)
        {
            uint state = (uint)seed;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                yield return (MoveDirection)((state >> 16) & 3);
            }
        }
    }
}
