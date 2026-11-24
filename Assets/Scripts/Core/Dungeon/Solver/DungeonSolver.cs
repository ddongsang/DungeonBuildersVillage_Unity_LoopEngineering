using System;
using System.Collections.Generic;
using DBV.Core.Common;

namespace DBV.Core.Dungeon.Solver
{
    /// <summary>
    /// 퍼즐 레이어 솔버 (docs/specs/_archive/m2-solver.md). 너비 우선 탐색이라 Solvable의 경로는 최단이다.
    /// 같은 입력은 같은 상태 수, 같은 경로를 낸다(이웃 순서 고정, 해시는 값 기반 FNV).
    /// </summary>
    public static class DungeonSolver
    {
        private const int TimeCheckInterval = 128;

        public static SolveResult Solve(DungeonData dungeon, SolverOptions options, IClock clock)
        {
            if (options == null)
            {
                options = new SolverOptions();
            }

            var result = new SolveResult();
            if (DungeonValidator.Validate(dungeon).Count > 0)
            {
                return Unknown(result, UnknownReason.InvalidInput);
            }

            var model = new PuzzleModel(dungeon);
            if (model.HasUnsupported)
            {
                return Unknown(result, UnknownReason.UnsupportedEntity);
            }

            DateTime started = clock.UtcNow;
            int[] initial = model.Initial();
            var states = new List<int[]> { initial };
            var parent = new List<int> { -1 };
            var action = new List<byte> { 0 };
            var visited = new HashSet<int[]>(StateComparer.Instance) { initial };
            result.StatesExplored = 1;

            if (model.IsGoal(initial))
            {
                result.Status = SolveStatus.Solvable;
                return result;
            }

            for (int i = 0; i < states.Count; i++)
            {
                if ((i + 1) % TimeCheckInterval == 0 && clock.UtcNow - started > options.TimeLimit)
                {
                    return Unknown(result, UnknownReason.TimeLimitExceeded);
                }

                // 이웃 순서: 위, 오른쪽, 아래, 왼쪽, 상호작용(MoveDirection의 값 순서).
                for (int d = 0; d <= (int)MoveDirection.Interact; d++)
                {
                    int[] next = model.TryStep(states[i], (MoveDirection)d);
                    if (next == null || visited.Contains(next))
                    {
                        continue;
                    }

                    if (states.Count >= options.MaxStates)
                    {
                        result.StatesExplored = states.Count;
                        return Unknown(result, UnknownReason.StateLimitExceeded);
                    }

                    visited.Add(next);
                    states.Add(next);
                    parent.Add(i);
                    action.Add((byte)d);
                    result.StatesExplored = states.Count;
                    if (model.IsGoal(next))
                    {
                        result.Status = SolveStatus.Solvable;
                        for (int k = states.Count - 1; parent[k] >= 0; k = parent[k])
                        {
                            result.Path.Add((MoveDirection)action[k]);
                        }

                        result.Path.Reverse();
                        return result;
                    }
                }
            }

            result.Status = SolveStatus.Unsolvable;
            result.UnsolvableReason = model.RelaxedGoalReachable()
                ? UnsolvableReason.PuzzleDeadlock
                : UnsolvableReason.UnreachableGoal;
            return result;
        }

        /// <summary>경로를 처음부터 재생한다. 모든 행동이 유효하고 끝 상태가 목표이면 true.</summary>
        public static bool Replay(DungeonData dungeon, IList<MoveDirection> path)
        {
            if (DungeonValidator.Validate(dungeon).Count > 0)
            {
                return false;
            }

            var model = new PuzzleModel(dungeon);
            if (model.HasUnsupported)
            {
                return false;
            }

            int[] s = model.Initial();
            foreach (MoveDirection m in path)
            {
                s = model.TryStep(s, m);
                if (s == null)
                {
                    return false;
                }
            }

            return model.IsGoal(s);
        }

        private static SolveResult Unknown(SolveResult result, UnknownReason reason)
        {
            result.Status = SolveStatus.Unknown;
            result.UnknownReason = reason;
            return result;
        }

        private sealed class StateComparer : IEqualityComparer<int[]>
        {
            public static readonly StateComparer Instance = new StateComparer();

            public bool Equals(int[] a, int[] b)
            {
                if (a.Length != b.Length)
                {
                    return false;
                }

                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i] != b[i])
                    {
                        return false;
                    }
                }

                return true;
            }

            public int GetHashCode(int[] s)
            {
                unchecked
                {
                    uint h = 2166136261;
                    for (int i = 0; i < s.Length; i++)
                    {
                        h = (h ^ (uint)s[i]) * 16777619;
                    }

                    return (int)h;
                }
            }
        }
    }
}
