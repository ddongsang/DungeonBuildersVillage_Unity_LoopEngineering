using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-1-editor-ux.md §4.3, §5 조건 4.</summary>
    public class AutoLinkTests
    {
        private static string Place(DungeonEditor e, EntityType t, int x, int y, string room = "r1")
        {
            EditResult r = e.PlaceEntity(room, t, x, y);
            EditUtil.AssertOk(r);
            return r.NewId;
        }

        private static List<string> Targets(DungeonEditor e, string sw)
        {
            return e.SwitchTargets(sw);
        }

        [Test]
        public void SwitchThenDoor_LinksOnTheDoor()
        {
            DungeonEditor e = EditUtil.New();
            EditResult sw = e.PlaceEntity("r1", EntityType.Switch, 3, 3);
            Assert.IsNull(sw.AutoLinkedId);
            CollectionAssert.IsEmpty(Targets(e, sw.NewId));
            EditResult d = e.PlaceEntity("r1", EntityType.DoorSwitch, 4, 3);
            Assert.AreEqual(sw.NewId, d.AutoLinkedId);
            CollectionAssert.AreEqual(new[] { d.NewId }, Targets(e, sw.NewId));
        }

        [Test]
        public void DoorThenSwitch_LinksOnTheSwitch()
        {
            DungeonEditor e = EditUtil.New();
            EditResult d = e.PlaceEntity("r1", EntityType.DoorSwitch, 4, 3);
            Assert.IsNull(d.AutoLinkedId);
            EditResult sw = e.PlaceEntity("r1", EntityType.Switch, 3, 3);
            Assert.AreEqual(d.NewId, sw.AutoLinkedId);
            CollectionAssert.AreEqual(new[] { d.NewId }, Targets(e, sw.NewId));
        }

        [Test]
        public void ManyDoorsThenSwitches_PairOneToOneEarliestFirst()
        {
            DungeonEditor e = EditUtil.New();
            string d1 = Place(e, EntityType.DoorSwitch, 2, 2);
            string d2 = Place(e, EntityType.DoorSwitch, 3, 2);
            string d3 = Place(e, EntityType.DoorSwitch, 4, 2);
            string s1 = Place(e, EntityType.Switch, 2, 4);
            string s2 = Place(e, EntityType.Switch, 3, 4);
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s1), "a switch takes only one door");
            CollectionAssert.AreEqual(new[] { d2 }, Targets(e, s2));
            string s3 = Place(e, EntityType.Switch, 4, 4);
            CollectionAssert.AreEqual(new[] { d3 }, Targets(e, s3));
            string s4 = Place(e, EntityType.Switch, 5, 4);
            CollectionAssert.IsEmpty(Targets(e, s4), "no unpaired door left");
        }

        [Test]
        public void ManySwitchesThenDoors_PairOneToOneEarliestFirst()
        {
            DungeonEditor e = EditUtil.New();
            string s1 = Place(e, EntityType.Switch, 2, 4);
            string s2 = Place(e, EntityType.Switch, 3, 4);
            string s3 = Place(e, EntityType.Switch, 4, 4);
            string d1 = Place(e, EntityType.DoorSwitch, 2, 2);
            string d2 = Place(e, EntityType.DoorSwitch, 3, 2);
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s1));
            CollectionAssert.AreEqual(new[] { d2 }, Targets(e, s2));
            CollectionAssert.IsEmpty(Targets(e, s3));
            string d3 = Place(e, EntityType.DoorSwitch, 3, 3);
            CollectionAssert.AreEqual(new[] { d3 }, Targets(e, s3));
        }

        [Test]
        public void LinksAcrossRooms()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            string sw = Place(e, EntityType.Switch, 3, 3, "r1");
            string door = Place(e, EntityType.DoorSwitch, 2, 2, "r2");
            CollectionAssert.AreEqual(new[] { door }, Targets(e, sw));
            Assert.AreEqual(0, e.Validate().Count);
        }

        [Test]
        public void AutoLinkedId_ReportsThePartner()
        {
            DungeonEditor e = EditUtil.New();
            string key = Place(e, EntityType.KeySmall, 2, 2);
            EditResult r = e.PlaceEntity("r1", EntityType.DoorLocked, 3, 2);
            Assert.IsNull(r.AutoLinkedId, "other entity types never auto-link");
            Assert.IsNotNull(key);
        }

        [Test]
        public void OneCommandIsOneUndoStep()
        {
            DungeonEditor e = EditUtil.New();
            Place(e, EntityType.Switch, 3, 3);
            string before = EditUtil.Json(e);
            string d = Place(e, EntityType.DoorSwitch, 4, 3);
            EditUtil.AssertOk(e.Undo());
            Assert.AreEqual(before, EditUtil.Json(e), "undo removes the door and the link together");
            EditUtil.AssertOk(e.Redo());
            Assert.IsTrue(EditUtil.Json(e).Contains(d));
            Assert.AreEqual(0, e.Validate().Count);
        }

        [Test]
        public void MoveRemoveUndoRedoAndFromData_NeverAutoLink()
        {
            DungeonEditor e = EditUtil.New();
            string sw = Place(e, EntityType.Switch, 3, 3);
            string door = Place(e, EntityType.DoorSwitch, 4, 3);
            // 연결을 끊고(도구로), 이동/삭제/undo/redo가 다시 잇지 않음을 확인한다.
            EditUtil.AssertOk(e.SetSwitchTargets(sw, new string[0]));
            EditUtil.AssertOk(e.MoveEntity(door, "r1", 5, 3));
            CollectionAssert.IsEmpty(Targets(e, sw));
            string extra = Place(e, EntityType.KeySmall, 6, 3);
            EditUtil.AssertOk(e.RemoveEntity(extra));
            CollectionAssert.IsEmpty(Targets(e, sw));
            EditUtil.AssertOk(e.Undo());
            EditUtil.AssertOk(e.Redo());
            CollectionAssert.IsEmpty(Targets(e, sw));

            // 파일 열기에서도 잇지 않는다.
            EditorOpenResult open = DungeonEditor.FromData(e.Snapshot());
            Assert.IsNotNull(open.Editor, open.Reason);
            CollectionAssert.IsEmpty(open.Editor.SwitchTargets(sw));
        }

        [Test]
        public void RemovingTheSwitch_LetsTheNextSwitchTakeTheDoor()
        {
            DungeonEditor e = EditUtil.New();
            string s1 = Place(e, EntityType.Switch, 3, 3);
            string d1 = Place(e, EntityType.DoorSwitch, 4, 3);
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s1));
            EditUtil.AssertOk(e.RemoveEntity(s1));
            string s2 = Place(e, EntityType.Switch, 5, 3);
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s2));
        }

        [Test]
        public void RemovingTheDoor_LeavesAnUnpairedSwitchForTheNextDoor()
        {
            DungeonEditor e = EditUtil.New();
            string s1 = Place(e, EntityType.Switch, 3, 3);
            string d1 = Place(e, EntityType.DoorSwitch, 4, 3);
            EditUtil.AssertOk(e.RemoveEntity(d1));
            CollectionAssert.IsEmpty(Targets(e, s1));
            string d2 = Place(e, EntityType.DoorSwitch, 5, 3);
            CollectionAssert.AreEqual(new[] { d2 }, Targets(e, s1));
        }

        [Test]
        public void DoorSharedByTwoSwitches_CountsAsPaired()
        {
            DungeonEditor e = EditUtil.New();
            string s1 = Place(e, EntityType.Switch, 3, 3);
            string d1 = Place(e, EntityType.DoorSwitch, 4, 3);
            string s2 = Place(e, EntityType.Switch, 5, 3);
            CollectionAssert.IsEmpty(Targets(e, s2), "d1 is already paired with s1");
            // 도구로 s2도 d1을 대상으로 삼는다(M5에서 허용됨). 새 도어는 짝 없는 스위치가 없으니 짝 없는 도어로 남는다.
            EditUtil.AssertOk(e.SetSwitchTargets(s2, new[] { d1 }));
            string d2 = Place(e, EntityType.DoorSwitch, 6, 3);
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s1));
            CollectionAssert.AreEqual(new[] { d1 }, Targets(e, s2));
            string s3 = Place(e, EntityType.Switch, 2, 3);
            CollectionAssert.AreEqual(new[] { d2 }, Targets(e, s3));
        }

        [Test]
        public void PlacedBefore_OrdersByNumberThenNonNumericAfterwards()
        {
            Assert.IsTrue(DungeonEditor.PlacedBefore("e2", "e10"));
            Assert.IsFalse(DungeonEditor.PlacedBefore("e10", "e2"));
            Assert.IsTrue(DungeonEditor.PlacedBefore("e5", "ext"), "numbered ids come first");
            Assert.IsFalse(DungeonEditor.PlacedBefore("ext", "e5"));
            Assert.IsTrue(DungeonEditor.PlacedBefore("alpha", "beta"));
            Assert.IsFalse(DungeonEditor.PlacedBefore("beta", "alpha"));
            Assert.IsFalse(DungeonEditor.PlacedBefore("e3", "e3"));
        }

        [Test]
        public void ExternalIds_AutoLinkUsesNumbersThenLexicographic()
        {
            // 외부 파일: 숫자 꼬리가 없는 id의 짝 없는 도어 둘, 편집기에서 열고 스위치를 놓는다.
            DungeonData d = EditUtil.New().Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "zeta", Type = EntityType.DoorSwitch, Pos = new GridPos(2, 2) });
            d.Rooms[0].Entities.Add(new EntityData { Id = "alpha", Type = EntityType.DoorSwitch, Pos = new GridPos(3, 2) });
            d.Rooms[0].Entities.Add(new EntityData { Id = "e7", Type = EntityType.DoorSwitch, Pos = new GridPos(4, 2) });
            EditorOpenResult open = DungeonEditor.FromData(d);
            Assert.IsNotNull(open.Editor, open.Reason);
            DungeonEditor e = open.Editor;
            string s1 = Place(e, EntityType.Switch, 2, 4);
            string s2 = Place(e, EntityType.Switch, 3, 4);
            string s3 = Place(e, EntityType.Switch, 4, 4);
            CollectionAssert.AreEqual(new[] { "e7" }, Targets(e, s1));
            CollectionAssert.AreEqual(new[] { "alpha" }, Targets(e, s2));
            CollectionAssert.AreEqual(new[] { "zeta" }, Targets(e, s3));
        }

        [Test]
        public void AutoLink_DoesNotChangeSolveOrSaveBehaviour()
        {
            // 같은 퍼즐을 자동 연결과 도구 연결로 만들면 JSON과 솔버 결과가 같다.
            DungeonEditor a = EditUtil.New();
            string sa = Place(a, EntityType.Switch, 3, 3);
            Place(a, EntityType.DoorSwitch, 4, 3);

            DungeonEditor b = EditUtil.New();
            string sb = Place(b, EntityType.Switch, 3, 3);
            string db = Place(b, EntityType.DoorSwitch, 4, 3);
            EditUtil.AssertOk(b.SetSwitchTargets(sb, new[] { db }));

            Assert.AreEqual(EditUtil.Json(a), EditUtil.Json(b));
            Assert.AreEqual(a.Solve(null, EditUtil.Clock()).Status, b.Solve(null, EditUtil.Clock()).Status);
            Assert.AreEqual(0, a.Validate().Count);
            Assert.IsNotNull(sa);
        }
    }
}
