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

    /// <summary>
    /// 행동 5종. 값 순서가 탐색의 이웃 순서다: 위, 오른쪽, 아래, 왼쪽, 상호작용.
    /// Interact(F 키)는 이동이 아니다(위치를 옮기지 않고 block_reset을 발동한다, docs/specs/m4-1-play-ux.md §4.2).
    /// 솔버 경로, 세션 기록, 클리어 증명이 이동과 상호작용을 한 순서 목록으로 담도록 같은 enum에 둔다.
    /// 방향 배열(Dx/Dy)이나 PlayerMotion 같은 "방향" 입력에는 넣지 말 것(IsMove로 거른다).
    /// </summary>
    public enum MoveDirection
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3,
        Interact = 4
    }

    public static class MoveDirectionExtensions
    {
        /// <summary>상하좌우 이동이면 true, 상호작용(또는 정의되지 않은 값)이면 false.</summary>
        public static bool IsMove(this MoveDirection d)
        {
            return (int)d >= 0 && (int)d <= 3;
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
        public List<MoveDirection> Path = new List<MoveDirection>();
        public UnsolvableReason UnsolvableReason;
        public UnknownReason UnknownReason;
        public int StatesExplored;
    }
}
