using System.Collections.Generic;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Play
{
    public enum MotionEventType
    {
        /// <summary>이동이 막혀 Facing만 바뀌었다.</summary>
        Bumped,
        /// <summary>한 칸 이동을 마쳤다. Move에 그 이동의 결과가 들어 있다(뷰는 이때 시각 변화를 반영한다).</summary>
        Arrived
    }

    public sealed class MotionEvent
    {
        public MotionEventType Type;
        public MoveDirection Direction;
        /// <summary>Arrived일 때만 있다.</summary>
        public MoveResult Move;
    }

    /// <summary>
    /// 실시간 이동을 칸 규칙 호출로 바꾸는 정수 틱 상태기계 (docs/specs/_archive/m4-unity-view.md §4.2).
    /// 시간 단위는 틱이고 틱 길이는 모른다. 같은 입력열이면 항상 같은 결과.
    /// </summary>
    public sealed class PlayerMotion
    {
        /// <summary>칸 하나를 가는 틱 수 [임시].</summary>
        public const int TicksPerCell = 10;

        private readonly DungeonSession _session;
        private readonly List<MotionEvent> _events = new List<MotionEvent>();
        private MoveResult _pending;
        private CellRef _from;

        public PlayerMotion(DungeonSession session)
        {
            _session = session;
            Facing = MoveDirection.Down;
        }

        public bool IsMoving { get { return _pending != null; } }

        /// <summary>마지막으로 바라본(이동을 시도한) 방향. 이동 중이면 이동 방향과 같다.</summary>
        public MoveDirection Facing { get; private set; }

        /// <summary>이동 진행 틱 0..TicksPerCell. 이동 중이 아니면 0.</summary>
        public int Progress { get; private set; }

        /// <summary>이동 중이면 출발 칸, 아니면 현재 칸.</summary>
        public CellRef VisualCell { get { return _pending != null ? _from : _session.Position; } }

        /// <summary>이동 중이면 걸어가는 목표 칸(링크 끝점이면 링크 발동 전 칸), 아니면 현재 칸.</summary>
        public CellRef TargetCell { get { return _pending != null ? _pending.Entered : _session.Position; } }

        /// <summary>
        /// 한 틱 진행. 반환 목록은 다음 Tick 호출 때 재사용되므로 보관하지 말고 즉시 읽는다.
        /// </summary>
        public List<MotionEvent> Tick(MoveDirection? held)
        {
            _events.Clear();
            if (_pending != null)
            {
                Progress++;
                if (Progress < TicksPerCell)
                {
                    return _events;
                }

                _events.Add(new MotionEvent { Type = MotionEventType.Arrived, Direction = Facing, Move = _pending });
                _pending = null;
                Progress = 0;
            }

            // Interact(F)는 방향이 아니라 상호작용이라 걷기를 시작하지 않는다. 상호작용은 세션의 TryInteract로 따로 한다.
            if (held.HasValue && held.Value.IsMove())
            {
                TryStart(held.Value);
            }

            return _events;
        }

        /// <summary>세션을 Restart한 뒤 호출한다.</summary>
        public void Reset()
        {
            _pending = null;
            Progress = 0;
            _events.Clear();
        }

        private void TryStart(MoveDirection dir)
        {
            Facing = dir;
            CellRef from = _session.Position;
            MoveResult r = _session.TryMove(dir);
            if (r.Moved)
            {
                _pending = r;
                _from = from;
                Progress = 0;
            }
            else
            {
                _events.Add(new MotionEvent { Type = MotionEventType.Bumped, Direction = dir });
            }
        }
    }
}
