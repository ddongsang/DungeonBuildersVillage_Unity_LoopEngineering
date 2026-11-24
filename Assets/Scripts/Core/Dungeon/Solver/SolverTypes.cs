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

    /// <summary>
    /// 플레이어가 하는 행동 5종: 이동 4방향과 상호작용(F). 솔버 경로, 세션 기록, 클리어 증명이 같은 순서 목록으로 담는다.
    /// 값 순서가 탐색의 이웃 순서다: 위, 오른쪽, 아래, 왼쪽, 상호작용. 앞 4개는 MoveDirection과 같은 값이다.
    /// </summary>
    public enum PlayAction
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3,
        Interact = 4
    }

    public static class PlayActions
    {
        public static bool IsMove(this PlayAction a)
        {
            return (int)a >= 0 && (int)a <= 3;
        }

        public static PlayAction From(MoveDirection d)
        {
            return (PlayAction)(int)d;
        }

        /// <summary>이동이면 방향. 상호작용이면 InvalidOperationException(호출 전에 IsMove로 거른다).</summary>
        public static MoveDirection ToDirection(this PlayAction a)
        {
            if (!a.IsMove())
            {
                throw new InvalidOperationException("not a move: " + a);
            }

            return (MoveDirection)(int)a;
        }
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
        public List<PlayAction> Path = new List<PlayAction>();
        public UnsolvableReason UnsolvableReason;
        public UnknownReason UnknownReason;
        public int StatesExplored;
    }
}
