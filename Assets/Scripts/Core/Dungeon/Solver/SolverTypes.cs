using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Solver
{
    public enum SolveStatus
    {
        Solvable,
        Unsolvable,
        Unknown
    }

    public enum UnsolvableReason
    {
        None,
        /// <summary>문/블록/부서지는 벽/적을 모두 바닥으로 바꿔도 목표에 못 간다.</summary>
        UnreachableGoal,
        /// <summary>완화 문제에서는 갈 수 있으나 퍼즐 상태 때문에 못 간다.</summary>
        PuzzleDeadlock
    }

    public enum UnknownReason
    {
        None,
        StateLimitExceeded,
        TimeLimitExceeded,
        UnsupportedEntity,
        InvalidInput
    }

    /// <summary>이동 방향 4종. 값 순서가 탐색의 이웃 순서다: 위, 오른쪽, 아래, 왼쪽.</summary>
    public enum MoveDirection
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    /// <summary>솔버 한도. 값은 [임시] (docs/specs/_archive/m2-solver.md §7).</summary>
    public sealed class SolverOptions
    {
        public const int DefaultMaxStates = 1000000;
        public static readonly TimeSpan DefaultTimeLimit = TimeSpan.FromSeconds(5);

        /// <summary>판정의 기준이 되는 상태 수 상한(결정적).</summary>
        public int MaxStates = DefaultMaxStates;

        /// <summary>보조 시간 상한. IClock으로 잰다.</summary>
        public TimeSpan TimeLimit = DefaultTimeLimit;
    }

    public sealed class SolveResult
    {
        public SolveStatus Status;
        public List<MoveDirection> Path = new List<MoveDirection>();
        public UnsolvableReason UnsolvableReason;
        public UnknownReason UnknownReason;
        public int StatesExplored;
    }
}
