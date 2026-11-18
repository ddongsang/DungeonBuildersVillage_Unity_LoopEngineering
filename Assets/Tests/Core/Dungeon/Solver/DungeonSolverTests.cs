using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Solver
{
    /// <summary>docs/specs/m2-solver.md §5, §6. 샘플은 Assets/Tests/Core/Samples/solver, 기대 결과는 manifest.json(한 줄에 객체 하나).</summary>
    public class DungeonSolverTests
    {
        public sealed class Sample
        {
            public string File;
            public string Expected;
            public string Label;
            public int Steps = -1;
            public int MaxStates = -1;

            public override string ToString()
            {
                return Label;
            }
        }

        /// <summary>호출할 때마다 시간이 흐르는 테스트용 시계.</summary>
        private sealed class TickingClock : IClock
        {
            private DateTime _now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            public DateTime UtcNow
            {
                get
                {
                    _now += TimeSpan.FromSeconds(1);
                    return _now;
                }
            }
        }

        private static readonly string Root = ResolveRoot();

        private static string ResolveRoot([CallerFilePath] string thisFile = "")
        {
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile), "..", "..", "Samples", "solver"));
        }

        private static IClock NewClock()
        {
            return new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        }

        private static List<Sample> Manifest()
        {
            var list = new List<Sample>();
            foreach (string line in File.ReadAllLines(Path.Combine(Root, "manifest.json")))
            {
                if (!line.Contains("\"file\""))
                {
                    continue;
                }

                var s = new Sample
                {
                    File = Str(line, "file"),
                    Expected = Str(line, "expected"),
                    Label = Str(line, "label")
                };
                Match steps = Regex.Match(line, "\"steps\"\\s*:\\s*(\\d+)");
                if (steps.Success)
                {
                    s.Steps = int.Parse(steps.Groups[1].Value);
                }

                Match max = Regex.Match(line, "\"maxStates\"\\s*:\\s*(\\d+)");
                if (max.Success)
                {
                    s.MaxStates = int.Parse(max.Groups[1].Value);
                }

                list.Add(s);
            }

            return list;
        }

        private static string Str(string line, string key)
        {
            return Regex.Match(line, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"").Groups[1].Value;
        }

        public static IEnumerable<Sample> Samples()
        {
            return Manifest();
        }

        private static DungeonData Load(string file)
        {
            DungeonLoadResult r = DungeonLoader.Load(File.ReadAllText(Path.Combine(Root, file)));
            Assert.IsTrue(r.Success, file + " failed to load: " + string.Join("; ", r.ReadErrors.Select(e => e.ToString())) +
                                    string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        private static SolveResult Run(Sample s)
        {
            var options = new SolverOptions();
            if (s.MaxStates > 0)
            {
                options.MaxStates = s.MaxStates;
            }

            return DungeonSolver.Solve(Load(s.File), options, NewClock());
        }

        private static SolveStatus ExpectedStatus(string expected)
        {
            switch (expected)
            {
                case "solvable": return SolveStatus.Solvable;
                case "unsolvable": return SolveStatus.Unsolvable;
                default: return SolveStatus.Unknown;
            }
        }

        [Test]
        public void Manifest_HasRequiredSampleCounts()
        {
            List<Sample> all = Manifest();
            Assert.That(all.Count(s => s.Expected == "solvable"), Is.GreaterThanOrEqualTo(7));
            Assert.That(all.Count(s => s.Expected == "unsolvable"), Is.GreaterThanOrEqualTo(7));
            Assert.That(all.Select(s => s.Label), Contains.Item("one_way_fall"));
            Assert.That(all.Select(s => s.Label), Contains.Item("one_way_trap"));
            Assert.That(all.Select(s => s.Label), Contains.Item("state_limit"));
        }

        [TestCaseSource(nameof(Samples))]
        public void Sample_StatusMatchesManifest(Sample s)
        {
            SolveResult r = Run(s);
            Assert.AreEqual(ExpectedStatus(s.Expected), r.Status, s.Label);
        }

        [TestCaseSource(nameof(Samples))]
        public void Sample_SolvableStepsMatchGolden(Sample s)
        {
            if (s.Expected != "solvable")
            {
                Assert.Pass();
            }

            Assert.AreNotEqual(-1, s.Steps, s.Label + " needs steps");
            Assert.AreEqual(s.Steps, Run(s).Path.Count, s.Label);
        }

        [TestCaseSource(nameof(Samples))]
        public void Sample_UnsolvableReasonMatchesMapping(Sample s)
        {
            if (s.Expected != "unsolvable")
            {
                Assert.Pass();
            }

            UnsolvableReason expected = s.Label == "unreachable_goal" ? UnsolvableReason.UnreachableGoal : UnsolvableReason.PuzzleDeadlock;
            Assert.AreEqual(expected, Run(s).UnsolvableReason, s.Label);
        }

        [Test]
        public void StateLimit_ReportsStateLimitExceeded()
        {
            Sample s = Manifest().First(x => x.Label == "state_limit");
            SolveResult r = Run(s);
            Assert.AreEqual(UnknownReason.StateLimitExceeded, r.UnknownReason);
            Assert.AreNotEqual(SolveStatus.Unsolvable, r.Status);
        }

        [Test]
        public void StateLimit_SameDungeonSolvesWithDefaultLimit()
        {
            SolveResult r = DungeonSolver.Solve(Load("state_limit.json"), new SolverOptions(), NewClock());
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
        }

        [Test]
        public void TimeLimit_ExceededReturnsUnknown()
        {
            var options = new SolverOptions { TimeLimit = TimeSpan.FromMilliseconds(1) };
            SolveResult r = DungeonSolver.Solve(Load("state_limit.json"), options, new TickingClock());
            Assert.AreEqual(SolveStatus.Unknown, r.Status);
            Assert.AreEqual(UnknownReason.TimeLimitExceeded, r.UnknownReason);
        }

        [Test]
        public void UnsupportedHookPoint_ReturnsUnsupportedEntity()
        {
            SolveResult r = Run(Manifest().First(x => x.Label == "unsupported_hook"));
            Assert.AreEqual(UnknownReason.UnsupportedEntity, r.UnknownReason);
        }

        [Test]
        public void InvalidInput_ReturnsUnknownInvalidInput()
        {
            DungeonData d = Load("basic_key.json");
            d.Rooms[0].Tiles = null;
            SolveResult r = DungeonSolver.Solve(d, new SolverOptions(), NewClock());
            Assert.AreEqual(SolveStatus.Unknown, r.Status);
            Assert.AreEqual(UnknownReason.InvalidInput, r.UnknownReason);

            r = DungeonSolver.Solve(null, new SolverOptions(), NewClock());
            Assert.AreEqual(UnknownReason.InvalidInput, r.UnknownReason);
        }

        [TestCaseSource(nameof(Samples))]
        public void Determinism_SameInputSamePathAndStates(Sample s)
        {
            SolveResult a = Run(s);
            SolveResult b = Run(s);
            Assert.AreEqual(a.Status, b.Status);
            Assert.AreEqual(a.StatesExplored, b.StatesExplored);
            Assert.AreEqual(a.Path, b.Path);
        }

        [TestCaseSource(nameof(Samples))]
        public void Replay_SolvablePathReachesGoal(Sample s)
        {
            if (s.Expected != "solvable")
            {
                Assert.Pass();
            }

            SolveResult r = Run(s);
            Assert.IsTrue(DungeonSolver.Replay(Load(s.File), r.Path), s.Label);
            // 경로 한 칸을 빼면 목표에 닿지 않는다(최단 경로).
            Assert.IsFalse(DungeonSolver.Replay(Load(s.File), r.Path.Take(r.Path.Count - 1).ToList()), s.Label);
        }

        [Test]
        public void Replay_InvalidMoveFails()
        {
            // 벽 방향으로 이동하는 경로는 무효다.
            Assert.IsFalse(DungeonSolver.Replay(Load("basic_key.json"), new List<MoveDirection> { MoveDirection.Up }));
        }

        [TestCaseSource(nameof(Samples))]
        public void OrderIndependence_ReversedListsSameResult(Sample s)
        {
            DungeonData d = Load(s.File);
            DungeonData r = Load(s.File);
            r.Rooms.Reverse();
            foreach (RoomData room in r.Rooms)
            {
                room.Entities.Reverse();
            }

            var options = new SolverOptions();
            if (s.MaxStates > 0)
            {
                options.MaxStates = s.MaxStates;
            }

            SolveResult a = DungeonSolver.Solve(d, options, NewClock());
            SolveResult b = DungeonSolver.Solve(r, options, NewClock());
            Assert.AreEqual(a.Status, b.Status, s.Label);
            Assert.AreEqual(a.Path.Count, b.Path.Count, s.Label);
            Assert.AreEqual(a.StatesExplored, b.StatesExplored, s.Label);
        }
    }
}
