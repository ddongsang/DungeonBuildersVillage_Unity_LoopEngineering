using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/entity-facing.md 2단계(편집): 놓을 때 초기값, RotateEntity, 선택 상태와 Select 도구.</summary>
    public class EntityFacingEditTests
    {
        /// <summary>(5,3) 위아래가 벽이라 자동 규칙이 90이 되는 방.</summary>
        private static DungeonEditor EditorWithCorridorCell()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.SetTile("r1", 5, 2, TileLegend.Wall));
            EditUtil.AssertOk(e.SetTile("r1", 5, 4, TileLegend.Wall));
            return e;
        }

        private static EntityData Entity(DungeonEditor e, string id)
        {
            return e.Snapshot().Rooms.SelectMany(r => r.Entities).Single(x => x.Id == id);
        }

        private static string PlaceId(DungeonEditor e, EntityType type, int x, int y)
        {
            EditResult r = e.PlaceEntity("r1", type, x, y);
            EditUtil.AssertOk(r);
            return r.NewId;
        }

        // ---- 놓을 때 ----

        [Test]
        public void Place_StoresTheAutoFacing_ForPanelTypes()
        {
            DungeonEditor e = EditorWithCorridorCell();
            Assert.That(Entity(e, PlaceId(e, EntityType.DoorLocked, 5, 3)).Facing, Is.EqualTo(90), "walls above and below");
            Assert.That(Entity(e, PlaceId(e, EntityType.BombWall, 8, 5)).Facing, Is.EqualTo(0), "open cell");
            Assert.That(Entity(e, PlaceId(e, EntityType.DoorSwitch, 7, 3)).Facing, Is.EqualTo(0));
        }

        [Test]
        public void Place_LeavesFacingUnsetForOtherTypes()
        {
            DungeonEditor e = EditorWithCorridorCell();
            Assert.That(Entity(e, PlaceId(e, EntityType.KeySmall, 3, 3)).Facing, Is.Null);
            Assert.That(Entity(e, PlaceId(e, EntityType.PushBlock, 8, 3)).Facing, Is.Null);
        }

        [Test]
        public void Place_FacingDoesNotFollowLaterWallEdits()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            EditUtil.AssertOk(e.SetTile("r1", 5, 2, TileLegend.Floor));
            EditUtil.AssertOk(e.SetTile("r1", 5, 4, TileLegend.Floor));
            Assert.That(Entity(e, id).Facing, Is.EqualTo(90), "the stored value stays");
            int degrees;
            Assert.That(e.TryGetFacing(id, out degrees), Is.True);
            Assert.That(degrees, Is.EqualTo(90));
        }

        [Test]
        public void Place_UndoRemovesTheEntityWithItsFacing()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            EditUtil.AssertOk(e.Undo());
            Assert.That(e.Snapshot().Rooms.SelectMany(r => r.Entities).Any(x => x.Id == id), Is.False);
        }

        // ---- 회전 ----

        [Test]
        public void Rotate_TogglesBetweenTheTwoLookingAngles_AndRoundTrips()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            EditUtil.AssertOk(e.RotateEntity(id));
            Assert.That(Entity(e, id).Facing, Is.EqualTo(0));
            EditUtil.AssertOk(e.RotateEntity(id));
            Assert.That(Entity(e, id).Facing, Is.EqualTo(90));
            EditUtil.AssertOk(e.RotateEntity(id));
            Assert.That(Entity(e, id).Facing, Is.EqualTo(0));

            EditUtil.RoundTrip(e.Snapshot());
            Assert.That(e.Validate(), Is.Empty);
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void Rotate_IsDeterministic()
        {
            DungeonEditor a = EditorWithCorridorCell();
            DungeonEditor b = EditorWithCorridorCell();
            string ia = PlaceId(a, EntityType.BombWall, 5, 3);
            string ib = PlaceId(b, EntityType.BombWall, 5, 3);
            for (int i = 0; i < 5; i++)
            {
                EditUtil.AssertOk(a.RotateEntity(ia));
                EditUtil.AssertOk(b.RotateEntity(ib));
            }

            Assert.That(EditUtil.Json(a), Is.EqualTo(EditUtil.Json(b)));
        }

        [Test]
        public void Rotate_UndoRestoresThePreviousValue_AndRedoReappliesIt()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            EditUtil.AssertOk(e.RotateEntity(id));
            EditUtil.AssertOk(e.Undo());
            Assert.That(Entity(e, id).Facing, Is.EqualTo(90));
            EditUtil.AssertOk(e.Redo());
            Assert.That(Entity(e, id).Facing, Is.EqualTo(0));
        }

        [Test]
        public void Rotate_AnEntityWithoutAStoredValueStartsFromTheAutoValue()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Single(x => x.Id == id).Facing = null; // 옛 파일
            DungeonEditor legacy = DungeonEditor.FromData(d).Editor;
            Assert.That(Entity(legacy, id).Facing, Is.Null);

            int degrees;
            Assert.That(legacy.TryGetFacing(id, out degrees), Is.True);
            Assert.That(degrees, Is.EqualTo(90), "drawn with the auto rule");

            EditUtil.AssertOk(legacy.RotateEntity(id));
            Assert.That(Entity(legacy, id).Facing, Is.EqualTo(0), "90 + 90 folds to 0 and is now stored");
        }

        [TestCase(0, 90)]
        [TestCase(90, 0)]
        [TestCase(180, 90)]
        [TestCase(270, 0)]
        public void Rotate_FoldsEveryStoredAngleIntoTheHalfTurnPeriod(int stored, int expected)
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Single(x => x.Id == id).Facing = stored;
            DungeonEditor editor = DungeonEditor.FromData(d).Editor;
            EditUtil.AssertOk(editor.RotateEntity(id));
            Assert.That(Entity(editor, id).Facing, Is.EqualTo(expected));
        }

        [Test]
        public void Rotate_FailsAtomically_ForUnknownIdsAndTypesWithoutFacing()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string key = PlaceId(e, EntityType.KeySmall, 3, 3);
            EditUtil.AssertFailsAtomically(e, () => e.RotateEntity("zz"), EditError.UnknownEntity);
            EditUtil.AssertFailsAtomically(e, () => e.RotateEntity(null), EditError.UnknownEntity);
            EditUtil.AssertFailsAtomically(e, () => e.RotateEntity(key), EditError.UnsupportedType);
            int degrees;
            Assert.That(e.TryGetFacing(key, out degrees), Is.False);
            Assert.That(e.TryGetFacing("zz", out degrees), Is.False);
        }

        [Test]
        public void Move_KeepsTheStoredFacing()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3); // 90
            EditUtil.AssertOk(e.MoveEntity(id, "r1", 8, 5));
            Assert.That(Entity(e, id).Facing, Is.EqualTo(90), "no automatic re-evaluation after a move");
        }

        [Test]
        public void Facing_NeverChangesCostsOrTheSolverOutcome()
        {
            DungeonEditor e = EditorWithCorridorCell();
            string id = PlaceId(e, EntityType.DoorLocked, 5, 3);
            DungeonCostResult before = DungeonCosts.Calculate(e.Snapshot());
            EditUtil.AssertOk(e.RotateEntity(id));
            DungeonCostResult after = DungeonCosts.Calculate(e.Snapshot());
            Assert.That(after.Build, Is.EqualTo(before.Build));
            Assert.That(after.UpkeepPerHour, Is.EqualTo(before.UpkeepPerHour));
            Assert.That(after.IncomePerHour, Is.EqualTo(before.IncomePerHour));
        }

        // ---- 선택 상태와 Select 도구 ----

        private static EditorToolController Tools(DungeonEditor e)
        {
            return new EditorToolController(e);
        }

        [Test]
        public void SelectTool_SelectsAnEntityCell_AndClearsOnAnEmptyCell()
        {
            DungeonEditor e = EditUtil.New();
            string key = PlaceId(e, EntityType.KeySmall, 3, 3);
            EditorToolController t = Tools(e);
            Assert.That(t.SelectedEntityId, Is.Null);

            t.Select(new ToolSelection(ToolKind.Select));
            EditUtil.AssertOk(t.Click("r1", 3, 3));
            Assert.That(t.SelectedEntityId, Is.EqualTo(key));
            Assert.That(t.SelectedEntityIn("r1"), Is.EqualTo(key));

            EditUtil.AssertOk(t.Click("r1", 8, 5));
            Assert.That(t.SelectedEntityId, Is.Null);
        }

        [Test]
        public void SelectTool_NeverChangesTheData()
        {
            DungeonEditor e = EditUtil.New();
            PlaceId(e, EntityType.KeySmall, 3, 3);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Select));
            string json = EditUtil.Json(e);
            int revision = e.Revision;
            bool canUndo = e.CanUndo;

            EditUtil.AssertOk(t.Click("r1", 3, 3));
            EditUtil.AssertOk(t.Click("r1", 8, 5));
            EditUtil.AssertOk(t.Click("zz", 1, 1)); // 모르는 방도 실패가 아니라 선택 해제

            Assert.That(EditUtil.Json(e), Is.EqualTo(json));
            Assert.That(e.Revision, Is.EqualTo(revision));
            Assert.That(e.CanUndo, Is.EqualTo(canUndo));
        }

        [Test]
        public void EntityTool_SelectsWhatItJustPlaced_AndAFailedPlacementKeepsTheSelection()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.RepeatPlacement = true; // 도구를 유지해 연속으로 놓는 경우를 확인한다(docs/specs/_archive/entity-placement.md §4.1)
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditResult r = t.Click("r1", 5, 3);
            EditUtil.AssertOk(r);
            Assert.That(t.SelectedEntityId, Is.EqualTo(r.NewId));

            EditUtil.AssertFails(t.Click("r1", 5, 3), EditError.Occupied);
            Assert.That(t.SelectedEntityId, Is.EqualTo(r.NewId), "a failed placement does not touch the selection");

            EditResult second = t.Click("r1", 7, 3);
            Assert.That(t.SelectedEntityId, Is.EqualTo(second.NewId));
        }

        [Test]
        public void Selection_SurvivesToolChangesAndCancel()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            string id = t.Click("r1", 5, 3).NewId;
            t.Select(new ToolSelection(ToolKind.Wall));
            Assert.That(t.SelectedEntityId, Is.EqualTo(id));
            t.Cancel();
            Assert.That(t.SelectedEntityId, Is.EqualTo(id));
            t.ClearSelection();
            Assert.That(t.SelectedEntityId, Is.Null);
        }

        [Test]
        public void Selection_BecomesNullWhenTheEntityDisappears()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            string id = t.Click("r1", 5, 3).NewId;

            EditUtil.AssertOk(e.Undo());
            Assert.That(t.SelectedEntityId, Is.Null, "undo of the placement");

            EditUtil.AssertOk(e.Redo());
            t.Select(new ToolSelection(ToolKind.Select));
            t.Click("r1", 5, 3);
            Assert.That(t.SelectedEntityId, Is.EqualTo(id));

            t.Select(new ToolSelection(ToolKind.Erase));
            EditUtil.AssertOk(t.Click("r1", 5, 3));
            Assert.That(t.SelectedEntityId, Is.Null, "erased");
        }

        [Test]
        public void Selection_IsOnlyValidInTheRoomOfTheEntity()
        {
            DungeonEditor e = EditUtil.New();
            EditResult added = e.AddRoom(7, 5);
            EditUtil.AssertOk(added);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            string id = t.Click("r1", 3, 3).NewId;
            Assert.That(t.SelectedEntityIn(added.NewId), Is.Null, "another room is active");
            Assert.That(t.SelectedEntityIn("r1"), Is.EqualTo(id));

            EditUtil.AssertOk(e.MoveEntity(id, added.NewId, 3, 2));
            Assert.That(t.SelectedEntityIn("r1"), Is.Null, "it moved to another room");
            Assert.That(t.SelectedEntityIn(added.NewId), Is.EqualTo(id));
        }

        [Test]
        public void RotateSelected_RotatesTheSelection_AndFailsWithoutOne()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            EditUtil.AssertFails(t.RotateSelected(), EditError.UnknownEntity);

            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            string id = t.Click("r1", 5, 3).NewId; // 열린 칸이라 0
            EditUtil.AssertOk(t.RotateSelected());
            Assert.That(Entity(e, id).Facing, Is.EqualTo(90));
            EditUtil.AssertOk(t.RotateSelected());
            Assert.That(Entity(e, id).Facing, Is.EqualTo(0));

            t.Select(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            t.Click("r1", 3, 3);
            EditUtil.AssertFails(t.RotateSelected(), EditError.UnsupportedType);
        }
    }
}
