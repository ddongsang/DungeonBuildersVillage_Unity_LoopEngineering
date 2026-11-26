using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-1-editor-ux.md §4.1, §4.2, §5 조건 2~3.</summary>
    public class LayoutTests
    {
        private static DungeonData Read(string json, out List<ReadError> errors)
        {
            DungeonData d;
            DungeonReader.TryRead(json, out d, out errors);
            return d;
        }

        private static DungeonData TwoRoomData()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            return e.Snapshot();
        }

        // ---- 스키마 ----

        [Test]
        public void Layout_RoundTripsAndIsWrittenWhenPresent()
        {
            DungeonData d = TwoRoomData();
            string json = EditUtil.RoundTrip(d);
            StringAssert.Contains("\"layout\": { \"x\": 0, \"y\": 0 }", json);
            StringAssert.Contains("\"layout\": { \"x\": 1, \"y\": 0 }", json);
            List<ReadError> errors;
            DungeonData back = Read(json, out errors);
            Assert.AreEqual(1, back.Rooms[1].Layout.X);
            Assert.AreEqual(0, back.Rooms[1].Layout.Y);
        }

        [Test]
        public void Layout_MissingIsValidAndNotWritten()
        {
            DungeonData d = TwoRoomData();
            foreach (RoomData r in d.Rooms)
            {
                r.Layout = null;
            }

            string json = EditUtil.RoundTrip(d);
            StringAssert.DoesNotContain("layout", json);
            List<ReadError> errors;
            DungeonData back = Read(json, out errors);
            Assert.IsNull(back.Rooms[0].Layout);
            Assert.AreEqual(0, DungeonValidator.Validate(back).Count);
        }

        [Test]
        public void Layout_UnknownSubfieldIsRejected()
        {
            string json = EditUtil.Json(EditUtil.New()).Replace("\"layout\": { \"x\": 0, \"y\": 0 }", "\"layout\": { \"x\": 0, \"y\": 0, \"z\": 1 }");
            List<ReadError> errors;
            Assert.IsNull(Read(json, out errors));
            Assert.IsTrue(errors.Any(x => x.Code == ReadErrorCode.UnknownField && x.Path == "rooms[0].layout.z"), string.Join(";", errors));
        }

        [Test]
        public void Layout_MissingOrWrongTypedSubfieldIsRejected()
        {
            string json = EditUtil.Json(EditUtil.New()).Replace("\"layout\": { \"x\": 0, \"y\": 0 }", "\"layout\": { \"x\": 0 }");
            List<ReadError> errors;
            Assert.IsNull(Read(json, out errors));
            Assert.IsTrue(errors.Any(x => x.Code == ReadErrorCode.MissingField && x.Path == "rooms[0].layout.y"));

            json = EditUtil.Json(EditUtil.New()).Replace("\"layout\": { \"x\": 0, \"y\": 0 }", "\"layout\": [0, 0]");
            Assert.IsNull(Read(json, out errors));
            Assert.IsTrue(errors.Any(x => x.Code == ReadErrorCode.WrongFieldType && x.Path == "rooms[0].layout"));
        }

        [TestCase(65, 0)]
        [TestCase(0, -65)]
        [TestCase(-65, 65)]
        public void Validator_LayoutOutOfRange(int x, int y)
        {
            DungeonData d = EditUtil.New().Snapshot();
            d.Rooms[0].Layout = new LayoutData(x, y);
            List<ValidationError> errors = DungeonValidator.Validate(d);
            Assert.IsTrue(errors.Any(e => e.Code == ValidationCode.LayoutOutOfRange && e.Path == "rooms[0].layout"));
        }

        [Test]
        public void Validator_LayoutBoundaryIsValid()
        {
            DungeonData d = TwoRoomData();
            d.Rooms[0].Layout = new LayoutData(-64, 64);
            d.Rooms[1].Layout = new LayoutData(64, -64);
            Assert.AreEqual(0, DungeonValidator.Validate(d).Count);
        }

        [Test]
        public void Validator_DuplicateRoomLayout()
        {
            DungeonData d = TwoRoomData();
            d.Rooms[1].Layout = new LayoutData(0, 0);
            List<ValidationError> errors = DungeonValidator.Validate(d);
            Assert.AreEqual(1, errors.Count(e => e.Code == ValidationCode.DuplicateRoomLayout));
            Assert.AreEqual("rooms[1].layout", errors.First(e => e.Code == ValidationCode.DuplicateRoomLayout).Path);
        }

        // ---- 자동 배치 ----

        private static DungeonData Rooms(int count)
        {
            var d = EditUtil.New().Snapshot();
            d.Rooms.Clear();
            for (int i = 0; i < count; i++)
            {
                d.Rooms.Add(new RoomData { Id = "r" + (i + 1), Size = new GridSize(3, 3), Tiles = new List<string> { "###", "#.#", "###" }, Entities = new List<EntityData>() });
            }

            return d;
        }

        [Test]
        public void Resolve_NoLayoutFillsRowMajorWidthFive()
        {
            List<GridPos> slots = DungeonLayout.Resolve(Rooms(7));
            Assert.AreEqual(new GridPos(0, 0), slots[0]);
            Assert.AreEqual(new GridPos(4, 0), slots[4]);
            Assert.AreEqual(new GridPos(0, 1), slots[5]);
            Assert.AreEqual(new GridPos(1, 1), slots[6]);
        }

        [Test]
        public void Resolve_PartialLayoutSkipsTakenSlotsAndIsDeterministic()
        {
            DungeonData d = Rooms(4);
            d.Rooms[1].Layout = new LayoutData(0, 0);
            d.Rooms[3].Layout = new LayoutData(1, 0);
            List<GridPos> a = DungeonLayout.Resolve(d);
            List<GridPos> b = DungeonLayout.Resolve(d);
            Assert.AreEqual(new GridPos(2, 0), a[0]); // (0,0)과 (1,0)은 이미 쓰는 중
            Assert.AreEqual(new GridPos(0, 0), a[1]);
            Assert.AreEqual(new GridPos(3, 0), a[2]);
            Assert.AreEqual(new GridPos(1, 0), a[3]);
            CollectionAssert.AreEqual(a, b);
            Assert.IsNull(d.Rooms[0].Layout, "Resolve must not modify the data");
        }

        [Test]
        public void Resolve_ToleratesNullInput()
        {
            Assert.AreEqual(0, DungeonLayout.Resolve(null).Count);
            Assert.AreEqual(0, DungeonLayout.Resolve(new DungeonData()).Count);
        }

        [Test]
        public void FromData_FillsMissingSlotsAndKeepsExistingOnes()
        {
            DungeonData d = Rooms(3);
            d.Start = new EndpointData { Room = "r1", Pos = new GridPos(1, 1) };
            d.Goal = new GoalData { Room = "r1", Pos = new GridPos(1, 1), Type = GoalType.Exit };
            // 시작과 목표가 같은 칸이면 불변 위반이므로 방을 하나 더 두고 목표를 다른 방으로 옮긴다.
            d.Goal.Room = "r2";
            d.Rooms[2].Layout = new LayoutData(0, 0);
            EditorOpenResult open = DungeonEditor.FromData(d);
            Assert.IsNotNull(open.Editor, open.Reason);
            DungeonData s = open.Editor.Snapshot();
            Assert.IsTrue(s.Rooms.All(r => r.Layout != null));
            Assert.AreEqual(new LayoutData(0, 0).X, s.Rooms[2].Layout.X);
            Assert.AreEqual(s.Rooms.Count, s.Rooms.Select(r => r.Layout.X + "," + r.Layout.Y).Distinct().Count());
            Assert.IsNull(d.Rooms[0].Layout, "FromData must not modify the input");
        }

        [Test]
        public void FromData_RejectsSharedOrOutOfRangeSlots()
        {
            DungeonData d = TwoRoomData();
            d.Rooms[1].Layout = new LayoutData(0, 0);
            Assert.AreEqual(EditError.InvalidDungeon, DungeonEditor.FromData(d).Error);
            d.Rooms[1].Layout = new LayoutData(99, 0);
            Assert.AreEqual(EditError.InvalidDungeon, DungeonEditor.FromData(d).Error);
        }

        // ---- 편집 명령 ----

        [Test]
        public void NewDungeon_RoomIsAtOrigin()
        {
            GridPos slot;
            Assert.IsTrue(EditUtil.New().TryGetRoomLayout("r1", out slot));
            Assert.AreEqual(new GridPos(0, 0), slot);
            Assert.IsFalse(EditUtil.New().TryGetRoomLayout("zz", out slot));
        }

        [Test]
        public void AddRoom_DefaultGoesRightOfLastRoom()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            EditUtil.AssertOk(e.AddRoom(5, 5));
            GridPos slot;
            e.TryGetRoomLayout("r2", out slot);
            Assert.AreEqual(new GridPos(1, 0), slot);
            e.TryGetRoomLayout("r3", out slot);
            Assert.AreEqual(new GridPos(2, 0), slot);
        }

        [Test]
        public void AddRoom_BlockedRight_PicksNearestByManhattanThenYThenX()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5, 1, 0)); // r2
            EditUtil.AssertOk(e.AddRoom(5, 5, 5, 5)); // r3 (5,5) = 마지막 방
            EditUtil.AssertOk(e.SetRoomLayout("r2", 6, 5)); // r3의 오른쪽을 막는다
            EditUtil.AssertOk(e.AddRoom(5, 5));
            GridPos slot;
            e.TryGetRoomLayout("r4", out slot);
            // 거리 1 후보: (5,4), (4,5), (5,6) → y가 가장 작은 (5,4)
            Assert.AreEqual(new GridPos(5, 4), slot);
        }

        [Test]
        public void AddRoom_RightBeyondRange_FallsBackToNearest()
        {
            DungeonEditor g = EditUtil.New();
            EditUtil.AssertOk(g.SetRoomLayout("r1", 64, 0)); // 오른쪽 (65,0)은 범위 밖 = 막힘
            EditUtil.AssertOk(g.AddRoom(5, 5));
            GridPos slot;
            g.TryGetRoomLayout("r2", out slot);
            Assert.AreEqual(new GridPos(64, -1), slot);
        }

        [Test]
        public void AddRoom_AtSlot_Rules()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(5, 5, 0, 0), EditError.Occupied);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(5, 5, 65, 0), EditError.InvalidLayout);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(5, 5, 0, -65), EditError.InvalidLayout);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(2, 5, 3, 3), EditError.OutOfRange);
            EditUtil.AssertOk(e.AddRoom(5, 5, -64, 64));
            GridPos slot;
            e.TryGetRoomLayout("r2", out slot);
            Assert.AreEqual(new GridPos(-64, 64), slot);
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void AddRoom_TooManyRoomsStillReported()
        {
            DungeonEditor e = EditUtil.New();
            for (int i = 1; i < DungeonLimits.MaxRooms; i++)
            {
                EditUtil.AssertOk(e.AddRoom(5, 5));
            }

            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(5, 5), EditError.TooManyRooms);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoom(5, 5, 20, 20), EditError.TooManyRooms);
            Assert.AreEqual(0, e.Validate().Count);
        }

        [Test]
        public void SetRoomLayout_Rules()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5)); // r2 at (1,0)
            EditUtil.AssertFailsAtomically(e, () => e.SetRoomLayout("r2", 0, 0), EditError.Occupied);
            EditUtil.AssertFailsAtomically(e, () => e.SetRoomLayout("r2", 99, 0), EditError.InvalidLayout);
            EditUtil.AssertFailsAtomically(e, () => e.SetRoomLayout("zz", 0, 3), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.SetRoomLayout(null, 0, 3), EditError.UnknownRoom);

            int rev = e.Revision;
            bool canRedo = e.CanRedo;
            EditUtil.AssertOk(e.SetRoomLayout("r2", 1, 0)); // 같은 슬롯: 성공 no-op
            Assert.AreEqual(rev, e.Revision);
            Assert.AreEqual(canRedo, e.CanRedo);

            EditUtil.AssertOk(e.SetRoomLayout("r2", 5, 5));
            GridPos slot;
            e.TryGetRoomLayout("r2", out slot);
            Assert.AreEqual(new GridPos(5, 5), slot);
            EditUtil.AssertOk(e.AddRoom(5, 5, 1, 0)); // 비워진 슬롯을 다시 쓸 수 있다
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void SetRoomLayout_AndAddRoom_UndoRedo()
        {
            DungeonEditor e = EditUtil.New();
            string j0 = EditUtil.Json(e);
            EditUtil.AssertOk(e.AddRoom(5, 5, 3, 3));
            string j1 = EditUtil.Json(e);
            EditUtil.AssertOk(e.SetRoomLayout("r2", 4, 4));
            string j2 = EditUtil.Json(e);
            EditUtil.AssertOk(e.Undo());
            Assert.AreEqual(j1, EditUtil.Json(e));
            EditUtil.AssertOk(e.Undo());
            Assert.AreEqual(j0, EditUtil.Json(e));
            EditUtil.AssertOk(e.Redo());
            EditUtil.AssertOk(e.Redo());
            Assert.AreEqual(j2, EditUtil.Json(e));
        }

        [Test]
        public void SwapRoomLayouts_SwapsSlotsAndKeepsContent()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5, 3, 4)); // r2
            GridPos s1;
            GridPos s2;
            e.TryGetRoomLayout("r1", out s1);
            string tilesBefore = EditUtil.Json(e);
            EditUtil.AssertOk(e.SwapRoomLayouts("r1", "r2"));
            GridPos n1;
            GridPos n2;
            e.TryGetRoomLayout("r1", out n1);
            e.TryGetRoomLayout("r2", out n2);
            e.TryGetRoomLayout("r2", out s2);
            Assert.AreEqual(new GridPos(3, 4), n1);
            Assert.AreEqual(s1, n2);
            Assert.AreNotEqual(tilesBefore, EditUtil.Json(e));
            Assert.AreEqual(0, e.Validate().Count);
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void SwapRoomLayouts_SameRoomIsNoOp_AndUnknownFailsAtomically()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            int rev = e.Revision;
            EditUtil.AssertOk(e.SwapRoomLayouts("r2", "r2"));
            Assert.AreEqual(rev, e.Revision);
            EditUtil.AssertFailsAtomically(e, () => e.SwapRoomLayouts("r1", "zz"), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.SwapRoomLayouts("zz", "r1"), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.SwapRoomLayouts(null, "r1"), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.SwapRoomLayouts("r1", null), EditError.UnknownRoom);
        }

        [Test]
        public void SwapRoomLayouts_UndoRedoIsOneStep()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5, 3, 3));
            string j1 = EditUtil.Json(e);
            EditUtil.AssertOk(e.SwapRoomLayouts("r1", "r2"));
            string j2 = EditUtil.Json(e);
            EditUtil.AssertOk(e.Undo());
            Assert.AreEqual(j1, EditUtil.Json(e));
            EditUtil.AssertOk(e.Redo());
            Assert.AreEqual(j2, EditUtil.Json(e));
        }

        [Test]
        public void RemoveRoom_FreesItsSlot()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5, 2, 2));
            EditUtil.AssertFails(e.AddRoom(5, 5, 2, 2), EditError.Occupied);
            EditUtil.AssertOk(e.RemoveRoom("r2"));
            EditUtil.AssertOk(e.AddRoom(5, 5, 2, 2));
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void Layout_DoesNotAffectCostSolveOrValidation()
        {
            DungeonEditor a = EditUtil.New();
            DungeonEditor b = EditUtil.New();
            EditUtil.AssertOk(a.AddRoom(5, 5, 1, 0));
            EditUtil.AssertOk(b.AddRoom(5, 5, 30, -20));
            Assert.AreEqual(a.Cost().Build, b.Cost().Build);
            Assert.AreEqual(a.Cost().UpkeepPerHour, b.Cost().UpkeepPerHour);
            Assert.AreEqual(a.Solve(null, EditUtil.Clock()).Status, b.Solve(null, EditUtil.Clock()).Status);
            Assert.AreEqual(a.Validate().Count, b.Validate().Count);
        }
    }
}
