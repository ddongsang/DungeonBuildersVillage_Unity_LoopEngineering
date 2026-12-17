using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/viewpoint.md §5 조건 3~5: 모든 시점 후보에서 카메라 맞춤, 벽 가림, 칸 집기가 맞는다.</summary>
    public class ViewCameraTests
    {
        private static readonly int[][] RoomSizes = { new[] { 1, 1 }, new[] { 5, 3 }, new[] { 9, 7 }, new[] { 16, 12 }, new[] { 3, 12 } };
        private static readonly float[] Aspects = { 16f / 9f, 4f / 3f };

        [TearDown]
        public void ResetView()
        {
            ViewSetting.Reset();
        }

        /// <summary>월드 점이 프레임 카메라의 화면에서 어디인가(-1..1). 카메라 뒤면 depth가 0 이하.</summary>
        private static Vector2 Ndc(CameraFrame f, Vector3 world, float aspect, out float depth)
        {
            Vector3 offset = world - f.Position;
            Vector3 right = f.Rotation * Vector3.right;
            Vector3 up = f.Rotation * Vector3.up;
            Vector3 forward = f.Rotation * Vector3.forward;
            depth = Vector3.Dot(offset, forward);
            float r = Vector3.Dot(offset, right);
            float u = Vector3.Dot(offset, up);
            if (f.Perspective)
            {
                float tanV = Mathf.Tan(f.FieldOfView * 0.5f * Mathf.Deg2Rad);
                return new Vector2(r / (depth * tanV * aspect), u / (depth * tanV));
            }

            return new Vector2(r / (f.OrthoSize * aspect), u / f.OrthoSize);
        }

        [Test]
        public void Frame_EveryPreset_PutsTheWholeRoomBoxInView()
        {
            foreach (ViewPreset preset in ViewPresets.All)
            {
                ViewSetting.Current = preset;
                foreach (int[] s in RoomSizes)
                {
                    foreach (float aspect in Aspects)
                    {
                        CameraFrame f = QuarterViewCamera.Frame(s[0], s[1], aspect);
                        Assert.AreEqual(preset.Perspective, f.Perspective, preset.Name);
                        for (int x = 0; x < s[0]; x++)
                        {
                            for (int y = 0; y < s[1]; y++)
                            {
                                foreach (float h in new[] { 0f, RoomLayout.NormalWallHeight })
                                {
                                    float depth;
                                    Vector2 n = Ndc(f, RoomLayout.CellToWorld(x, y) + new Vector3(0f, h, 0f), aspect, out depth);
                                    string where = preset.Name + " " + s[0] + "x" + s[1] + " a" + aspect + " cell " + x + "," + y;
                                    Assert.Greater(depth, 0.1f, "in front of the camera: " + where);
                                    Assert.LessOrEqual(Mathf.Abs(n.x), 1.0001f, "horizontal " + where);
                                    Assert.LessOrEqual(Mathf.Abs(n.y), 1.0001f, "vertical " + where);
                                }
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void Frame_EveryPreset_UsesTheRotationOfThePreset_AndLooksAtTheRoomCenter()
        {
            foreach (ViewPreset preset in ViewPresets.All)
            {
                ViewSetting.Current = preset;
                CameraFrame f = QuarterViewCamera.Frame(9, 7, 16f / 9f);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(preset.Pitch, preset.Yaw, 0f), f.Rotation), 0.001f, preset.Name);
                Vector3 center = new Vector3(4f, 0f, -3f);
                float depth;
                Vector2 n = Ndc(f, center, 16f / 9f, out depth);
                Assert.AreEqual(0f, n.x, 1e-3f, preset.Name);
                Assert.AreEqual(0f, n.y, 1e-3f, preset.Name);
            }
        }

        [Test]
        public void Frame_FrontView_PutsTheSouthEdgeOfTheRoomAtTheBottomOfTheScreen()
        {
            ViewSetting.Current = ViewPresets.Top60;
            CameraFrame f = QuarterViewCamera.Frame(9, 7, 16f / 9f);
            float depth;
            Vector2 north = Ndc(f, RoomLayout.CellToWorld(4, 0), 16f / 9f, out depth);
            Vector2 south = Ndc(f, RoomLayout.CellToWorld(4, 6), 16f / 9f, out depth);
            Vector2 west = Ndc(f, RoomLayout.CellToWorld(0, 3), 16f / 9f, out depth);
            Vector2 east = Ndc(f, RoomLayout.CellToWorld(8, 3), 16f / 9f, out depth);
            Assert.Greater(north.y, south.y, "north is up on the screen");
            Assert.Less(west.x, east.x, "west is left on the screen");
        }

        [Test]
        public void WallHeight_FrontView_OnlyTheSouthRowIsLow()
        {
            ViewSetting.Current = ViewPresets.Top60;
            int w = 7;
            int h = 5;
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    float expected = y == h - 1 ? RoomLayout.LowWallHeight : RoomLayout.NormalWallHeight;
                    Assert.AreEqual(expected, RoomLayout.WallHeight(x, y, w, h), 1e-5f, x + "," + y);
                }
            }
        }

        [Test]
        public void Cutaway_FrontView_CoversTheRowsSouthOfThePlayer_WithOneCellOnEachSide()
        {
            ViewSetting.Current = ViewPresets.Top60;
            int px = 5;
            int py = 4;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = 0; dy <= RoomLayout.CutawayReach; dy++)
                {
                    Assert.IsTrue(RoomLayout.InCutaway(px + dx, py + dy, px, py), dx + "," + dy);
                }
            }

            Assert.IsFalse(RoomLayout.InCutaway(px - 2, py, px, py), "two cells to the west");
            Assert.IsFalse(RoomLayout.InCutaway(px + 2, py, px, py), "two cells to the east");
            Assert.IsFalse(RoomLayout.InCutaway(px, py - 1, px, py), "north of the player");
            Assert.IsFalse(RoomLayout.InCutaway(px, py + RoomLayout.CutawayReach + 1, px, py), "too far south");
        }

        [Test]
        public void WallHeightAndCutaway_QuarterView_AreTheMilestone4Rules()
        {
            ViewSetting.Current = ViewPresets.Quarter;
            Assert.AreEqual(RoomLayout.LowWallHeight, RoomLayout.WallHeight(0, 2, 7, 5), 1e-5f, "west column is low");
            Assert.AreEqual(RoomLayout.LowWallHeight, RoomLayout.WallHeight(3, 4, 7, 5), 1e-5f, "south row is low");
            Assert.AreEqual(RoomLayout.NormalWallHeight, RoomLayout.WallHeight(6, 2, 7, 5), 1e-5f, "east column is normal");
            Assert.IsTrue(RoomLayout.InCutaway(3, 6, 5, 4), "-2,+2 is in the cutaway");
            Assert.IsFalse(RoomLayout.InCutaway(6, 4, 5, 4), "+1,0 is not");
        }

        [Test]
        public void PickingARoundTrip_EveryPreset_ReturnsTheCellThatWasProjected()
        {
            const float vw = 1600f;
            const float vh = 900f;
            float aspect = vw / vh;
            foreach (ViewPreset preset in ViewPresets.All)
            {
                ViewSetting.Current = preset;
                Vector3 focus = new Vector3(4f, 0f, -3f);
                CameraFrame f = QuarterViewCamera.FrameAt(focus, 8f);
                for (int x = 0; x < 9; x++)
                {
                    for (int y = 0; y < 7; y++)
                    {
                        Vector3 world = RoomLayout.CellToWorld(x, y);
                        float depth;
                        Vector2 n = Ndc(f, world, aspect, out depth);
                        var screen = new Vector2((n.x + 1f) * 0.5f * vw, (n.y + 1f) * 0.5f * vh);
                        int cx;
                        int cy;
                        Assert.IsTrue(EditPointer.TryScreenToCell(f, 9, 7, screen, vw, vh, out cx, out cy), preset.Name + " " + x + "," + y);
                        Assert.AreEqual(x, cx, preset.Name + " x");
                        Assert.AreEqual(y, cy, preset.Name + " y");
                    }
                }

                float d;
                Vector2 c = Ndc(f, focus, aspect, out d);
                Assert.AreEqual(0f, c.x, 1e-3f, preset.Name + " center x");
                Assert.AreEqual(0f, c.y, 1e-3f, preset.Name + " center y");
            }
        }

        [Test]
        public void SlotVisibility_EveryPreset_TheFocusSlotIsVisible_AndAFarSlotIsNot()
        {
            foreach (ViewPreset preset in ViewPresets.All)
            {
                ViewSetting.Current = preset;
                Vector3 focus = EditWorld.SlotCenter(0, 0);
                Assert.IsTrue(EditWorld.IsSlotVisible(focus, 8f, 16f / 9f, 0, 0), preset.Name);
                Assert.IsFalse(EditWorld.IsSlotVisible(focus, 8f, 16f / 9f, 40, 40), preset.Name);
            }
        }

        [Test]
        public void LabelFacing_FollowsTheCurrentView()
        {
            ViewSetting.Current = ViewPresets.Top55;
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(55f, 0f, 0f), WorldLabels.FacingRotation()), 0.001f);
            ViewSetting.Current = ViewPresets.Quarter;
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.Euler(35f, 45f, 0f), WorldLabels.FacingRotation()), 0.001f);
        }
    }
}
