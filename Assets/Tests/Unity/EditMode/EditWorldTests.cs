using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-1-editor-ux.md §5 조건 6: 월드 -> 방/칸 변환(여러 슬롯, 경계), 슬롯 겹침 없음, 보이는 방 판정.</summary>
    public class EditWorldTests
    {
        // 쿼터뷰 프리셋의 동작을 검사한다. 기본 시점과 무관하게 명시한다.
        [SetUp]
        public void UseQuarterView()
        {
            ViewSetting.Current = ViewPresets.Quarter;
        }

        [TearDown]
        public void ResetViewSetting()
        {
            ViewSetting.Reset();
        }

        private const float ViewW = 1600f;
        private const float ViewH = 900f;

        private static RoomPlacement Room(string id, int sx, int sy, int w, int h)
        {
            return new RoomPlacement { Id = id, SlotX = sx, SlotY = sy, W = w, H = h };
        }

        private static Vector2 Project(CameraFrame f, Vector3 world)
        {
            Vector3 right = f.Rotation * Vector3.right;
            Vector3 up = f.Rotation * Vector3.up;
            Vector3 d = world - f.Position;
            float nx = Vector3.Dot(d, right) / (f.OrthoSize * ViewW / ViewH);
            float ny = Vector3.Dot(d, up) / f.OrthoSize;
            return new Vector2((nx + 1f) * 0.5f * ViewW, (ny + 1f) * 0.5f * ViewH);
        }

        [Test]
        public void EveryCell_OfEverySlot_RoundTripsThroughTheWorld()
        {
            var rooms = new List<RoomPlacement>
            {
                Room("a", 0, 0, 11, 8), Room("b", 1, 0, 3, 3), Room("c", -2, 3, 16, 12), Room("d", 5, -4, 9, 7), Room("e", 0, 1, 5, 12)
            };
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int y = 0; y < rooms[i].H; y++)
                {
                    for (int x = 0; x < rooms[i].W; x++)
                    {
                        Vector3 w = EditWorld.CellToWorld(rooms[i], x, y);
                        int idx, cx, cy;
                        Assert.IsTrue(EditWorld.TryPick(rooms, w, out idx, out cx, out cy), rooms[i].Id + " " + x + "," + y);
                        Assert.AreEqual(i, idx);
                        Assert.AreEqual(x, cx);
                        Assert.AreEqual(y, cy);
                    }
                }
            }
        }

        [Test]
        public void ScreenToGround_ThenPick_FindsTheCellUnderTheCursor_InAFarSlot()
        {
            var rooms = new List<RoomPlacement> { Room("a", 0, 0, 11, 8), Room("b", 2, 1, 9, 7) };
            CameraFrame f = QuarterViewCamera.FrameAt(EditWorld.SlotCenter(1, 0), 30f);
            for (int y = 0; y < 7; y++)
            {
                for (int x = 0; x < 9; x++)
                {
                    Vector2 s = Project(f, EditWorld.CellToWorld(rooms[1], x, y));
                    Vector3 ground;
                    Assert.IsTrue(EditPointer.TryScreenToGround(f, s, ViewW, ViewH, out ground));
                    int idx, cx, cy;
                    Assert.IsTrue(EditWorld.TryPick(rooms, ground, out idx, out cx, out cy));
                    Assert.AreEqual(1, idx);
                    Assert.AreEqual(x, cx);
                    Assert.AreEqual(y, cy);
                }
            }
        }

        [Test]
        public void OutsideEveryRoom_PicksNothing()
        {
            var rooms = new List<RoomPlacement> { Room("a", 0, 0, 11, 8), Room("b", 1, 0, 11, 8) };
            int idx, x, y;
            Assert.IsFalse(EditWorld.TryPick(rooms, new Vector3(-20f, 0f, 0f), out idx, out x, out y));
            // 두 방 사이 여백.
            Vector3 gap = (EditWorld.CellToWorld(rooms[0], 10, 4) + EditWorld.CellToWorld(rooms[1], 0, 4)) * 0.5f;
            Assert.IsFalse(EditWorld.TryPick(rooms, gap, out idx, out x, out y), "the gap between slots belongs to no room");
            Assert.IsFalse(EditWorld.TryPick(null, Vector3.zero, out idx, out x, out y));
        }

        [Test]
        public void TheCellJustOutsideTheEdge_IsNotInTheRoom()
        {
            RoomPlacement r = Room("a", 3, -2, 7, 5);
            int x, y;
            Assert.IsFalse(EditWorld.TryWorldToCell(r, EditWorld.CellToWorld(r, -1, 0), out x, out y));
            Assert.IsFalse(EditWorld.TryWorldToCell(r, EditWorld.CellToWorld(r, 7, 0), out x, out y));
            Assert.IsFalse(EditWorld.TryWorldToCell(r, EditWorld.CellToWorld(r, 0, -1), out x, out y));
            Assert.IsFalse(EditWorld.TryWorldToCell(r, EditWorld.CellToWorld(r, 0, 5), out x, out y));
            Assert.IsTrue(EditWorld.TryWorldToCell(r, EditWorld.CellToWorld(r, 6, 4), out x, out y));
        }

        [Test]
        public void RoomsOfAnyAllowedSize_NeverOverlapTheirNeighbouringSlots()
        {
            var big = Room("a", 0, 0, DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight);
            var right = Room("b", 1, 0, DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight);
            var below = Room("c", 0, 1, DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight);
            float bigMaxX = EditWorld.CellToWorld(big, big.W - 1, 0).x + 0.5f;
            float rightMinX = EditWorld.CellToWorld(right, 0, 0).x - 0.5f;
            Assert.Less(bigMaxX, rightMinX);
            float bigMinZ = EditWorld.CellToWorld(big, 0, big.H - 1).z - 0.5f;
            float belowMaxZ = EditWorld.CellToWorld(below, 0, 0).z + 0.5f;
            Assert.Less(belowMaxZ, bigMinZ);
        }

        [Test]
        public void WorldToSlot_IsTheInverseOfSlotCenter()
        {
            int sx, sy;
            EditWorld.WorldToSlot(EditWorld.SlotCenter(-3, 7), out sx, out sy);
            Assert.AreEqual(-3, sx);
            Assert.AreEqual(7, sy);
        }

        [Test]
        public void Placements_UseLayoutOrTheAutoLayout()
        {
            var d = new DungeonData
            {
                Rooms = new List<RoomData>
                {
                    new RoomData { Id = "r1", Size = new GridSize(5, 5), Layout = new LayoutData(2, 2) },
                    new RoomData { Id = "r2", Size = new GridSize(7, 4) }
                }
            };
            List<RoomPlacement> p = EditWorld.Placements(d);
            Assert.AreEqual(2, p.Count);
            Assert.AreEqual(2, p[0].SlotX);
            Assert.AreEqual(2, p[0].SlotY);
            Assert.AreEqual(0, p[1].SlotX, "r2 takes the first free auto slot");
            Assert.AreEqual(0, p[1].SlotY);
            Assert.AreEqual(7, p[1].W);
            RoomPlacement found;
            Assert.IsTrue(EditWorld.TryFind(p, "r2", out found));
            Assert.IsFalse(EditWorld.TryFind(p, "zz", out found));
            Assert.AreEqual(0, EditWorld.Placements(null).Count);
        }

        [Test]
        public void SlotVisibility_NearIsVisible_FarIsNot_AndZoomOutShowsMore()
        {
            Vector3 focus = EditWorld.SlotCenter(0, 0);
            float aspect = 16f / 9f;
            Assert.IsTrue(EditWorld.IsSlotVisible(focus, 10f, aspect, 0, 0));
            Assert.IsTrue(EditWorld.IsSlotVisible(focus, 10f, aspect, 1, 0));
            Assert.IsFalse(EditWorld.IsSlotVisible(focus, 10f, aspect, 30, 0));
            Assert.IsFalse(EditWorld.IsSlotVisible(focus, 10f, aspect, 0, -30));
            Assert.IsFalse(EditWorld.IsSlotVisible(focus, 10f, aspect, 4, 0));
            Assert.IsTrue(EditWorld.IsSlotVisible(focus, EditorCameraRig.MaxOrthoSize, aspect, 4, 0));
            // 보이는 화면 점의 슬롯은 항상 보이는 것으로 판정된다(보수적).
            CameraFrame f = QuarterViewCamera.FrameAt(focus, 12f);
            foreach (Vector2 corner in new[] { new Vector2(0f, 0f), new Vector2(ViewW, 0f), new Vector2(0f, ViewH), new Vector2(ViewW, ViewH) })
            {
                Vector3 ground;
                Assert.IsTrue(EditPointer.TryScreenToGround(f, corner, ViewW, ViewH, out ground));
                int sx, sy;
                EditWorld.WorldToSlot(ground, out sx, out sy);
                Assert.IsTrue(EditWorld.IsSlotVisible(focus, 12f, ViewW / ViewH, sx, sy), "corner slot " + sx + "," + sy);
            }
        }

        [Test]
        public void FrameAt_PutsTheFocusAtTheScreenCentre()
        {
            Vector3 focus = new Vector3(13f, 0f, -7f);
            CameraFrame f = QuarterViewCamera.FrameAt(focus, 20f);
            Vector3 ground;
            Assert.IsTrue(EditPointer.TryScreenToGround(f, new Vector2(ViewW * 0.5f, ViewH * 0.5f), ViewW, ViewH, out ground));
            Assert.AreEqual(focus.x, ground.x, 0.001f);
            Assert.AreEqual(focus.z, ground.z, 0.001f);
            Assert.AreEqual(20f, f.OrthoSize);
        }
    }
}
