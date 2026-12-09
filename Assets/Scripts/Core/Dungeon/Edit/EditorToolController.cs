using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Play;

namespace DBV.Core.Dungeon.Edit
{
    public enum ToolKind
    {
        Floor,
        Wall,
        Pit,
        Entity,
        Erase,
        Start,
        GoalExit,
        GoalBoss,
        Link,
        LinkOneWay,
        SwitchTargets,

        /// <summary>포인터 도구: 엔티티가 있는 칸을 누르면 선택, 빈 칸을 누르면 선택 해제. 데이터는 바꾸지 않는다.</summary>
        Select
    }

    /// <summary>선택한 도구. Entity 도구일 때만 Entity가 쓰인다.</summary>
    public struct ToolSelection
    {
        public ToolKind Kind;
        public EntityType Entity;

        public ToolSelection(ToolKind kind, EntityType entity = EntityType.Unknown)
        {
            Kind = kind;
            Entity = entity;
        }
    }

    /// <summary>
    /// 도구 선택과 칸 클릭을 편집 명령으로 바꾼다 (docs/specs/_archive/m5-editor.md §4.2). 링크와 스위치 대상 지정은 2단계 클릭이다.
    /// Unity는 포인터가 가리키는 칸만 넘긴다. 상태는 순수 데이터다.
    /// </summary>
    public sealed class EditorToolController
    {
        private readonly DungeonEditor _editor;

        public EditorToolController(DungeonEditor editor)
        {
            if (editor == null)
            {
                throw new ArgumentNullException("editor");
            }

            _editor = editor;
            Selection = new ToolSelection(ToolKind.Floor);
        }

        public ToolSelection Selection { get; private set; }

        /// <summary>링크 도구의 첫 클릭 칸이 저장돼 있는가.</summary>
        public bool HasPendingLink { get; private set; }

        public CellRef PendingFrom { get; private set; }

        /// <summary>스위치 대상 지정 도구로 선택해 둔 스위치 id(없으면 null).</summary>
        public string PendingSwitch { get; private set; }

        public bool HasPending
        {
            get { return HasPendingLink || PendingSwitch != null; }
        }

        private string _selectedEntity;

        /// <summary>
        /// 선택된 엔티티 id(docs/specs/_archive/entity-facing.md §4.5). 엔티티가 지워졌거나 undo로 사라졌으면 null이다(읽을 때 확인한다).
        /// 도구를 바꿔도 유지된다. 활성 방 안의 선택만 쓰려면 <see cref="SelectedEntityIn"/>.
        /// </summary>
        public string SelectedEntityId
        {
            get
            {
                if (_selectedEntity == null)
                {
                    return null;
                }

                EntityType type;
                string room;
                GridPos pos;
                return _editor.TryGetEntity(_selectedEntity, out type, out room, out pos) ? _selectedEntity : null;
            }
        }

        /// <summary>선택된 엔티티가 이 방에 있을 때만 그 id, 아니면 null.</summary>
        public string SelectedEntityIn(string roomId)
        {
            if (_selectedEntity == null)
            {
                return null;
            }

            EntityType type;
            string room;
            GridPos pos;
            return _editor.TryGetEntity(_selectedEntity, out type, out room, out pos) && room == roomId ? _selectedEntity : null;
        }

        public void ClearSelection()
        {
            _selectedEntity = null;
        }

        /// <summary>선택된 엔티티를 90도 돌린다. 선택이 없으면 UnknownEntity.</summary>
        public EditResult RotateSelected()
        {
            return _editor.RotateEntity(SelectedEntityId);
        }

        /// <summary>
        /// 연속 놓기 모드(docs/specs/_archive/entity-placement.md §4.1). 켜져 있으면 엔티티를 놓은 뒤에도 Entity 도구가 유지된다.
        /// 도구를 바꿔도 유지된다. [임시] 기본값은 꺼짐.
        /// </summary>
        public bool RepeatPlacement { get; set; }

        /// <summary>
        /// 놓기 전에 사용자가 정한 방향(없으면 null = 칸의 자동 규칙). 도구나 엔티티 종류를 바꾸면 null로 돌아간다(§4.3).
        /// </summary>
        public int? PlacementFacing { get; private set; }

        public void Select(ToolSelection selection)
        {
            if (selection.Kind != Selection.Kind || selection.Entity != Selection.Entity)
            {
                PlacementFacing = null;
            }

            Selection = selection;
            Cancel();
        }

        public void Cancel()
        {
            HasPendingLink = false;
            PendingFrom = default(CellRef);
            PendingSwitch = null;
        }

        /// <summary>
        /// Esc/우클릭(§4.2). 한 번에 한 가지만 한다: 대기 중 링크/스위치 취소 → Entity 도구에서 Select 도구로 → 선택 해제.
        /// 무언가 바뀌었으면 true.
        /// </summary>
        public bool CancelOrDeselect()
        {
            if (HasPending)
            {
                Cancel();
                return true;
            }

            if (Selection.Kind == ToolKind.Entity)
            {
                Select(new ToolSelection(ToolKind.Select));
                return true;
            }

            if (Selection.Kind == ToolKind.Select && _selectedEntity != null)
            {
                _selectedEntity = null;
                return true;
            }

            return false;
        }

