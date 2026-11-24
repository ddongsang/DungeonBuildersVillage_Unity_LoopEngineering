using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Tests.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-editor.md §4.3, §5 조건 5~6.</summary>
    public class ClearProofTests
    {
        private static DungeonData Open(string key)
        {
            string[] parts = key.Split(':');
            return parts[0] == "solver" ? PlayFiles.LoadSolverSample(parts[1]) : PlayFiles.LoadContent(parts[1]);
        }

        private static ClearProof SolverProof(DungeonData d, out List<PlayAction> path)
        {
            SolveResult solved = PlayFiles.Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            path = solved.Path;
            return ClearProof.FromMoves(solved.Path);
        }

        // ---- 검증기 ----

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void SolverPath_AsProof_IsValid(string key)
        {
            DungeonData d = Open(key);
            List<PlayAction> path;
            ClearProof proof = SolverProof(d, out path);
            ProofResult r = ClearProofVerifier.Verify(d, proof);
            Assert.IsTrue(r.Valid, r.Reason + " @" + r.Index);
            Assert.AreEqual(ProofFailure.None, r.Reason);
            Assert.AreEqual(path.Count, r.Index);
        }

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void ValidProof_ImpliesSolverIsNotUnsolvable(string key)
        {
            DungeonData d = Open(key);
            List<PlayAction> path;
            ClearProof proof = SolverProof(d, out path);
            Assert.IsTrue(ClearProofVerifier.Verify(d, proof).Valid);
            Assert.AreNotEqual(SolveStatus.Unsolvable, PlayFiles.Solve(d).Status);
        }

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void Truncated_IsNotCleared(string key)
        {
            DungeonData d = Open(key);
            List<PlayAction> path;
            SolverProof(d, out path);
            if (path.Count < 2)
            {
                Assert.Pass("path too short to truncate");
            }

            ProofResult r = ClearProofVerifier.Verify(d, ClearProof.FromMoves(path.GetRange(0, path.Count - 1)));
            Assert.IsFalse(r.Valid);
            Assert.AreEqual(ProofFailure.NotCleared, r.Reason);
        }

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void ExtraMoveAfterClear_IsTrailingMoves(string key)
        {
            DungeonData d = Open(key);
            List<PlayAction> path;
            SolverProof(d, out path);
            var longer = new List<PlayAction>(path) { PlayAction.Up };
            ProofResult r = ClearProofVerifier.Verify(d, ClearProof.FromMoves(longer));
            Assert.IsFalse(r.Valid);
            Assert.AreEqual(ProofFailure.TrailingMoves, r.Reason);
            Assert.AreEqual(path.Count, r.Index);
        }

        [TestCaseSource(typeof(DungeonSessionTests), nameof(DungeonSessionTests.ReplayFiles))]
        public void BlockedFirstMove_IsMoveBlocked(string key)
        {
            DungeonData d = Open(key);
            foreach (MoveDirection dir in new[] { MoveDirection.Up, MoveDirection.Right, MoveDirection.Down, MoveDirection.Left })
            {
                DungeonSession s = DungeonSession.Create(d).Session;
                if (s.TryMove(dir).Moved)
                {
                    continue;
                }

                ProofResult r = ClearProofVerifier.Verify(d, ClearProof.FromMoves(new[] { PlayActions.From(dir) }));
                Assert.IsFalse(r.Valid);
                Assert.AreEqual(ProofFailure.MoveBlocked, r.Reason);
                Assert.AreEqual(0, r.Index);
                return;
            }

            Assert.Pass("no blocked direction at the start cell");
        }

        [Test]
        public void MalformedProofs_AreInvalidProof()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, null).Reason);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, new ClearProof { Moves = null }).Reason);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, new ClearProof { Moves = "" }).Reason);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, new ClearProof { Moves = "RRX" }).Reason);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, new ClearProof { Moves = "rr" }).Reason);
            Assert.AreEqual(ProofFailure.InvalidProof, ClearProofVerifier.Verify(d, new ClearProof { Moves = new string('R', ClearProof.MaxMoves + 1) }).Reason);
        }

        [Test]
        public void InvalidDungeon_IsReported()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            d.Rooms.Clear();
            ProofResult r = ClearProofVerifier.Verify(d, new ClearProof { Moves = "R" });
            Assert.AreEqual(ProofFailure.InvalidDungeon, r.Reason);
            Assert.AreEqual(ProofFailure.InvalidDungeon, ClearProofVerifier.Verify(null, new ClearProof { Moves = "R" }).Reason);
        }

        [TestCaseSource(typeof(ClearProofTests), nameof(UnsolvableFiles))]
        public void UnsolvableDungeons_NeverGetAValidProof(string file)
        {
            DungeonData d = PlayFiles.LoadSolverSample(file);
            for (int seed = 1; seed <= 400; seed++)
            {
                var moves = new List<PlayAction>(PlayFiles.RandomMoves(seed, 1 + seed % 60).Select(PlayActions.From));
                Assert.IsFalse(ClearProofVerifier.Verify(d, ClearProof.FromMoves(moves)).Valid, file + " seed " + seed);
            }
        }

        public static IEnumerable<string> UnsolvableFiles()
        {
            return PlayFiles.UnsolvableSolverSamples();
        }

        // ---- 세션에서 만들기 ----

        [Test]
        public void FromSession_OnlyWhenCleared()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            DungeonSession s = DungeonSession.Create(d).Session;
            Assert.IsNull(ClearProof.FromSession(s));
            Assert.IsNull(ClearProof.FromSession(null));
            foreach (PlayAction m in PlayFiles.Solve(d).Path)
            {
                Assert.IsTrue(s.TryAct(m));
            }

            ClearProof p = ClearProof.FromSession(s);
            Assert.IsNotNull(p);
            Assert.IsTrue(ClearProofVerifier.Verify(d, p).Valid);
            Assert.AreEqual(s.History.Count, p.Moves.Length);
        }

        [Test]
        public void EditingTheDungeon_InvalidatesTheProof()
        {
            DungeonEditor e = EditUtil.New();
            ClearProof proof = ClearProof.FromMoves(e.Solve(new SolverOptions(), EditUtil.Clock()).Path);
            Assert.IsTrue(ClearProofVerifier.Verify(e.Snapshot(), proof).Valid);
            // 목표로 가는 길을 모두 막는다: 증명이 자동으로 무효가 된다.
            e.SetTile("r1", 8, 6, '#');
            e.SetTile("r1", 9, 5, '#');
            Assert.IsFalse(ClearProofVerifier.Verify(e.Snapshot(), proof).Valid);
            e.Undo();
            e.Undo();
            Assert.IsTrue(ClearProofVerifier.Verify(e.Snapshot(), proof).Valid);
        }

        // ---- JSON ----

        [Test]
        public void Json_RoundTrips()
        {
            ClearProof p = ClearProof.FromMoves(new[] { PlayAction.Right, PlayAction.Down, PlayAction.Left, PlayAction.Up });
            string json = ClearProofJson.Write(p);
            Assert.AreEqual(json, ClearProofJson.Write(p));
            ClearProof back;
            ProofReadError err;
            Assert.IsTrue(ClearProofJson.TryRead(json, out back, out err), err.ToString());
            Assert.AreEqual(ProofReadError.None, err);
            Assert.AreEqual("RDLU", back.Moves);
            Assert.AreEqual(1, back.SchemaVersion);
        }

        [Test]
        public void Json_AcceptsCompactAndReorderedFormsAndWhitespace()
        {
            ClearProof p;
            ProofReadError err;
            Assert.IsTrue(ClearProofJson.TryRead("{\"moves\":\"UD\",\"schemaVersion\":1}", out p, out err), err.ToString());
            Assert.AreEqual("UD", p.Moves);
            Assert.IsTrue(ClearProofJson.TryRead("  \r\n\t{ \"schemaVersion\" : 1 , \"moves\" : \"L\" }\n ", out p, out err), err.ToString());
            Assert.AreEqual("L", p.Moves);
        }

        public static IEnumerable<TestCaseData> BadJson()
        {
            yield return new TestCaseData(null, ProofReadError.InvalidJson).SetName("null");
            yield return new TestCaseData("", ProofReadError.InvalidJson).SetName("empty");
            yield return new TestCaseData("   ", ProofReadError.InvalidJson).SetName("blank");
            yield return new TestCaseData("[]", ProofReadError.NotAnObject).SetName("array");
            yield return new TestCaseData("\"RR\"", ProofReadError.NotAnObject).SetName("string");
            yield return new TestCaseData("12", ProofReadError.NotAnObject).SetName("number");
            yield return new TestCaseData("{}", ProofReadError.MissingField).SetName("empty object");
            yield return new TestCaseData("{\"schemaVersion\":1}", ProofReadError.MissingField).SetName("no moves");
            yield return new TestCaseData("{\"moves\":\"R\"}", ProofReadError.MissingField).SetName("no version");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":5}", ProofReadError.WrongFieldType).SetName("moves number");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":null}", ProofReadError.WrongFieldType).SetName("moves null");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":[\"R\"]}", ProofReadError.WrongFieldType).SetName("moves array");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"RX\"}", ProofReadError.InvalidMoves).SetName("bad char X");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"rr\"}", ProofReadError.InvalidMoves).SetName("lowercase");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R R\"}", ProofReadError.InvalidMoves).SetName("space");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"\"}", ProofReadError.InvalidMoves).SetName("empty moves");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"\\u0052\"}", ProofReadError.InvalidMoves).SetName("escape");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"" + new string('R', ClearProof.MaxMoves + 1) + "\"}", ProofReadError.InvalidMoves).SetName("20001 moves");
            yield return new TestCaseData("{\"schemaVersion\":2,\"moves\":\"R\"}", ProofReadError.UnsupportedVersion).SetName("version 2");
            yield return new TestCaseData("{\"schemaVersion\":0,\"moves\":\"R\"}", ProofReadError.UnsupportedVersion).SetName("version 0");
            yield return new TestCaseData("{\"schemaVersion\":\"1\",\"moves\":\"R\"}", ProofReadError.WrongFieldType).SetName("version string");
            yield return new TestCaseData("{\"schemaVersion\":1.0,\"moves\":\"R\"}", ProofReadError.WrongFieldType).SetName("version float");
            yield return new TestCaseData("{\"schemaVersion\":null,\"moves\":\"R\"}", ProofReadError.WrongFieldType).SetName("version null");
            yield return new TestCaseData("{\"schemaVersion\":true,\"moves\":\"R\"}", ProofReadError.WrongFieldType).SetName("version bool");
            yield return new TestCaseData("{\"schemaVersion\":01,\"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("version leading zero");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\",\"extra\":1}", ProofReadError.UnknownField).SetName("unknown field");
            yield return new TestCaseData("{\"schemaVersion\":1,\"schemaversion\":1,\"moves\":\"R\"}", ProofReadError.UnknownField).SetName("case sensitive key");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\",\"moves\":\"L\"}", ProofReadError.DuplicateField).SetName("duplicate moves");
            yield return new TestCaseData("{\"schemaVersion\":1,\"schemaVersion\":1,\"moves\":\"R\"}", ProofReadError.DuplicateField).SetName("duplicate version");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\",}", ProofReadError.InvalidJson).SetName("trailing comma");
            yield return new TestCaseData("{\"schemaVersion\":1,,\"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("empty element");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\"} x", ProofReadError.InvalidJson).SetName("trailing text");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\"}{}", ProofReadError.InvalidJson).SetName("two objects");
            yield return new TestCaseData("{\"schemaVersion\":1, // c\n\"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("comment");
            yield return new TestCaseData("{'schemaVersion':1,'moves':'R'}", ProofReadError.InvalidJson).SetName("single quotes");
            yield return new TestCaseData("{schemaVersion:1,moves:\"R\"}", ProofReadError.InvalidJson).SetName("unquoted key");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R", ProofReadError.InvalidMoves).SetName("unterminated string");
            yield return new TestCaseData("{\"schemaVersion\":1,\"moves\":\"R\"", ProofReadError.InvalidJson).SetName("unterminated object");
            yield return new TestCaseData("{\"schemaVersion\":1 \"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("missing comma");
            yield return new TestCaseData("{\"schemaVersion\" 1,\"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("missing colon");
            yield return new TestCaseData("{", ProofReadError.InvalidJson).SetName("open brace");
            yield return new TestCaseData("{\"schemaVersion\":NaN,\"moves\":\"R\"}", ProofReadError.InvalidJson).SetName("NaN");
        }

        [TestCaseSource(nameof(BadJson))]
        public void Json_RejectsBadInput_WithoutThrowing(string json, ProofReadError expected)
        {
            ClearProof p;
            ProofReadError err;
            bool ok = false;
            Assert.DoesNotThrow(() => ok = ClearProofJson.TryRead(json, out p, out err));
            Assert.IsFalse(ok);
            Assert.IsTrue(ClearProofJson.TryRead(json, out p, out err) == false);
            Assert.AreEqual(expected, err);
            Assert.IsNull(p);
        }

        [Test]
        public void Json_RejectsOversizeInput()
        {
            string json = "{\"schemaVersion\":1,\"moves\":\"R\"," + new string(' ', ClearProof.MaxJsonBytes) + "\"x\":1}";
            ClearProof p;
            ProofReadError err;
            Assert.IsFalse(ClearProofJson.TryRead(json, out p, out err));
            Assert.AreEqual(ProofReadError.TooLarge, err);
        }

        [Test]
        public void Json_MaxMovesProofRoundTrips_AndStaysUnderSizeLimit()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < ClearProof.MaxMoves; i++)
            {
                sb.Append('R');
            }

            string json = ClearProofJson.Write(new ClearProof { Moves = sb.ToString() });
            Assert.Less(Encoding.UTF8.GetByteCount(json), ClearProof.MaxJsonBytes);
            ClearProof p;
            ProofReadError err;
            Assert.IsTrue(ClearProofJson.TryRead(json, out p, out err), err.ToString());
            Assert.AreEqual(ClearProof.MaxMoves, p.Moves.Length);
        }

        [Test]
        public void Json_RandomGarbage_NeverThrows()
        {
            const string alphabet = "{}[]\",:\\ \n01aRULDschemaVersionmoves-.eE";
            uint s = 99u;
            for (int n = 0; n < 3000; n++)
            {
                var sb = new StringBuilder();
                int len = 1 + (int)(s % 40);
                for (int i = 0; i < len; i++)
                {
                    s = s * 1664525u + 1013904223u;
                    sb.Append(alphabet[(int)((s >> 10) % (uint)alphabet.Length)]);
                }

                ClearProof p;
                ProofReadError err;
                Assert.DoesNotThrow(() => ClearProofJson.TryRead(sb.ToString(), out p, out err), sb.ToString());
            }
        }
    }
}
