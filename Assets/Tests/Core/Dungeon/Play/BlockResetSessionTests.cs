using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Tests.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>docs/specs/m4-1-play-ux.md §4.2(세션 상호작용, 이벤트, 기록, 클리어 증명 URDLF), §5 조건 3.</summary>
    public class BlockResetSessionTests
    {
        private static DungeonSession NewSession(bool withReset = true)
        {
            SessionCreateResult r = DungeonSession.Create(BlockResetSolverTests.Corridor(withReset));
            Assert.IsNotNull(r.Session, r.Error.ToString());
            return r.Session;
        }

        private static void Do(DungeonSession s, params MoveDirection[] actions)
        {
            foreach (MoveDirection a in actions)
            {
                Assert.IsTrue(s.TryAct(a), "action " + a + " was rejected");
            }
        }

        // 블록을 서쪽으로 두 번 밀고(블록 (4,1), 플레이어 (5,1)) 위 주머니 (5,0)로 올라가 열쇠를 줍는다.
        private static readonly MoveDirection[] ToTheKey =
        {
            MoveDirection.Left, MoveDirection.Left, MoveDirection.Left, MoveDirection.Up
        };

        [Test]
        public void CanInteract_FollowsTheContactRule()
        {
            DungeonSession s = NewSession();
            Assert.IsFalse(s.CanInteract, "start is far from the pillar");
            Do(s, MoveDirection.Left);
            Assert.IsFalse(s.CanInteract, "diagonal is not contact");
            Do(s, ToTheKey.Skip(1).ToArray());
            Assert.AreEqual(5, s.X);
            Assert.AreEqual(0, s.Y);
            Assert.IsTrue(s.CanInteract, "left of the pillar");
        }

        [Test]
        public void TryInteract_ReturnsTheBlock_EmitsEvents_AndRecordsTheAction()
        {
            DungeonSession s = NewSession();
            Do(s, ToTheKey);
            Assert.AreEqual(new CellRef("r1", 4, 1), s.BlockPosition("b1"));
            int moves = s.MoveCount;

            InteractResult r = s.TryInteract();
            Assert.IsTrue(r.Performed);
            Assert.IsFalse(r.PlayerDisplaced);
            Assert.AreEqual(new CellRef("r1", 6, 1), s.BlockPosition("b1"), "back to the file's initial cell");
            Assert.IsTrue(r.Events.Any(e => e.Type == SessionEventType.BlocksReset && e.RoomId == "r1"));
            SessionEvent pushed = r.Events.Single(e => e.Type == SessionEventType.BlockPushed);
            Assert.AreEqual("b1", pushed.EntityId);
            Assert.AreEqual(new CellRef("r1", 4, 1), pushed.From);
            Assert.AreEqual(new CellRef("r1", 6, 1), pushed.To);
            Assert.AreEqual(moves + 1, s.MoveCount);
            Assert.AreEqual(MoveDirection.Interact, s.History.Last());
            Assert.AreEqual(s.History.Count, s.MoveCount);
        }

        [Test]
        public void TryInteract_IsANoOp_WhenNotTouching_OrNothingChanges_AndLeavesNoRecord()
        {
            DungeonSession s = NewSession();
            InteractResult far = s.TryInteract();
            Assert.IsFalse(far.Performed);
            Assert.AreEqual(0, far.Events.Count);
            Assert.AreEqual(0, s.History.Count);
            Assert.AreEqual(0, s.MoveCount);

            Do(s, ToTheKey);
            Assert.IsTrue(s.TryInteract().Performed);
            int count = s.MoveCount;
            InteractResult again = s.TryInteract();
            Assert.IsFalse(again.Performed, "the block is already at its initial cell");
            Assert.AreEqual(count, s.MoveCount);
        }

        [Test]
        public void TryInteract_DisplacesThePlayer_WhenStandingOnTheBlocksInitialCell()
        {
            DungeonSession s = NewSession();
            Do(s, MoveDirection.Left, MoveDirection.Left); // 블록을 (5,1)로 밀고 플레이어는 (6,1), 블록의 초기 칸이다
            Assert.AreEqual(6, s.X);
            Assert.IsTrue(s.CanInteract);
            InteractResult r = s.TryInteract();
            Assert.IsTrue(r.Performed);
            Assert.IsTrue(r.PlayerDisplaced);
            SessionEvent moved = r.Events.Single(e => e.Type == SessionEventType.PlayerDisplaced);
            Assert.AreEqual(new CellRef("r1", 6, 1), moved.From);
            Assert.AreEqual(new CellRef("r1", 5, 1), moved.To);
            Assert.AreEqual(5, s.X);
            Assert.AreEqual(1, s.Y);
            Assert.AreEqual(new CellRef("r1", 6, 1), s.BlockPosition("b1"));
        }

        [Test]
        public void TryMove_RejectsInteract_AndDoesNotRecordIt()
        {
            DungeonSession s = NewSession();
            Do(s, ToTheKey);
            int count = s.History.Count;
            Assert.IsFalse(s.TryMove(MoveDirection.Interact).Moved);
            Assert.AreEqual(count, s.History.Count);
        }

        [Test]
        public void Restart_ClearsTheInteractionRecord_AndTheBlocksGoBack()
        {
            DungeonSession s = NewSession();
            Do(s, ToTheKey);
            Do(s, MoveDirection.Interact);
            s.Restart();
            Assert.AreEqual(0, s.History.Count);
            Assert.AreEqual(0, s.MoveCount);
            Assert.AreEqual(new CellRef("r1", 6, 1), s.BlockPosition("b1"));
        }

        // ---- 솔버 경로와 재생 ----

        [Test]
        public void SolverPath_ReplaysThroughTheSession_AndClears()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            DungeonSession s = DungeonSession.Create(d).Session;
            foreach (MoveDirection a in solved.Path)
            {
                Assert.IsTrue(s.TryAct(a), "the session rejected " + a + " that the solver allowed");
            }

            Assert.IsTrue(s.IsCleared);
            Assert.AreEqual(solved.Path.Count, s.MoveCount);
            CollectionAssert.AreEqual(solved.Path, new List<MoveDirection>(s.History));
        }

        // ---- 클리어 증명 URDLF ----

        private static ClearProof ProofOfTheSolution(DungeonData d)
        {
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            return ClearProof.FromMoves(solved.Path);
        }

        [Test]
        public void ClearProof_EncodesInteractAsF_AndRoundTripsThroughJson()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            ClearProof proof = ProofOfTheSolution(d);
            StringAssert.Contains("F", proof.Moves);
            Assert.AreEqual(1, proof.Moves.Count(c => c == 'F'));
            ClearProof back;
            ProofReadError error;
            Assert.IsTrue(ClearProofJson.TryRead(ClearProofJson.Write(proof), out back, out error), error.ToString());
            Assert.AreEqual(proof.Moves, back.Moves);
            List<MoveDirection> decoded;
            Assert.IsTrue(back.TryDecode(out decoded));
            Assert.AreEqual(MoveDirection.Interact, decoded.Single(m => m == MoveDirection.Interact));
        }

        [Test]
        public void ClearProof_FromSession_IncludesTheInteraction()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            DungeonSession s = DungeonSession.Create(d).Session;
            Do(s, solved.Path.ToArray());
            ClearProof proof = ClearProof.FromSession(s);
            Assert.IsNotNull(proof);
            Assert.AreEqual(ClearProof.FromMoves(solved.Path).Moves, proof.Moves);
        }

        [Test]
        public void Verifier_AcceptsTheProofWithF_AndRejectsTheSameMovesWithoutIt()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            ClearProof proof = ProofOfTheSolution(d);
            Assert.IsTrue(ClearProofVerifier.Verify(d, proof).Valid);

            ClearProof withoutF = new ClearProof { Moves = proof.Moves.Replace("F", string.Empty) };
            ProofResult r = ClearProofVerifier.Verify(d, withoutF);
            Assert.IsFalse(r.Valid, "the block is wedged in front of the door without the reset");
        }

        [Test]
        public void Verifier_RejectsAnFThatDoesNothing_AsMoveBlocked()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            ProofResult r = ClearProofVerifier.Verify(d, new ClearProof { Moves = "F" });
            Assert.IsFalse(r.Valid);
            Assert.AreEqual(ProofFailure.MoveBlocked, r.Reason);
            Assert.AreEqual(0, r.Index);
        }

        [Test]
        public void Verifier_RejectsAnFAfterTheClear_AsTrailingMoves()
        {
            DungeonData d = BlockResetSolverTests.Corridor(true);
            ClearProof proof = ProofOfTheSolution(d);
            ProofResult r = ClearProofVerifier.Verify(d, new ClearProof { Moves = proof.Moves + "F" });
            Assert.IsFalse(r.Valid);
            Assert.AreEqual(ProofFailure.TrailingMoves, r.Reason);
        }

        [Test]
        public void ClearProof_StillRejectsCharactersOutsideURDLF()
        {
            List<MoveDirection> moves;
            Assert.IsFalse(new ClearProof { Moves = "URX" }.TryDecode(out moves));
            Assert.IsFalse(new ClearProof { Moves = "urdlf" }.TryDecode(out moves), "lower case is not accepted");
            Assert.IsTrue(new ClearProof { Moves = "URDLF" }.TryDecode(out moves));
            Assert.AreEqual(5, moves.Count);
        }

        [Test]
        public void OldProofsWithoutF_AreUnaffected()
        {
            // F를 쓰지 않는 기존 증명(이동만)은 그대로 유효해야 한다: 리셋 없는 던전의 솔버 경로.
            DungeonData d = PlayFiles.LoadSolverSample("bomb_wall.json");
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            ClearProof proof = ClearProof.FromMoves(solved.Path);
            Assert.IsFalse(proof.Moves.Contains("F"));
            Assert.IsTrue(ClearProofVerifier.Verify(d, proof).Valid);
        }

        // 두 방: r1에는 블록 b1과 기둥, r2에는 블록 b2만 있다. 링크 r1(1,3) <-> r2(1,1).
        private const string TwoRooms = @"{
  ""schemaVersion"": 1, ""id"": ""d-2r"", ""name"": ""two rooms"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [
    { ""id"": ""r1"", ""size"": { ""w"": 5, ""h"": 5 }, ""tiles"": [ ""#####"", ""#...#"", ""#...#"", ""#...#"", ""#####"" ],
      ""entities"": [ { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [2, 2] }, { ""id"": ""p1"", ""type"": ""block_reset"", ""pos"": [3, 2] } ] },
    { ""id"": ""r2"", ""size"": { ""w"": 5, ""h"": 5 }, ""tiles"": [ ""#####"", ""#...#"", ""#...#"", ""#...#"", ""#####"" ],
      ""entities"": [ { ""id"": ""b2"", ""type"": ""push_block"", ""pos"": [2, 2] } ] } ],
  ""links"": [ { ""from"": { ""room"": ""r1"", ""pos"": [1, 3] }, ""to"": { ""room"": ""r2"", ""pos"": [1, 1] } } ],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 1] },
  ""goal"": { ""room"": ""r2"", ""pos"": [3, 3], ""type"": ""exit"" }
}";

        [Test]
        public void Reset_OnlyAffectsTheRoomItStandsIn()
        {
            DungeonLoadResult lr = DungeonLoader.Load(TwoRooms);
            Assert.IsTrue(lr.Success, string.Join("; ", lr.ValidationErrors.Select(e => e.ToString())));
            DungeonSession s = DungeonSession.Create(lr.Data).Session;
            // r1 (1,1) -> 아래 두 번: (1,3)은 링크라 r2 (1,1)로 넘어간다.
            Do(s, MoveDirection.Down, MoveDirection.Down);
            Assert.AreEqual("r2", s.RoomId);
            // r2에서 블록 b2를 아래로 민다: (2,1)에서 아래로.
            Do(s, MoveDirection.Right, MoveDirection.Down);
            Assert.AreEqual(new CellRef("r2", 2, 3), s.BlockPosition("b2"));
            // 다시 링크 칸 (1,1)로 돌아가 r1 (1,3)으로 넘어간다.
            Do(s, MoveDirection.Up, MoveDirection.Left);
            Assert.AreEqual("r1", s.RoomId);
            // r1에서 블록 b1을 아래로 밀어 기둥 (3,2) 옆 (2,2)에 선다.
            Do(s, MoveDirection.Up, MoveDirection.Up, MoveDirection.Right, MoveDirection.Down);
            Assert.AreEqual(new CellRef("r1", 2, 3), s.BlockPosition("b1"));
            Assert.IsTrue(s.CanInteract);

            InteractResult r = s.TryInteract();
            Assert.IsTrue(r.Performed);
            Assert.AreEqual(new CellRef("r1", 2, 2), s.BlockPosition("b1"), "this room's block returned");
            Assert.AreEqual(new CellRef("r2", 2, 3), s.BlockPosition("b2"), "the other room's block is untouched");
            Assert.AreEqual("r1", r.Events.Single(e => e.Type == SessionEventType.BlocksReset).RoomId);
            Assert.AreEqual(1, r.Events.Count(e => e.Type == SessionEventType.BlockPushed), "only the block of this room moved");
        }
    }
}