        /// <summary>지금 이 칸에 놓으면 저장될 방향. Entity 도구가 아니거나 방향을 가질 수 없는 type이면 null.</summary>
        public int? PlacementFacingAt(string roomId, int x, int y)
        {
            if (Selection.Kind != ToolKind.Entity || !EntityFacing.IsAllowed(Selection.Entity))
            {
                return null;
            }

            if (PlacementFacing.HasValue)
            {
                return PlacementFacing;
            }

            int auto;
            return _editor.TryGetAutoFacing(roomId, x, y, out auto) ? (int?)auto : null;
        }

        /// <summary>놓을 방향을 90도 돌린다(Period로 접는다). 방향을 가질 수 없거나 방이 없으면 InvalidParam.</summary>
        public EditResult RotatePlacement(string roomId, int x, int y)
        {
            int? current = PlacementFacingAt(roomId, x, y);
            if (!current.HasValue)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            PlacementFacing = (current.Value + EntityFacing.Step) % EntityFacing.Period(Selection.Entity);
            return EditResult.Success();
        }

        public EditResult Click(string roomId, int x, int y)
        {
            return Click(roomId, x, y, false);
        }

        /// <summary>keepTool이 참이면 이번 한 번은 엔티티를 놓은 뒤에도 Entity 도구를 유지한다(Ctrl+클릭, §4.1).</summary>
        public EditResult Click(string roomId, int x, int y, bool keepTool)
        {
            switch (Selection.Kind)
            {
                case ToolKind.Floor: return _editor.SetTile(roomId, x, y, TileLegend.Floor);
                case ToolKind.Wall: return _editor.SetTile(roomId, x, y, TileLegend.Wall);
                case ToolKind.Pit: return _editor.SetTile(roomId, x, y, TileLegend.Pit);
                case ToolKind.Entity: return PlaceAndSelect(roomId, x, y, keepTool);
                case ToolKind.Select: return SelectAt(roomId, x, y);
                case ToolKind.Start: return _editor.SetStart(roomId, x, y);
                case ToolKind.GoalExit: return _editor.SetGoal(roomId, x, y, GoalType.Exit);
                case ToolKind.GoalBoss: return _editor.SetGoal(roomId, x, y, GoalType.Boss);
                case ToolKind.Erase: return Erase(roomId, x, y);
                case ToolKind.Link: return ClickLink(roomId, x, y, false);
                case ToolKind.LinkOneWay: return ClickLink(roomId, x, y, true);
                case ToolKind.SwitchTargets: return ClickSwitchTargets(roomId, x, y);
                default: return EditResult.Fail(EditError.InvalidParam);
            }
        }

        /// <summary>엔티티를 놓고, 놓았다면 그 엔티티를 바로 선택한다(곧바로 돌릴 수 있게).</summary>
        private EditResult PlaceAndSelect(string roomId, int x, int y, bool keepTool)
        {
            EditResult result = _editor.PlaceEntity(roomId, Selection.Entity, x, y, PlacementFacing);
            if (result.Ok && result.NewId != null)
            {
                _selectedEntity = result.NewId;
                if (!RepeatPlacement && !keepTool)
                {
                    // 한 번 놓으면 끝(§4.1): 놓은 엔티티는 선택된 채로 두고 Select 도구로 돌아간다. 놓기가 실패하면 도구는 그대로다.
                    Select(new ToolSelection(ToolKind.Select));
                }
            }

            return result;
        }

        private EditResult SelectAt(string roomId, int x, int y)
        {
            _selectedEntity = _editor.EntityIdAt(roomId, x, y);
            return EditResult.Success();
        }

        private EditResult Erase(string roomId, int x, int y)
        {
            string entityId = _editor.EntityIdAt(roomId, x, y);
            if (entityId != null)
            {
                return _editor.RemoveEntity(entityId);
            }

            int link = _editor.LinkIndexAt(roomId, x, y);
            if (link >= 0)
            {
                return _editor.RemoveLink(link);
            }

            return EditResult.Fail(EditError.NothingToErase);
        }

        private EditResult ClickLink(string roomId, int x, int y, bool oneWay)
        {
            if (!HasPendingLink)
            {
                PendingFrom = new CellRef(roomId, x, y);
                HasPendingLink = true;
                return EditResult.Success();
            }

            EditResult result = _editor.AddLink(PendingFrom.RoomId, PendingFrom.X, PendingFrom.Y, roomId, x, y, oneWay);
            if (result.Ok)
            {
                Cancel();
            }

            return result;
        }

        private EditResult ClickSwitchTargets(string roomId, int x, int y)
        {
            string id = _editor.EntityIdAt(roomId, x, y);
            EntityType type;
            string room;
            GridPos pos;

            if (PendingSwitch == null)
            {
                if (id == null || !_editor.TryGetEntity(id, out type, out room, out pos) || type != EntityType.Switch)
                {
                    return EditResult.Fail(EditError.InvalidParam);
                }

                PendingSwitch = id;
                return EditResult.Success();
            }

            if (id == null || !_editor.TryGetEntity(id, out type, out room, out pos) || type != EntityType.DoorSwitch)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            List<string> targets = _editor.SwitchTargets(PendingSwitch);
            if (targets == null)
            {
                Cancel();
                return EditResult.Fail(EditError.UnknownEntity);
            }

            if (!targets.Remove(id))
            {
                targets.Add(id);
            }

            return _editor.SetSwitchTargets(PendingSwitch, targets);
        }
    }
}
