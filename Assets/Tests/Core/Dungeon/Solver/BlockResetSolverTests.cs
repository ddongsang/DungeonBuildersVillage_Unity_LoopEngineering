using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Solver
{
    /// <summary>docs/specs/_archive/m4-1-play-ux.md §4.2(솔버 상호작용 전이), §5 조건 2, §6 솔버 샘플.</summary>
    public class BlockResetSolverTests
    {
        // 한 줄 복도. 열쇠는 위쪽 주머니(5,0)에 있고 문(2,1)과 목표(1,1)는 서쪽에 있다.
        // 블록(6,1)을 서쪽으로 두 번 밀어야 (5,1)에 설 수 있는데, 그러면 블록이 (4,1)에서 문 앞에 끼어 목표로 못 간다.
        // 기둥(4,0)이 있으면 열쇠 주머니 (5,0)에서 F로 블록을 (6,1)로 되돌려 길을 연다.
        // 기둥은 블록의 초기 칸(6,1)과 인접하지 않는다(인접하면 검증이 거부한다).
        private const string CorridorTemplate = @"{
  ""schemaVersion"": 1, ""id"": ""d-reset"", ""name"": ""reset corridor"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ {
    ""id"": ""r1"", ""size"": { ""w"": 10, ""h"": 3 },
    ""tiles"": [ ""####..####"", ""#........#"", ""##########"" ],
    ""entities"": [
      { ""id"": ""d1"", ""type"": ""door_locked"", ""pos"": [2, 1], ""params"": { ""lock"": ""key_small"" } },
      { ""id"": ""k1"", ""type"": ""key_small"", ""pos"": [5, 0] },
      { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [6, 1] }__RESET__
    ]
  } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [8, 1] },
  ""goal"": { ""room"": ""r1"", ""pos"": [1, 1], ""type"": ""exit"" }
}";

        internal static string CorridorJson(bool withReset, int resetX = 4, int resetY = 0)
        {
            return CorridorTemplate.Replace("__RESET__",
                withReset ? ",\n      { \"id\": \"p1\", \"type\": \"block_reset\", \"pos\": [" + resetX + ", " + resetY + "] }" : string.Empty);
        }

        internal static DungeonData Corridor(bool withReset)
        {
            DungeonLoadResult r = DungeonLoader.Load(CorridorJson(withReset));
            Assert.IsTrue(r.Success, string.Join("; ", r.ReadErrors.Select(e => e.ToString())) + string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        private static SolveResult Solve(DungeonData d)
        {
            return DungeonSolver.Solve(d, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        }

        // ---- 솔버 ----

        [Test]
        public void WithoutTheReset_TheCorridorIsAPuzzleDeadlock()
        {
            SolveResult r = Solve(Corridor(false));
            Assert.AreEqual(SolveStatus.Unsolvable, r.Status);
            Assert.AreEqual(UnsolvableReason.PuzzleDeadlock, r.UnsolvableReason);
        }

        [Test]
        public void WithTheReset_TheCorridorIsSolvable_AndThePathPressesFOnceBesideThePillar()
        {
            DungeonData d = Corridor(true);
            SolveResult r = Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            Assert.AreEqual(1, r.Path.Count(m => m == PlayAction.Interact), "exactly one reset is needed");
            Assert.IsTrue(DungeonSolver.Replay(d, r.Path));
            Assert.IsFalse(DungeonSolver.Replay(d, r.Path.Where(m => m != PlayAction.Interact).ToList()),
                "without pressing F the same moves do not clear it");
            // 어떤 최단 해답이든 블록을 두 번 이상 밀고 기둥 옆(열쇠 주머니 (5,0) 또는 기둥 아래 (4,1))에서 F를 누른다. 길이는 10이다.
            Assert.AreEqual(10, r.Path.Count, "actual: " + string.Join(",", r.Path));
        }
        [Test]
        public void Solver_IsDeterministic_WithTheReset()
        {
            DungeonData d = Corridor(true);
            SolveResult a = Solve(d);
            SolveResult b = Solve(d);
            CollectionAssert.AreEqual(a.Path, b.Path);
            Assert.AreEqual(a.StatesExplored, b.StatesExplored);
        }

        [Test]
        public void ReplayRejectsInteractWhenNotTouchingThePillar()
        {
            DungeonData d = Corridor(true);
            Assert.IsFalse(DungeonSolver.Replay(d, new List<PlayAction> { PlayAction.Interact }), "start (8,1) is far from the pillar (4,0)");
        }

        // ---- PuzzleModel 직접 ----

        private static PuzzleModel Model(bool withReset)
        {
            return new PuzzleModel(Corridor(withReset));
        }

        private static int[] Walk(PuzzleModel m, int[] s, params MoveDirection[] moves)
        {
            foreach (MoveDirection d in moves)
            {
                s = m.TryStep(s, d);
                Assert.IsNotNull(s, "move " + d + " failed");
            }

            return s;
        }

        private static readonly MoveDirection[] ToTheKey =
        {
            MoveDirection.Left, MoveDirection.Left, MoveDirection.Left, MoveDirection.Up
        };

        [Test]
        public void CanInteract_IsContactOnly_FourNeighboursNotDiagonals()
        {
            PuzzleModel m = Model(true);
            int[] s = m.Initial();
            Assert.IsFalse(m.CanInteract(s), "far away");
            // (5,1)은 기둥 (4,0)과 대각선이다.
            s = Walk(m, s, MoveDirection.Left, MoveDirection.Left, MoveDirection.Left);
            Assert.AreEqual(5, m.XOfState(s));
            Assert.AreEqual(1, m.YOfState(s));
            Assert.IsFalse(m.CanInteract(s), "diagonal is not contact");
            // 위로 올라가 (5,0)에 서면 기둥 바로 오른쪽이다.
            s = Walk(m, s, MoveDirection.Up);
            Assert.AreEqual(0, m.YOfState(s));
            Assert.IsTrue(m.CanInteract(s), "directly beside the pillar");
        }

        [Test]
        public void Interact_WithoutAPillar_OrWhenNothingChanged_IsRejected()
        {
            PuzzleModel noReset = Model(false);
            Assert.IsNull(noReset.Apply(noReset.Initial(), PlayAction.Interact));

            PuzzleModel m = Model(true);
            // 블록을 서쪽으로 밀어 둔 뒤 (5,0)에 올라서면 기둥 (4,0) 옆에서 접촉한다.
            int[] s = Walk(m, m.Initial(), ToTheKey);
            Assert.IsTrue(m.CanInteract(s));
            int[] reset = m.Apply(s, PlayAction.Interact);
            Assert.IsNotNull(reset, "the block was pushed away, so it returns");
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(reset, 0));
            Assert.IsNull(m.Apply(reset, PlayAction.Interact), "already at the initial cell: no change, no action");
        }

        [Test]
        public void Interact_ReturnsTheBlock_AndLeavesThePlayerAndOtherStateAlone()
        {
            PuzzleModel m = Model(true);
            int[] s = Walk(m, m.Initial(), ToTheKey);
            int xBefore = m.XOfState(s), yBefore = m.YOfState(s);
            int smallBefore = m.SmallKeysOf(s);
            int[] r = m.Apply(s, PlayAction.Interact);
            Assert.AreEqual(xBefore, m.XOfState(r), "the player never moves");
            Assert.AreEqual(yBefore, m.YOfState(r));
            Assert.AreEqual(smallBefore, m.SmallKeysOf(r), "the key stays picked up");
        }

        [Test]
        public void ThePlayerCannotWalkIntoThePillar()
        {
            PuzzleModel m = Model(true);
            int[] s = Walk(m, m.Initial(), ToTheKey); // (5,0), 기둥 (4,0)은 왼쪽
            Assert.IsNull(m.TryStep(s, MoveDirection.Left), "the pillar is not passable");
        }

        // ---- 플레이어는 옮겨지지 않는다 ----

        [Test]
        public void TheValidator_RejectsAPillarNextToABlocksInitialCell()
        {
            // 기둥 (6,0)은 블록의 초기 칸 (6,1) 바로 위다.
            DungeonLoadResult r = DungeonLoader.Load(CorridorJson(true, 6, 0));
            Assert.IsFalse(r.Success);
            Assert.IsTrue(r.ValidationErrors.Any(e => e.Code == ValidationCode.InvalidBlockResetPlacement), "adjacent to the block's initial cell");
        }

        [Test]
        public void AValidatedDungeon_HasThePillarAwayFromEveryBlocksInitialCell()
        {
            // F를 누를 수 있는 칸은 기둥의 4방향 이웃이다. 기둥이 블록의 초기 칸과 인접하지 않으면 그 칸들은 블록의 초기 칸이 아니라서,
            // 플레이어가 돌아올 블록 위에 서 있는 일이 없다.
            var m = new PuzzleModel(Corridor(true));
            int[] s = m.Initial();
            int pillar = m.ResetCellOf(s);
            for (int b = 0; b < m.BlockCount; b++)
            {
                int block = m.BlockInitialCell(b);
                int distance = Math.Abs(PuzzleModel.CellX(pillar) - PuzzleModel.CellX(block)) + Math.Abs(PuzzleModel.CellY(pillar) - PuzzleModel.CellY(block));
                Assert.AreNotEqual(1, distance, "block " + b);
            }
        }

        [Test]
        public void Defense_WhenUnvalidatedDataHasThePlayerOnAReturningBlocksCell_TheResetIsNotPerformed()
        {
            // 검증 없이 읽은 데이터(기둥 (6,0)이 블록 초기 칸 (6,1) 위): 블록을 한 번 밀면 플레이어가 (6,1)에 선다.
            DungeonData d;
            List<ReadError> errors;
            Assert.IsTrue(DungeonReader.TryRead(CorridorJson(true, 6, 0), out d, out errors));
            var m = new PuzzleModel(d);
            int[] s = Walk(m, m.Initial(), MoveDirection.Left, MoveDirection.Left);
            Assert.AreEqual(6, m.XOfState(s));
            Assert.AreEqual(1, m.YOfState(s));
            Assert.IsTrue(m.CanInteract(s));
            Assert.IsNull(m.Apply(s, PlayAction.Interact), "the reset is refused; the player is never moved");
        }

        [Test]
        public void PlayAction_SeparatesMovesFromInteract_AndNeverThrowsOnUndefinedValues()
        {
            Assert.IsTrue(PlayAction.Up.IsMove());
            Assert.IsTrue(PlayAction.Left.IsMove());
            Assert.IsFalse(PlayAction.Interact.IsMove());
            Assert.IsFalse(((PlayAction)9).IsMove());
            Assert.AreEqual(MoveDirection.Right, PlayAction.Right.ToDirection());
            Assert.AreEqual(PlayAction.Down, PlayActions.From(MoveDirection.Down));
            Assert.Throws<InvalidOperationException>(() => PlayAction.Interact.ToDirection());
            PuzzleModel m = Model(true);
            Assert.IsNull(m.Apply(m.Initial(), (PlayAction)9), "an undefined action never throws");
        }

        // 한 줄 방: 기둥 (1,0) 바로 아래 (1,1)이 시작 칸이고 블록 둘이 (2,1), (3,1)에 있다.
        // 기둥 (1,0)은 블록 (2,1)과 대각선이라 인접하지 않는다.
        private const string TwoBlocks = @"{
  ""schemaVersion"": 1, ""id"": ""d-two"", ""name"": ""two blocks"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 5, ""h"": 3 }, ""tiles"": [ ""#.###"", ""#...#"", ""#####"" ],
    ""entities"": [ { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [2, 1] }, { ""id"": ""b2"", ""type"": ""push_block"", ""pos"": [3, 1] },
                    { ""id"": ""p1"", ""type"": ""block_reset"", ""pos"": [1, 0] } ] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 1] },
  ""goal"": { ""room"": ""r1"", ""pos"": [3, 1], ""type"": ""exit"" }
}";

        [Test]
        public void Reset_WhenTwoBlocksHaveSwappedCells_ReturnsBothSimultaneously()
        {
            DungeonLoadResult lr = DungeonLoader.Load(TwoBlocks);
            Assert.IsTrue(lr.Success, string.Join("; ", lr.ValidationErrors.Select(e => e.ToString())));
            var m = new PuzzleModel(lr.Data);
            int[] s = (int[])m.Initial().Clone();
            int i1 = Array.FindIndex(s, 6, v => v == m.BlockCell(s, 0));
            int i2 = Array.FindIndex(s, 6, v => v == m.BlockCell(s, 1));
            int c1 = s[i1], c2 = s[i2];
            s[i1] = c2; // 블록 둘이 서로의 초기 칸에 있다.
            s[i2] = c1;
            Assert.IsTrue(m.CanInteract(s), "the player stands under the pillar");
            int[] r = m.Apply(s, PlayAction.Interact);
            Assert.IsNotNull(r, "simultaneous return does not collide");
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(r, 0));
            Assert.AreEqual(m.BlockInitialCell(1), m.BlockCell(r, 1));
            Assert.AreEqual(m.XOfState(s), m.XOfState(r), "the player stays where she stands");
            Assert.AreEqual(m.YOfState(s), m.YOfState(r));
        }
    }
}
