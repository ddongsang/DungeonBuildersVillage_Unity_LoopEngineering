using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/entity-placement.md §4.1~4.4, §6(Core): 한 번 놓기, 연속 모드, 취소, 놓을 방향, CheckPlaceEntity.</summary>
    public class EntityPlacementTests
    {
        private static EditorToolController Tools(DungeonEditor e)
        {
            return new EditorToolController(e);
        }

        private static EntityData Entity(DungeonEditor e, string id)
        {
            return e.Snapshot().Rooms.SelectMany(r => r.Entities).Single(x => x.Id == id);
        }

        /// <summary>(5,3)의 위아래가 벽이라 자동 규칙이 90이 되는 방. (3,3)은 열린 칸이라 0.</summary>
        private static DungeonEditor Corridor()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.SetTile("r1", 5, 2, TileLegend.Wall));
            EditUtil.AssertOk(e.SetTile("r1", 5, 4, TileLegend.Wall));
            return e;
        }

        // ---- 한 번 놓기 / 연속 모드 ----

        [Test]
        public void Placing_ReturnsToTheSelectTool_AndKeepsTheNewEntitySelected()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditResult r = t.Click("r1", 5, 3);
            EditUtil.AssertOk(r);
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Select));
            Assert.That(t.SelectedEntityId, Is.EqualTo(r.NewId));

            int revision = e.Revision;
            EditUtil.AssertOk(t.Click("r1", 8, 5)); // 이제 선택 도구라 빈 칸은 선택 해제일 뿐
            Assert.That(e.Revision, Is.EqualTo(revision), "no second door");
        }

        [Test]
        public void AFailedPlacement_KeepsTheEntityTool()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            EditUtil.AssertOk(t.Click("r1", 3, 3));
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertFails(t.Click("r1", 3, 3), EditError.Occupied);
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Entity));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
        }

        [Test]
        public void RepeatMode_KeepsTheEntityTool_AndSurvivesToolChanges()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            Assert.That(t.RepeatPlacement, Is.False, "off by default");
            t.RepeatPlacement = true;
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertOk(t.Click("r1", 5, 3));
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Entity));
            EditUtil.AssertOk(t.Click("r1", 7, 3));
            Assert.That(e.Snapshot().Rooms[0].Entities.Count(x => x.Type == EntityType.DoorLocked), Is.EqualTo(2));

            t.Select(new ToolSelection(ToolKind.Wall));
            Assert.That(t.RepeatPlacement, Is.True);
        }

        [Test]
        public void KeepToolOverride_KeepsTheToolForOneClickOnly()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertOk(t.Click("r1", 5, 3, true));
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Entity));
            EditUtil.AssertOk(t.Click("r1", 7, 3, false));
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Select));
        }

        [Test]
        public void OtherTools_AreNotAffected()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Wall));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            EditUtil.AssertOk(t.Click("r1", 6, 3));
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Wall));
            t.Select(new ToolSelection(ToolKind.Start));
            EditUtil.AssertOk(t.Click("r1", 2, 2));
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Start));
        }

        // ---- 취소 ----

        [Test]
        public void CancelOrDeselect_DoesOneThingPerCall()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            string id = t.Click("r1", 5, 3, true).NewId;
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Entity));

            Assert.That(t.CancelOrDeselect(), Is.True);
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Select), "tool back to Select");
            Assert.That(t.SelectedEntityId, Is.EqualTo(id), "selection kept");

            Assert.That(t.CancelOrDeselect(), Is.True);
            Assert.That(t.SelectedEntityId, Is.Null, "second call deselects");

            Assert.That(t.CancelOrDeselect(), Is.False, "nothing left");
        }

        [Test]
        public void CancelOrDeselect_CancelsAPendingLinkFirst_AndLeavesOtherToolsAlone()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Link));
            EditUtil.AssertOk(t.Click("r1", 3, 3));
            Assert.That(t.HasPending, Is.True);
            Assert.That(t.CancelOrDeselect(), Is.True);
            Assert.That(t.HasPending, Is.False);
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Link), "only the pending part was cancelled");

            t.Select(new ToolSelection(ToolKind.Wall));
            Assert.That(t.CancelOrDeselect(), Is.False);
            Assert.That(t.Selection.Kind, Is.EqualTo(ToolKind.Wall));
        }

        // ---- 놓을 방향 ----

        [Test]
        public void PlacementFacing_FollowsTheAutoRulePerCell_UntilRotated()
        {
            DungeonEditor e = Corridor();
            EditorToolController t = Tools(e);
            Assert.That(t.PlacementFacingAt("r1", 5, 3), Is.Null, "not the entity tool");

            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            Assert.That(t.PlacementFacing, Is.Null);
            Assert.That(t.PlacementFacingAt("r1", 5, 3), Is.EqualTo(90));
            Assert.That(t.PlacementFacingAt("r1", 3, 3), Is.EqualTo(0));

            EditUtil.AssertOk(t.RotatePlacement("r1", 5, 3));
            Assert.That(t.PlacementFacing, Is.EqualTo(0), "90 + 90 folds to 0");
            Assert.That(t.PlacementFacingAt("r1", 3, 3), Is.EqualTo(0), "the chosen value is used on every cell");
            EditUtil.AssertOk(t.RotatePlacement("r1", 3, 3));
            Assert.That(t.PlacementFacing, Is.EqualTo(90));
        }

        [Test]
        public void ThePlacedEntity_GetsTheChosenFacing_AndItIsKeptWhileRepeating()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.RepeatPlacement = true;
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertOk(t.RotatePlacement("r1", 3, 3)); // auto 0 -> 90
            string a = t.Click("r1", 3, 3).NewId;
            string b = t.Click("r1", 7, 3).NewId;
            Assert.That(Entity(e, a).Facing, Is.EqualTo(90));
            Assert.That(Entity(e, b).Facing, Is.EqualTo(90), "same chosen facing for the next placement");
        }

        [Test]
        public void PlacementFacing_ResetsWhenTheToolOrTheTypeChanges()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertOk(t.RotatePlacement("r1", 3, 3));
            Assert.That(t.PlacementFacing, Is.Not.Null);

            t.Select(new ToolSelection(ToolKind.Entity, EntityType.BombWall));
            Assert.That(t.PlacementFacing, Is.Null, "other type");

            EditUtil.AssertOk(t.RotatePlacement("r1", 3, 3));
            t.Select(new ToolSelection(ToolKind.Wall));
            Assert.That(t.PlacementFacing, Is.Null, "other tool");
        }

        [Test]
        public void PlacementFacing_IsClearedAfterAOneShotPlacement()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            EditUtil.AssertOk(t.RotatePlacement("r1", 3, 3));
            EditUtil.AssertOk(t.Click("r1", 3, 3));
            Assert.That(t.PlacementFacing, Is.Null);
        }

        [Test]
        public void TypesWithoutAFacing_HaveNoPlacementFacing()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            Assert.That(t.PlacementFacingAt("r1", 3, 3), Is.Null);
            EditUtil.AssertFails(t.RotatePlacement("r1", 3, 3), EditError.InvalidParam);
            Assert.That(t.PlacementFacing, Is.Null);
        }

        // ---- PlaceEntity 방향 인자 ----

        [Test]
        public void PlaceEntity_NullFacingUsesTheAutoRule_AValueIsStored()
        {
            DungeonEditor e = Corridor();
            Assert.That(Entity(e, e.PlaceEntity("r1", EntityType.DoorLocked, 5, 3, null).NewId).Facing, Is.EqualTo(90));
            Assert.That(Entity(e, e.PlaceEntity("r1", EntityType.DoorLocked, 3, 3, 90).NewId).Facing, Is.EqualTo(90));
            Assert.That(Entity(e, e.PlaceEntity("r1", EntityType.DoorLocked, 7, 3, 0).NewId).Facing, Is.EqualTo(0));
        }

        [Test]
        public void PlaceEntity_RejectsABadFacing_Atomically()
        {
            DungeonEditor e = EditUtil.New();
            string json = EditUtil.Json(e);
            int revision = e.Revision;
            bool canUndo = e.CanUndo;

            EditUtil.AssertFails(e.PlaceEntity("r1", EntityType.KeySmall, 3, 3, 90), EditError.UnsupportedType);
            EditUtil.AssertFails(e.PlaceEntity("r1", EntityType.DoorLocked, 3, 3, 45), EditError.InvalidParam);

            Assert.That(EditUtil.Json(e), Is.EqualTo(json));
            Assert.That(e.Revision, Is.EqualTo(revision));
            Assert.That(e.CanUndo, Is.EqualTo(canUndo));
        }

        // ---- CheckPlaceEntity ----

        [Test]
        public void CheckPlaceEntity_ReportsTheSameErrorAsPlaceEntity_WithoutChangingAnything()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.KeySmall, 3, 3));
            EditUtil.AssertOk(e.SetTile("r1", 8, 3, TileLegend.Wall));
            EditUtil.AssertOk(e.SetTile("r1", 9, 3, TileLegend.Pit));

            var cases = new List<KeyValuePair<string, int[]>>
            {
                new KeyValuePair<string, int[]>("r1", new[] { 6, 6 }),   // 빈 바닥: 놓을 수 있음
                new KeyValuePair<string, int[]>("r1", new[] { 3, 3 }),   // 점유
                new KeyValuePair<string, int[]>("r1", new[] { 8, 3 }),   // 벽
                new KeyValuePair<string, int[]>("r1", new[] { 9, 3 }),   // 구덩이
                new KeyValuePair<string, int[]>("r1", new[] { 2, 2 }),   // 시작 예약 칸
                new KeyValuePair<string, int[]>("r1", new[] { -1, 0 }),  // 방 밖
                new KeyValuePair<string, int[]>("zz", new[] { 3, 4 }),   // 없는 방
            };

            foreach (EntityType type in new[] { EntityType.KeySmall, EntityType.DoorLocked, EntityType.BlockReset, EntityType.Unknown })
            {
                foreach (KeyValuePair<string, int[]> c in cases)
                {
                    DungeonEditor probe = EditUtil.New();
                    EditUtil.AssertOk(probe.PlaceEntity("r1", EntityType.KeySmall, 3, 3));
                    EditUtil.AssertOk(probe.SetTile("r1", 8, 3, TileLegend.Wall));
                    EditUtil.AssertOk(probe.SetTile("r1", 9, 3, TileLegend.Pit));

                    string json = EditUtil.Json(probe);
                    int revision = probe.Revision;
                    EditError check = probe.CheckPlaceEntity(c.Key, type, c.Value[0], c.Value[1]);
                    Assert.That(EditUtil.Json(probe), Is.EqualTo(json), "the check changes nothing");
                    Assert.That(probe.Revision, Is.EqualTo(revision));

                    EditResult placed = probe.PlaceEntity(c.Key, type, c.Value[0], c.Value[1]);
                    string label = type + " at " + c.Key + " " + c.Value[0] + "," + c.Value[1];
                    if (check == EditError.None)
                    {
                        Assert.That(placed.Ok, Is.True, label);
                    }
                    else
                    {
                        Assert.That(placed.Ok, Is.False, label);
                        Assert.That(placed.Error, Is.EqualTo(check), label);
                    }
                }
            }
        }

        [Test]
        public void CheckPlaceEntity_CoversTheResetAdjacencyAndTheLimits()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.PushBlock, 5, 5));
            Assert.That(e.CheckPlaceEntity("r1", EntityType.BlockReset, 5, 6), Is.EqualTo(EditError.AdjacentBlockAndReset));
            Assert.That(e.CheckPlaceEntity("r1", EntityType.BlockReset, 8, 6), Is.EqualTo(EditError.None));

            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.BlockReset, 8, 6));
            Assert.That(e.CheckPlaceEntity("r1", EntityType.BlockReset, 3, 6), Is.EqualTo(EditError.LimitReached), "one reset pillar per room");
        }

        [Test]
        public void CheckPlaceEntity_ReportsTheEntityCountLimit()
        {
            DungeonEditor e = EditUtil.New();
            EditResult added = e.AddRoom(DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight);
            EditUtil.AssertOk(added);
            string room = e.Snapshot().Rooms[1].Id;

            int placed = 0;
            for (int y = 0; y < DungeonLimits.MaxRoomHeight; y++)
            {
                for (int x = 0; x < DungeonLimits.MaxRoomWidth; x++)
                {
                    if (placed < DungeonLimits.MaxEntitiesPerRoom && e.CheckPlaceEntity(room, EntityType.KeySmall, x, y) == EditError.None)
                    {
                        EditUtil.AssertOk(e.PlaceEntity(room, EntityType.KeySmall, x, y));
                        placed++;
                    }
                }
            }

            Assert.That(placed, Is.EqualTo(DungeonLimits.MaxEntitiesPerRoom), "the room is big enough to hit the limit");

            for (int y = 0; y < DungeonLimits.MaxRoomHeight; y++)
            {
                for (int x = 0; x < DungeonLimits.MaxRoomWidth; x++)
                {
                    EditError check = e.CheckPlaceEntity(room, EntityType.KeySmall, x, y);
                    if (check != EditError.Occupied && check != EditError.NotFloor && check != EditError.ReservedCell && check != EditError.OutOfRange)
                    {
                        Assert.That(check, Is.EqualTo(EditError.TooManyEntities));
                        Assert.That(e.PlaceEntity(room, EntityType.KeySmall, x, y).Error, Is.EqualTo(EditError.TooManyEntities));
                        return;
                    }
                }
            }

            Assert.Fail("no free cell left to test the limit on");
        }
    }
}
