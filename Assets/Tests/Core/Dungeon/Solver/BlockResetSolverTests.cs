using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Solver
{
    /// <summary>docs/specs/m4-1-play-ux.md §4.2(솔버 상호작용 전이), §5 조건 2, §6 솔버 샘플.</summary>
    public class BlockResetSolverTests
    {
        // 한 줄 복도. 열쇠는 위쪽 주머니(5,0)에 있고 문(2,1)과 목표(1,1)는 서쪽에 있다.
        // 블록(6,1)을 서쪽으로 두 번 밀어야 (5,1)에 설 수 있는데, 그러면 블록이 (4,1)에서 문 앞에 끼어 목표로 못 간다.
        // 기둥(6,0)이 있으면 열쇠를 줍고 F로 블록을 (6,1)로 되돌려 길을 연다.
        private const string CorridorTemplate = @"{
  ""schemaVersion"": 1, ""id"": ""d-reset"", ""name"": ""reset corridor"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ {
    ""id"": ""r1"", ""size"": { ""w"": 10, ""h"": 3 },
    ""tiles"": [ ""#####..###"", ""#........#"", ""##########"" ],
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

        internal static DungeonData Corridor(bool withReset)
        {
            string json = CorridorTemplate.Replace("__RESET__",
                withReset ? ",\n      { \"id\": \"p1\", \"type\": \"block_reset\", \"pos\": [6, 0] }" : string.Empty);
            DungeonLoadResult r = DungeonLoader.Load(json);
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
        public void WithTheReset_TheCorridorIsSolvable_AndThePathUsesInteract()
        {
            DungeonData d = Corridor(true);
            SolveResult r = Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            Assert.AreEqual(1, r.Path.Count(m => m == MoveDirection.Interact), "exactly one reset is needed");
            Assert.IsTrue(DungeonSolver.Replay(d, r.Path));
            // 경로에서 마지막으로 Interact 한 칸은 기둥과 인접해야 한다(재생이 이미 검증하지만 이유를 분명히 한다).
            Assert.IsFalse(DungeonSolver.Replay(d, r.Path.Where(m => m != MoveDirection.Interact).ToList()),
                "without pressing F the same moves do not clear it");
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
            Assert.IsFalse(DungeonSolver.Replay(d, new List<MoveDirection> { MoveDirection.Interact }), "start (8,1) is far from the pillar (6,0)");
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

        [Test]
        public void CanInteract_IsContactOnly_FourNeighboursNotDiagonals()
        {
            PuzzleModel m = Model(true);
            int[] s = m.Initial();
            Assert.IsFalse(m.CanInteract(s), "far away");
            // (7,1)은 기둥(6,0)과 대각선이다.
            s = Walk(m, s, MoveDirection.Left);
            Assert.AreEqual(7, m.XOfState(s));
            Assert.IsFalse(m.CanInteract(s), "diagonal is not contact");
            // 블록을 밀어 (6,1)에 서면 기둥 바로 아래다.
            s = Walk(m, s, MoveDirection.Left);
            Assert.AreEqual(6, m.XOfState(s));
            Assert.AreEqual(1, m.YOfState(s));
            Assert.IsTrue(m.CanInteract(s), "directly below the pillar");
        }

        [Test]
        public void Interact_WithoutAPillar_OrWhenNothingChanged_IsRejected()
        {
            PuzzleModel noReset = Model(false);
            Assert.IsNull(noReset.TryStep(noReset.Initial(), MoveDirection.Interact));

            PuzzleModel m = Model(true);
            // 블록을 서쪽으로 밀어 둔 뒤 (5,0)에 올라서면 기둥(6,0) 왼쪽에서 접촉한다.
            int[] s = Walk(m, m.Initial(), MoveDirection.Left, MoveDirection.Left, MoveDirection.Left, MoveDirection.Up);
            Assert.IsTrue(m.CanInteract(s));
            int[] reset = m.TryStep(s, MoveDirection.Interact);
            Assert.IsNotNull(reset, "the block was pushed away, so it returns");
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(reset, 0));
            Assert.IsNull(m.TryStep(reset, MoveDirection.Interact), "already at the initial cell: no change, no action");
        }

        [Test]
        public void Interact_ReturnsTheBlock_AndLeavesThePlayerAndOtherStateAlone_WhenTheCellIsFree()
        {
            PuzzleModel m = Model(true);
            int[] s = Walk(m, m.Initial(), MoveDirection.Left, MoveDirection.Left, MoveDirection.Left, MoveDirection.Up);
            int xBefore = m.XOfState(s), yBefore = m.YOfState(s);
            int smallBefore = m.SmallKeysOf(s);
            int[] r = m.TryStep(s, MoveDirection.Interact);
            Assert.AreEqual(xBefore, m.XOfState(r));
            Assert.AreEqual(yBefore, m.YOfState(r));
            Assert.AreEqual(smallBefore, m.SmallKeysOf(r), "the key stays picked up");
        }

        [Test]
        public void Interact_MovesThePlayerToTheNearestFreeCell_WhenTheBlocksInitialCellIsOccupied()
        {
            PuzzleModel m = Model(true);
            // 블록을 한 번 밀면 플레이어가 블록의 초기 칸 (6,1)에 서게 된다. 그 자리는 기둥 바로 아래다.
            int[] s = Walk(m, m.Initial(), MoveDirection.Left, MoveDirection.Left);
            Assert.AreEqual(6, m.XOfState(s));
            int[] r = m.TryStep(s, MoveDirection.Interact);
            Assert.IsNotNull(r);
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(r, 0), "the block returns unconditionally");
            // 거리 1 후보: 위 (6,0)=기둥(빈 칸 아님), 같은 행은 왼쪽 (5,1) 먼저. 블록은 (6,1)에 돌아왔다.
            Assert.AreEqual(5, m.XOfState(r));
            Assert.AreEqual(1, m.YOfState(r));
        }

        // 5x5 열린 방. 블록 (2,2), 기둥 (3,2), 시작 (1,1). 위에서 블록을 아래로 밀면 플레이어가 (2,2)에 서고 기둥과 맞닿는다.
        private const string OpenRoom = @"{
  ""schemaVersion"": 1, ""id"": ""d-open"", ""name"": ""open"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 5, ""h"": 5 },
    ""tiles"": [ ""#####"", ""#...#"", ""#...#"", ""#...#"", ""#####"" ],
    ""entities"": [ { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [2, 2] }, { ""id"": ""p1"", ""type"": ""block_reset"", ""pos"": [3, 2] } ] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 1] },
  ""goal"": { ""room"": ""r1"", ""pos"": [3, 3], ""type"": ""exit"" }
}";

        private static PuzzleModel OpenModel()
        {
            DungeonLoadResult r = DungeonLoader.Load(OpenRoom);
            Assert.IsTrue(r.Success, string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return new PuzzleModel(r.Data);
        }

        [Test]
        public void Displacement_PrefersUpOverLeft_WhenBothAreFreeAtTheSameDistance()
        {
            PuzzleModel m = OpenModel();
            // 오른쪽으로 (2,1), 아래로 밀면 블록 (2,2)->(2,3), 플레이어는 (2,2)에 선다.
            int[] s = Walk(m, m.Initial(), MoveDirection.Right, MoveDirection.Down);
            Assert.AreEqual(2, m.XOfState(s));
            Assert.AreEqual(2, m.YOfState(s));
            Assert.IsTrue(m.CanInteract(s));
            int[] r = m.TryStep(s, MoveDirection.Interact);
            Assert.IsNotNull(r);
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(r, 0));
            // 거리 1: 위 (2,1), 왼쪽 (1,2), 아래 (2,3)은 이제 비어 있다. 기둥 (3,2)는 제외. 규칙: y가 작은 쪽 먼저.
            Assert.AreEqual(2, m.XOfState(r), "the player is moved to the cell above, not the one on the left");
            Assert.AreEqual(1, m.YOfState(r));
        }

        [Test]
        public void Interact_IsRejected_WhenNoFreeCellExists_ForExample_AllNeighboursAreBlocksStartOrPillar()
        {
            // 한 줄 방 "#...#": (1,1)=시작(특수 칸), (2,1)=블록1 초기, (3,1)=블록2 초기, 기둥 (2,0).
            // 손으로 만든 상태: 플레이어 (2,1), 블록1 (3,1), 블록2 (1,1). 리셋하면 블록들이 (2,1), (3,1)로 돌아가는데
            // 플레이어가 (2,1)에 있고 남는 칸 (1,1)은 시작 칸이라 빈 칸이 없다 -> 리셋은 일어나지 않는다.
            const string json = @"{
  ""schemaVersion"": 1, ""id"": ""d-tight"", ""name"": ""tight"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 5, ""h"": 3 }, ""tiles"": [ ""##.##"", ""#...#"", ""#####"" ],
    ""entities"": [ { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [2, 1] }, { ""id"": ""b2"", ""type"": ""push_block"", ""pos"": [3, 1] },
                    { ""id"": ""p1"", ""type"": ""block_reset"", ""pos"": [2, 0] } ] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 1] },
  ""goal"": { ""room"": ""r1"", ""pos"": [3, 1], ""type"": ""exit"" }
}";
            DungeonLoadResult lr = DungeonLoader.Load(json);
            Assert.IsTrue(lr.Success, string.Join("; ", lr.ReadErrors.Select(e => e.ToString())) + string.Join("; ", lr.ValidationErrors.Select(e => e.ToString())));
            var m = new PuzzleModel(lr.Data);
            int[] s = (int[])m.Initial().Clone();
            const int HX = 1, HY = 2; // 상태 머리 칸 배치(PuzzleModel): [0]방 [1]x [2]y
            int b1 = Array.FindIndex(s, 6, v => v == m.BlockCell(s, 0));
            int b2 = Array.FindIndex(s, 6, v => v == m.BlockCell(s, 1));
            s[HX] = 2;
            s[HY] = 1;
            s[b1] = PuzzleModel.Key(0, 3, 1);
            s[b2] = PuzzleModel.Key(0, 1, 1);
            Assert.IsTrue(m.CanInteract(s));
            // 이 테스트는 두 검사를 함께 보호한다: (1,1)은 시작 칸이라 후보가 아니고, (3,1)은 리셋 뒤 블록2가 돌아와 점유한다.
            // 둘 중 하나라도 빠지면 플레이어가 (1,1) 또는 (3,1)로 옮겨져 이 단언이 실패한다.
            Assert.IsNull(m.TryStep(s, MoveDirection.Interact), "no free cell for the player: the reset is not performed");
        }
        [Test]
        public void TheBlockCannotBePushedOntoThePillar_AndThePlayerCannotWalkThroughIt()
        {
            PuzzleModel m = Model(true);
            // (6,1)에서 위로 가면 기둥(6,0): 막힌다.
            int[] s = Walk(m, m.Initial(), MoveDirection.Left, MoveDirection.Left);
            Assert.IsNull(m.TryStep(s, MoveDirection.Up), "the pillar is not passable");
        }

        [Test]
        public void IsMove_DistinguishesDirectionsFromInteract()
        {
            Assert.IsTrue(MoveDirection.Up.IsMove());
            Assert.IsTrue(MoveDirection.Left.IsMove());
            Assert.IsFalse(MoveDirection.Interact.IsMove());
            Assert.IsFalse(((MoveDirection)9).IsMove());
            PuzzleModel m = Model(true);
            Assert.IsNull(m.TryStep(m.Initial(), (MoveDirection)9), "an undefined action never throws");
        }

        // 한 줄 방: 기둥 (1,0) 바로 아래 (1,1)이 시작 칸이고 블록 둘이 (2,1), (3,1)에 있다.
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
            int[] r = m.TryStep(s, MoveDirection.Interact);
            Assert.IsNotNull(r, "simultaneous return does not collide");
            Assert.AreEqual(m.BlockInitialCell(0), m.BlockCell(r, 0));
            Assert.AreEqual(m.BlockInitialCell(1), m.BlockCell(r, 1));
            Assert.AreEqual(m.XOfState(s), m.XOfState(r), "the player is not on an initial cell, so stays");
            Assert.AreEqual(m.YOfState(s), m.YOfState(r));
        }
    }
}
