using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-editor.md §4.2, §5 조건 4.</summary>
    public class EditorToolControllerTests
    {
        private static EditorToolController Tools(DungeonEditor e)
        {
            return new EditorToolController(e);
        }

        [Test]
        public void PaintTools_SetTiles()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Wall));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            t.Select(new ToolSelection(ToolKind.Pit));
            EditUtil.AssertOk(t.Click("r1", 5, 3));
            t.Select(new ToolSelection(ToolKind.Floor));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            string row = e.Snapshot().Rooms[0].Tiles[3];
            Assert.AreEqual('.', row[4]);
            Assert.AreEqual('~', row[5]);
        }

        [Test]
        public void PaintTool_FailureIsReportedAndNothingChanges()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Wall));
            EditUtil.AssertFails(t.Click("r1", 1, 1), EditError.ReservedCell);
            EditUtil.AssertFails(t.Click("zz", 1, 1), EditError.UnknownRoom);
            Assert.AreEqual(0, e.Revision);
        }

        [Test]
        public void EntityTool_PlacesTheSelectedType()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.RepeatPlacement = true; // 한 번 놓기가 기본이 된 뒤에도 도구를 유지해 같은 칸 재시도를 확인한다(docs/specs/_archive/entity-placement.md §4.1)
            t.Select(new ToolSelection(ToolKind.Entity, EntityType.KeyBoss));
            EditResult r = t.Click("r1", 3, 3);
            EditUtil.AssertOk(r);
            Assert.AreEqual(EntityType.KeyBoss, e.Snapshot().Rooms[0].Entities.Single(x => x.Id == r.NewId).Type);
            EditUtil.AssertFails(t.Click("r1", 3, 3), EditError.Occupied);
        }

        [Test]
        public void StartAndGoalTools()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Start));
            EditUtil.AssertOk(t.Click("r1", 2, 2));
            Assert.AreEqual(new GridPos(2, 2), e.Snapshot().Start.Pos);
            t.Select(new ToolSelection(ToolKind.GoalBoss));
            EditUtil.AssertOk(t.Click("r1", 5, 5));
            Assert.AreEqual(GoalType.Boss, e.Snapshot().Goal.Type);
            t.Select(new ToolSelection(ToolKind.GoalExit));
            EditUtil.AssertOk(t.Click("r1", 5, 5));
            Assert.AreEqual(GoalType.Exit, e.Snapshot().Goal.Type);
        }

        [Test]
        public void EraseTool_RemovesEntity_ThenLink_ThenReportsNothing()
        {
            DungeonEditor e = EditUtil.New();
            e.AddRoom(6, 6);
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            e.AddLink("r1", 5, 5, "r2", 1, 1, false);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Erase));

            EditUtil.AssertOk(t.Click("r1", 3, 3));
            Assert.AreEqual(0, e.Snapshot().Rooms[0].Entities.Count);

            EditUtil.AssertOk(t.Click("r2", 1, 1));
            Assert.AreEqual(0, e.Snapshot().Links.Count);

            int rev = e.Revision;
            EditUtil.AssertFails(t.Click("r1", 3, 3), EditError.NothingToErase);
            Assert.AreEqual(rev, e.Revision);
        }

        [Test]
        public void LinkTool_TwoClicks_CreatesLink()
        {
            DungeonEditor e = EditUtil.New();
            e.AddRoom(6, 6);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Link));
            Assert.IsFalse(t.HasPending);
            int rev = e.Revision;
            EditUtil.AssertOk(t.Click("r1", 5, 5));
            Assert.IsTrue(t.HasPending);
            Assert.AreEqual(rev, e.Revision, "the first click does not change the dungeon");
            EditUtil.AssertOk(t.Click("r2", 2, 2));
            Assert.IsFalse(t.HasPending);
            LinkData l = e.Snapshot().Links.Single();
            Assert.AreEqual("r1", l.From.Room);
            Assert.AreEqual("r2", l.To.Room);
            Assert.IsFalse(l.OneWay);
        }

        [Test]
        public void LinkOneWayTool_CreatesOneWayLink()
        {
            DungeonEditor e = EditUtil.New();
            e.AddRoom(6, 6);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.LinkOneWay));
            t.Click("r1", 5, 5);
            t.Click("r2", 2, 2);
            Assert.IsTrue(e.Snapshot().Links.Single().OneWay);
        }

        [Test]
        public void LinkTool_FailedSecondClickKeepsPending_CancelClears()
        {
            DungeonEditor e = EditUtil.New();
            e.AddRoom(6, 6);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Link));
            t.Click("r1", 5, 5);
            EditUtil.AssertFails(t.Click("r2", 0, 0), EditError.NotFloor);
            Assert.IsTrue(t.HasPending);
            Assert.AreEqual("r1", t.PendingFrom.RoomId);
            EditUtil.AssertOk(t.Click("r2", 2, 2));
            Assert.IsFalse(t.HasPending);

            t.Click("r1", 4, 4);
            Assert.IsTrue(t.HasPending);
            t.Cancel();
            Assert.IsFalse(t.HasPending);
        }

        [Test]
        public void SelectingAnotherTool_ClearsPending()
        {
            DungeonEditor e = EditUtil.New();
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.Link));
            t.Click("r1", 4, 4);
            Assert.IsTrue(t.HasPending);
            t.Select(new ToolSelection(ToolKind.Wall));
            Assert.IsFalse(t.HasPending);
        }

        [Test]
        public void SwitchTargetsTool_TogglesDoorsOfTheSelectedSwitch()
        {
            DungeonEditor e = EditUtil.New();
            string sw = e.PlaceEntity("r1", EntityType.Switch, 3, 3).NewId;
            string d1 = e.PlaceEntity("r1", EntityType.DoorSwitch, 4, 3).NewId;
            string d2 = e.PlaceEntity("r1", EntityType.DoorSwitch, 5, 3).NewId;
            string key = e.PlaceEntity("r1", EntityType.KeySmall, 6, 3).NewId;
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.SwitchTargets));

            EditUtil.AssertFails(t.Click("r1", 4, 3), EditError.InvalidParam);
            EditUtil.AssertFails(t.Click("r1", 7, 7), EditError.InvalidParam);
            EditUtil.AssertOk(t.Click("r1", 3, 3));
            Assert.AreEqual(sw, t.PendingSwitch);

            // M5.1: 먼저 놓은 도어 d1은 놓을 때 이미 자동 연결돼 있다. 이 도구는 그 연결을 바꾸거나 추가/제거한다.
            CollectionAssert.AreEqual(new[] { d1 }, e.SwitchTargets(sw));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            CollectionAssert.IsEmpty(e.SwitchTargets(sw));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            EditUtil.AssertOk(t.Click("r1", 5, 3));
            CollectionAssert.AreEqual(new[] { d1, d2 }, e.SwitchTargets(sw));
            EditUtil.AssertOk(t.Click("r1", 4, 3));
            CollectionAssert.AreEqual(new[] { d2 }, e.SwitchTargets(sw));
            EditUtil.AssertFails(t.Click("r1", 6, 3), EditError.InvalidParam);
            Assert.IsTrue(t.HasPending, "a wrong click keeps the selected switch");

            t.Cancel();
            Assert.IsNull(t.PendingSwitch);
            Assert.IsNotNull(key);
        }

        [Test]
        public void SwitchTargetsTool_SwitchRemovedMeanwhile_ResetsPending()
        {
            DungeonEditor e = EditUtil.New();
            string sw = e.PlaceEntity("r1", EntityType.Switch, 3, 3).NewId;
            e.PlaceEntity("r1", EntityType.DoorSwitch, 4, 3);
            EditorToolController t = Tools(e);
            t.Select(new ToolSelection(ToolKind.SwitchTargets));
            t.Click("r1", 3, 3);
            e.RemoveEntity(sw);
            EditUtil.AssertFails(t.Click("r1", 4, 3), EditError.UnknownEntity);
            Assert.IsFalse(t.HasPending);
        }
    }
}
