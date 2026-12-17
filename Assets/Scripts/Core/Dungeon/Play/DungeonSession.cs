using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Play
{
    /// <summary>
    /// 플레이 세션 (docs/specs/_archive/m4-unity-view.md §4.1). 솔버와 같은 PuzzleModel 규칙을 감싸는 읽기 쉬운 껍데기라
    /// 이동 규칙을 새로 쓰지 않는다. 결정적이며 시간/난수를 쓰지 않는다.
    /// </summary>
    public sealed class DungeonSession
    {
        private readonly DungeonData _dungeon;
        private readonly PuzzleModel _model;
        private readonly Dictionary<string, int> _entityIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _blockIndex = new Dictionary<string, int>();
        private readonly List<PlayAction> _history = new List<PlayAction>();
        private int[] _state;

        private DungeonSession(DungeonData dungeon, PuzzleModel model)
        {
            _dungeon = dungeon;
            _model = model;
            for (int i = 0; i < model.EntityCount; i++)
            {
                _entityIndex[model.EntityAt(i).Id] = i;
            }

            for (int b = 0; b < model.BlockCount; b++)
            {
                _blockIndex[model.EntityAt(model.BlockEntityIndex(b)).Id] = b;
            }

            _state = model.Initial();
        }

        public static SessionCreateResult Create(DungeonData dungeon)
        {
            var result = new SessionCreateResult();
            if (dungeon == null || DungeonValidator.Validate(dungeon).Count > 0)
            {
                result.Error = SessionError.InvalidInput;
                return result;
            }

            var model = new PuzzleModel(dungeon);
            if (model.HasUnsupported)
            {
                result.Error = SessionError.UnsupportedEntity;
                return result;
            }

            result.Session = new DungeonSession(dungeon, model);
            return result;
        }

        public DungeonData Dungeon { get { return _dungeon; } }

        public string RoomId { get { return _dungeon.Rooms[_model.RoomIndexOf(_state)].Id; } }

        public int X { get { return _model.XOfState(_state); } }

        public int Y { get { return _model.YOfState(_state); } }

        public CellRef Position { get { return new CellRef(RoomId, X, Y); } }

        public int SmallKeys { get { return _model.SmallKeysOf(_state); } }

        public bool HasBossKey { get { return _model.HasBossKeyIn(_state); } }

        public bool HasBomb { get { return _model.HasBombIn(_state); } }

        public bool IsCleared { get { return _model.IsGoal(_state); } }

        /// <summary>실제로 일어난 행동(이동과 상호작용) 수. History.Count와 같다.</summary>
        public int MoveCount { get; private set; }

        /// <summary>
        /// 접촉 판정: 지금 block_reset 기둥과 맞닿아(상하좌우 인접) F를 누를 수 있는가. 화면의 F 안내가 이 값을 쓴다.
        /// 눌러도 바뀔 것이 없으면(블록이 모두 초기 위치) 안내만 보이고 TryInteract는 아무 일도 하지 않는다.
        /// </summary>
        public bool CanInteract { get { return _model.CanInteract(_state); } }

        /// <summary>일어난 행동만 순서대로(이동 4방향과 Interact, 클리어 증명의 원본, m5-editor.md §4.3, docs/specs/_archive/m4-1-play-ux.md §4.2). Restart가 비운다. Count == MoveCount.</summary>
        public IReadOnlyList<PlayAction> History { get { return _history; } }

        /// <summary>엔티티가 사라졌는가(주운 아이템, 연 문, 부서진 벽, 처치한 적, 누른 스위치). 모르는 id는 ArgumentException.</summary>
        public bool IsEntityGone(string entityId)
        {
            return _model.IsEntityGone(_state, IndexOf(entityId));
        }

        /// <summary>문이 열렸는가(door_locked, door_switch). 문이 아니면 ArgumentException.</summary>
        public bool IsDoorOpen(string entityId)
        {
            int i = IndexOf(entityId);
            EntityType t = _model.EntityAt(i).Type;
            if (t != EntityType.DoorLocked && t != EntityType.DoorSwitch)
            {
                throw new ArgumentException("not a door: " + entityId);
            }

            return _model.IsEntityGone(_state, i);
        }

        /// <summary>블록의 현재 칸. 블록이 아니면 ArgumentException.</summary>
        public CellRef BlockPosition(string entityId)
        {
            int b;
            if (entityId == null || !_blockIndex.TryGetValue(entityId, out b))
            {
                throw new ArgumentException("not a push block: " + entityId);
            }

            return ToCell(_model.BlockCell(_state, b));
        }

        /// <summary>행동 하나를 적용한다(이동이면 TryMove, 상호작용이면 TryInteract). 일어났으면 true. 증명 재생과 테스트가 쓴다.</summary>
        public bool TryAct(PlayAction action)
        {
            if (action == PlayAction.Interact)
            {
                return TryInteract().Performed;
            }

            return action.IsMove() && TryMove(action.ToDirection()).Moved;
        }

        /// <summary>
        /// 상호작용(F): 접촉 중인 block_reset을 발동한다(규칙은 PuzzleModel.TryInteract 한 곳). 일어나지 않으면 Performed=false이고 기록도 남지 않는다.
        /// 일어나면 BlocksReset 이벤트와 돌아간 블록마다 BlockPushed 이벤트를 낸다(플레이어는 움직이지 않는다).
        /// </summary>
        public InteractResult TryInteract()
        {
            var result = new InteractResult();
            int[] prev = _state;
            int[] next = _model.Apply(prev, PlayAction.Interact);
            if (next == null)
            {
                return result;
            }

            result.Performed = true;
            string roomId = _dungeon.Rooms[_model.RoomIndexOf(prev)].Id;
            result.Events.Add(new SessionEvent { Type = SessionEventType.BlocksReset, RoomId = roomId });
            for (int b = 0; b < _model.BlockCount; b++)
            {
                int before = _model.BlockCell(prev, b);
                int after = _model.BlockCell(next, b);
                if (before != after)
                {
                    result.Events.Add(new SessionEvent
                    {
                        Type = SessionEventType.BlockPushed,
                        EntityId = _model.EntityAt(_model.BlockEntityIndex(b)).Id,
                        From = ToCell(before),
                        To = ToCell(after)
                    });
                }
            }

            _state = next;
            MoveCount++;
            _history.Add(PlayAction.Interact);
            return result;
        }

        public MoveResult TryMove(MoveDirection dir)
        {
            var result = new MoveResult();
            int[] prev = _state;
            int[] next = _model.TryStep(prev, dir);
            if (next == null)
            {
                return result;
            }

            bool wasCleared = _model.IsGoal(prev);
            int dx = 0, dy = 0;
            switch (dir)
            {
                case MoveDirection.Up: dy = -1; break;
                case MoveDirection.Right: dx = 1; break;
                case MoveDirection.Down: dy = 1; break;
                default: dx = -1; break;
            }

            int prevRoom = _model.RoomIndexOf(prev);
            result.Entered = new CellRef(_dungeon.Rooms[prevRoom].Id, _model.XOfState(prev) + dx, _model.YOfState(prev) + dy);
            result.Arrived = new CellRef(_dungeon.Rooms[_model.RoomIndexOf(next)].Id, _model.XOfState(next), _model.YOfState(next));
            result.Moved = true;

            for (int b = 0; b < _model.BlockCount; b++)
            {
                int before = _model.BlockCell(prev, b);
                int after = _model.BlockCell(next, b);
                if (before != after)
                {
                    result.Events.Add(new SessionEvent
                    {
                        Type = SessionEventType.BlockPushed,
                        EntityId = _model.EntityAt(_model.BlockEntityIndex(b)).Id,
                        From = ToCell(before),
                        To = ToCell(after)
                    });
                }
            }

            for (int e = 0; e < _model.EntityCount; e++)
            {
                if (_model.IsEntityGone(prev, e) || !_model.IsEntityGone(next, e))
                {
                    continue;
                }

                EntityData data = _model.EntityAt(e);
                SessionEventType type = SessionEventType.EntityGone;
                if (data.Type == EntityType.Switch)
                {
                    type = SessionEventType.SwitchPressed;
                }
                else if (data.Type == EntityType.DoorSwitch)
                {
                    type = SessionEventType.DoorOpened;
                }

                result.Events.Add(new SessionEvent { Type = type, EntityId = data.Id });
            }

            if (!result.Entered.Equals(result.Arrived))
            {
                result.Events.Add(new SessionEvent { Type = SessionEventType.Teleported, From = result.Entered, To = result.Arrived });
            }

            if (!wasCleared && _model.IsGoal(next))
            {
                result.Events.Add(new SessionEvent { Type = SessionEventType.Cleared });
            }

            _state = next;
            MoveCount++;
            _history.Add(PlayActions.From(dir));
            return result;
        }

        /// <summary>지금 칸에서 dir로 한 칸 이동이 가능한가. 상태를 바꾸지 않는다(TryMove와 같은 규칙, docs/specs/_archive/combat-and-look.md §4.1).</summary>
        public bool CanMove(MoveDirection dir)
        {
            return _model.CanStep(_state, dir);
        }

        /// <summary>현재 방의 칸이 아무 효과 없이 몸이 겹쳐도 되는 칸인가(바닥, 닫힌 문/폭탄벽/기둥/블록 없음). 방 밖은 false.</summary>
        public bool IsOpenCell(int x, int y)
        {
            return _model.IsOpenCell(_state, _model.RoomIndexOf(_state), x, y);
        }

        /// <summary>현재 방의 칸이 링크 발동 칸인가.</summary>
        public bool IsLinkTrigger(int x, int y)
        {
            return _model.IsLinkTrigger(_model.RoomIndexOf(_state), x, y);
        }

        /// <summary>현재 방의 칸에 밀기 블록이 있는가.</summary>
        public bool HasBlockAt(int x, int y)
        {
            return _model.HasBlockAt(_state, _model.RoomIndexOf(_state), x, y);
        }

        public int RoomWidth { get { return _model.RoomWidth(_model.RoomIndexOf(_state)); } }

        public int RoomHeight { get { return _model.RoomHeight(_model.RoomIndexOf(_state)); } }

        public void Restart()
        {
            _state = _model.Initial();
            MoveCount = 0;
            _history.Clear();
        }

        private int IndexOf(string entityId)
        {
            int i;
            if (entityId == null || !_entityIndex.TryGetValue(entityId, out i))
            {
                throw new ArgumentException("unknown entity: " + entityId);
            }

            return i;
        }

        private CellRef ToCell(int key)
        {
            return new CellRef(_dungeon.Rooms[PuzzleModel.CellRoom(key)].Id, PuzzleModel.CellX(key), PuzzleModel.CellY(key));
        }
    }
}
