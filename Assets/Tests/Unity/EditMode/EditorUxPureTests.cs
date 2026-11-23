using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-1-editor-ux.md §4.5, §4.6, §5 조건 6: 미니맵 레이아웃 계산, 번호/라벨 계산(순수 함수).</summary>
    public class EditorUxPureTests
    {
        private static RoomData Room(string id, int sx, int sy, params EntityData[] entities)
        {
            return new RoomData
            {
                Id = id,
                Size = new GridSize(5, 5),
                Layout = new LayoutData(sx, sy),
                Entities = new List<EntityData>(entities)
            };
        }

        private static EntityData Sw(string id, params string[] targets)
        {
            return new EntityData { Id = id, Type = EntityType.Switch, Params = new EntityParams { Targets = new List<string>(targets) } };
        }

        private static EntityData Door(string id)
        {
            return new EntityData { Id = id, Type = EntityType.DoorSwitch };
        }

        private static LinkData Link(string a, int ax, int ay, string b, int bx, int by, bool oneWay = false)
        {
            return new LinkData
            {
                From = new EndpointData { Room = a, Pos = new GridPos(ax, ay) },
                To = new EndpointData { Room = b, Pos = new GridPos(bx, by) },
                OneWay = oneWay
            };
        }

        private static DungeonData Dungeon(List<RoomData> rooms, params LinkData[] links)
        {
            return new DungeonData { Rooms = rooms, Links = new List<LinkData>(links) };
        }

        // ---- 번호 ----

        [Test]
        public void Numbers_PairedSwitchesInIdOrder_DoorsGetTheSameNumber()
        {
            DungeonData d = Dungeon(new List<RoomData>
            {
                Room("r1", 0, 0, Sw("e10", "e11"), Sw("e2", "e3"), Door("e3"), Door("e11"))
            });
            ConnectionLabelSet set = ConnectionLabels.Compute(d);
            Assert.AreEqual("S1", set.Entities["e2"].Text, "e2 was placed before e10");
            Assert.AreEqual("S2", set.Entities["e10"].Text);
            Assert.AreEqual("D1", set.Entities["e3"].Text);
            Assert.AreEqual("D2", set.Entities["e11"].Text);
            Assert.IsFalse(set.Entities["e3"].Warn);
        }

        [Test]
        public void UnpairedSwitchAndDoor_AreQuestionMarksInTheWarningState()
        {
            DungeonData d = Dungeon(new List<RoomData> { Room("r1", 0, 0, Sw("e1"), Door("e2"), Sw("e3", "e4"), Door("e4")) });
            ConnectionLabelSet set = ConnectionLabels.Compute(d);
            Assert.AreEqual("S?", set.Entities["e1"].Text);
            Assert.IsTrue(set.Entities["e1"].Warn);
            Assert.AreEqual("D?", set.Entities["e2"].Text);
            Assert.IsTrue(set.Entities["e2"].Warn);
            Assert.AreEqual("S1", set.Entities["e3"].Text, "unpaired switches do not take a number");
            Assert.AreEqual("D1", set.Entities["e4"].Text);
        }

        [Test]
        public void ADoorSharedBySwitches_ListsAllTheirNumbers_AndAMultiDoorSwitchSharesOne()
        {
            DungeonData d = Dungeon(new List<RoomData>
            {
                Room("r1", 0, 0, Sw("e1", "e3", "e4"), Sw("e2", "e3"), Door("e3"), Door("e4"))
            });
            ConnectionLabelSet set = ConnectionLabels.Compute(d);
            Assert.AreEqual("D1,2", set.Entities["e3"].Text);
            Assert.AreEqual("D1", set.Entities["e4"].Text);
        }

        [Test]
        public void OtherEntities_HaveNoNumberLabel_AndNullInputIsHandled()
        {
            DungeonData d = Dungeon(new List<RoomData>
            {
                Room("r1", 0, 0, new EntityData { Id = "e1", Type = EntityType.KeySmall }, null)
            });
            Assert.AreEqual(0, ConnectionLabels.Compute(d).Entities.Count);
            Assert.AreEqual(0, ConnectionLabels.Compute(null).Entities.Count);
            Assert.AreEqual(0, ConnectionLabels.Compute(new DungeonData()).Links.Count);
        }

        [Test]
        public void Numbers_CrossRoomTargets()
        {
            DungeonData d = Dungeon(new List<RoomData> { Room("r1", 0, 0, Sw("e1", "e2")), Room("r2", 1, 0, Door("e2")) });
            ConnectionLabelSet set = ConnectionLabels.Compute(d);
            Assert.AreEqual("S1", set.Entities["e1"].Text);
            Assert.AreEqual("D1", set.Entities["e2"].Text);
        }

        [Test]
        public void LinkedMessage_NamesTheSwitchAndTheDoor_InEitherOrder()
        {
            DungeonData d = Dungeon(new List<RoomData> { Room("r1", 0, 0, Sw("e1", "e2"), Door("e2")) });
            ConnectionLabelSet set = ConnectionLabels.Compute(d);
            string expected = "Switch S1 ↔ Door D1 linked";
            Assert.AreEqual(expected, ConnectionLabels.LinkedMessage(set, "e2", "e1"));
            Assert.AreEqual(expected, ConnectionLabels.LinkedMessage(set, "e1", "e2"));
            Assert.IsNull(ConnectionLabels.LinkedMessage(set, "zz", "e1"));
            Assert.IsNull(ConnectionLabels.LinkedMessage(null, "e1", "e2"));
        }

        // ---- 링크 라벨 ----

        [Test]
        public void LinkLabels_OtherRoomShowsTheRoomId_SameRoomShowsTheCoordinates_OneWayOnlyAtTheSource()
        {
            DungeonData d = Dungeon(
                new List<RoomData> { Room("r1", 0, 0), Room("r2", 1, 0) },
                Link("r1", 1, 1, "r2", 2, 2),
                Link("r1", 3, 3, "r1", 4, 6),
                Link("r2", 0, 0, "r1", 0, 1, true));
            List<EndpointLabel> labels = ConnectionLabels.Compute(d).Links;
            Assert.IsTrue(labels.Any(l => l.RoomId == "r1" && l.X == 1 && l.Y == 1 && l.Text == "→r2"));
            Assert.IsTrue(labels.Any(l => l.RoomId == "r2" && l.X == 2 && l.Y == 2 && l.Text == "→r1"));
            Assert.IsTrue(labels.Any(l => l.RoomId == "r1" && l.X == 3 && l.Y == 3 && l.Text == "→(4,6)"));
            Assert.IsTrue(labels.Any(l => l.RoomId == "r1" && l.X == 4 && l.Y == 6 && l.Text == "→(3,3)"));
            Assert.IsTrue(labels.Any(l => l.RoomId == "r2" && l.X == 0 && l.Y == 0 && l.Text == "→r1"));
            Assert.IsFalse(labels.Any(l => l.RoomId == "r1" && l.X == 0 && l.Y == 1), "a one-way link has no label at its destination");
            Assert.AreEqual(5, labels.Count);
        }

        [Test]
        public void LinkLabels_SkipBrokenLinks()
        {
            DungeonData d = Dungeon(new List<RoomData> { Room("r1", 0, 0) }, new LinkData(), null);
            Assert.AreEqual(0, ConnectionLabels.Compute(d).Links.Count);
        }

        // ---- 미니맵 ----

        private static DungeonData Map(params RoomData[] rooms)
        {
            return Dungeon(new List<RoomData>(rooms));
        }

        [Test]
        public void Minimap_FocusIsTheActiveRoom_AndZoomNeverMovesIt()
        {
            DungeonData d = Map(Room("r1", 0, 0), Room("r2", 2, 1));
            MinimapModel a = MinimapLayout.Build(d, "r1", 0f, 0f, false, 240f, MinimapLayout.MinCell);
            MinimapModel b = MinimapLayout.Build(d, "r1", 0f, 0f, false, 240f, MinimapLayout.MaxCell);
            Assert.AreEqual(0f, a.FocusX);
            Assert.AreEqual(0f, a.FocusY);
            Assert.AreEqual(a.FocusX, b.FocusX, "zoom does not change the focus");
            Assert.AreEqual(a.FocusY, b.FocusY);
            Assert.AreEqual(a.BaseX, b.BaseX);
            Assert.AreEqual(a.BaseY, b.BaseY);
            Assert.IsFalse(a.Clipped);
            Assert.AreEqual(2, a.Rooms.Count);
            Assert.IsTrue(a.Rooms.First(r => r.Id == "r1").Active);
            Assert.AreEqual(MinimapLayout.MaxCell, b.Cell);
        }

        [Test]
        public void Minimap_FractionalPan_MovesTheFocusSmoothly_AndSplitsIntoBaseAndRemainder()
        {
            DungeonData d = Map(Room("r1", 0, 0), Room("r2", 3, 0));
            MinimapModel m = MinimapLayout.Build(d, "r1", 0.3f, 0f, false, 240f, 24f);
            Assert.AreEqual(0.3f, m.FocusX, 1e-4f);
            Assert.AreEqual(0, m.BaseX);
            Assert.AreEqual(0.3f, m.FracX, 1e-4f);
            MinimapModel n = MinimapLayout.Build(d, "r1", 0.6f, 0f, false, 240f, 24f);
            Assert.AreEqual(1, n.BaseX, "past half a slot the base moves on");
            Assert.AreEqual(-0.4f, n.FracX, 1e-4f);
            Assert.AreEqual(n.FocusX, n.BaseX + n.FracX, 1e-4f);
        }

        [Test]
        public void Minimap_EmptySlotsAppearOnlyInAddMode_AndExcludeRooms()
        {
            DungeonData d = Map(Room("r1", 0, 0), Room("r2", 1, 0));
            Assert.AreEqual(0, MinimapLayout.Build(d, "r1", 0, 0, false).EmptySlots.Count);
            MinimapModel m = MinimapLayout.Build(d, "r1", 0, 0, true);
            Assert.Greater(m.EmptySlots.Count, 0);
            Assert.IsFalse(m.EmptySlots.Any(s => (s.SlotX == 0 || s.SlotX == 1) && s.SlotY == 0));
            Assert.IsTrue(m.EmptySlots.Any(s => s.SlotX == 2 && s.SlotY == 0), "the slot right of the last room is offered");
            float reach = MinimapLayout.VisibleReach(240f, 24f) + 2f;
            Assert.IsTrue(m.EmptySlots.All(s => System.Math.Abs(s.SlotX - m.BaseX) + System.Math.Abs(s.SlotY - m.BaseY) <= reach), "only slots near the view are offered");
            int n = MinimapLayout.EmptySlotReach;
            Assert.IsTrue(m.EmptySlots.Any(s => s.SlotX == 1 + n && s.SlotY == 0), "a slot at the reach limit is offered");
            Assert.IsFalse(m.EmptySlots.Any(s => s.SlotX == 1 + n + 1 && s.SlotY == 0), "farther than the reach is not offered");
            Assert.IsFalse(m.EmptySlots.Any(s => s.SlotX == 1 + n && s.SlotY == 1), "the reach is a Manhattan distance");
        }

        [Test]
        public void Minimap_LinksConnectRoomCentres_SkippingSameRoomLinks()
        {
            DungeonData d = Dungeon(new List<RoomData> { Room("r1", 0, 0), Room("r2", 1, 0), Room("r3", 0, 1) },
                Link("r1", 1, 1, "r2", 1, 1),
                Link("r1", 1, 1, "r1", 2, 2),
                Link("r2", 1, 1, "r3", 1, 1, true));
            MinimapModel m = MinimapLayout.Build(d, "r1", 0, 0, false);
            Assert.AreEqual(2, m.Links.Count);
            Assert.IsFalse(m.Links[0].OneWay);
            Assert.IsTrue(m.Links[1].OneWay);
            Assert.AreEqual("r2", m.Rooms[m.Links[1].FromRoom].Id);
            Assert.AreEqual("r3", m.Rooms[m.Links[1].ToRoom].Id);
        }

        [Test]
        public void Minimap_ALargeSpread_IsClipped_AndThePanStaysInsideTheRoomBounds()
        {
            DungeonData d = Map(Room("r1", 0, 0), Room("r2", 40, 0), Room("r3", 0, 30));
            MinimapModel m = MinimapLayout.Build(d, "r1", 0f, 0f, true, 240f, 24f);
            Assert.IsTrue(m.Clipped);
            Assert.IsTrue(m.Rooms.Any(r => r.Id == "r1"));
            Assert.IsFalse(m.Rooms.Any(r => r.Id == "r2"), "far rooms are out of the view");
            float reach = MinimapLayout.VisibleReach(240f, 24f) + 2f;
            Assert.LessOrEqual(m.EmptySlots.Count, (int)(2 * reach * reach + 4 * reach + 1), "the + slots are bounded");

            MinimapModel far = MinimapLayout.Build(d, "r1", 1000f, 1000f, true, 240f, 24f);
            Assert.AreEqual(40f, far.FocusX);
            Assert.AreEqual(30f, far.FocusY);
            Assert.IsTrue(MinimapLayout.Build(d, "r1", 1000f, 0f, true, 240f, 24f).Rooms.Any(r => r.Id == "r2"), "panning east brings the far room into view");
            MinimapModel back = MinimapLayout.Build(d, "r1", -1000f, -1000f, true, 240f, 24f);
            Assert.AreEqual(0f, back.FocusX);
            Assert.AreEqual(0f, back.FocusY);
            MinimapModel other = MinimapLayout.Build(d, "r2", 0f, 0f, false, 240f, 24f);
            Assert.IsTrue(other.Rooms.Any(r => r.Id == "r2" && r.Active));
            Assert.AreEqual(40f, other.FocusX);
        }

        [Test]
        public void Minimap_ReportsTheClampedPan_SoOneStepBackMovesImmediately()
        {
            var rooms = new List<RoomData>();
            for (int i = 0; i < 12; i++)
            {
                rooms.Add(Room("r" + (i + 1), 0, i));
            }

            DungeonData d = Map(rooms.ToArray());
            MinimapModel far = MinimapLayout.Build(d, "r1", 0f, 1000f, false, 240f, 24f);
            Assert.AreEqual(11f, far.PanY, "the reported pan is the clamped one");
            MinimapModel back = MinimapLayout.Build(d, "r1", 0f, far.PanY - 1f, false, 240f, 24f);
            Assert.AreEqual(far.FocusY - 1f, back.FocusY);
        }


        [Test]
        public void Minimap_EmptySlotsStayInsideTheAllowedLayoutRange()
        {
            DungeonData d = Map(Room("r1", 64, 64));
            MinimapModel m = MinimapLayout.Build(d, "r1", 0, 0, true);
            Assert.IsTrue(m.EmptySlots.All(s => DungeonLayout.InRange(s.SlotX, s.SlotY)));
            Assert.IsFalse(m.EmptySlots.Any(s => s.SlotX == 65), "slots outside the range are not offered");
        }

        [Test]
        public void Minimap_RoomsWithoutLayoutUseTheAutoLayout_AndEmptyDungeonsDoNotThrow()
        {
            var a = new RoomData { Id = "a", Size = new GridSize(3, 3), Entities = new List<EntityData>() };
            var b = new RoomData { Id = "b", Size = new GridSize(3, 3), Entities = new List<EntityData>() };
            MinimapModel m = MinimapLayout.Build(Dungeon(new List<RoomData> { a, b }), "a", 0, 0, false);
            Assert.AreEqual(2, m.Rooms.Count);
            Assert.AreEqual(m.Rooms[0].SlotY, m.Rooms[1].SlotY);
            Assert.AreEqual(m.Rooms[0].SlotX + 1, m.Rooms[1].SlotX);

            MinimapModel empty = MinimapLayout.Build(new DungeonData { Rooms = new List<RoomData>(), Links = new List<LinkData>() }, null, 0, 0, true);
            Assert.AreEqual(0, empty.Rooms.Count);
            Assert.AreEqual(0, MinimapLayout.Build(null, null, 0, 0, true).Rooms.Count);
        }
    }
}
