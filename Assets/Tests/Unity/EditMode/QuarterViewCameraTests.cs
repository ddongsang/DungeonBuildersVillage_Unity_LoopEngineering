using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m4-unity-view.md §5 조건 9: 카메라 Frame과 벽 높이는 순수 함수라 EditMode에서 검증한다.</summary>
    public class QuarterViewCameraTests
    {
        private static readonly int[][] RoomSizes =
        {
            new[] { 5, 3 }, new[] { 9, 7 }, new[] { 9, 5 }, new[] { 16, 12 }, new[] { 1, 1 }, new[] { 3, 12 }
        };

        private static readonly float[] Aspects = { 16f / 9f, 4f / 3f, 1f, 9f / 16f };

        [Test]
        public void Frame_UsesFixedQuarterViewRotation()
        {
            CameraFrame f = QuarterViewCamera.Frame(9, 7, 16f / 9f);
            Quaternion expected = Quaternion.Euler(QuarterViewCamera.PitchDegrees, QuarterViewCamera.YawDegrees, 0f);
            Assert.AreEqual(0f, Quaternion.Angle(expected, f.Rotation), 0.001f);
        }

        [Test]
        public void Frame_LooksAtRoomCenter_FromNearCorner()
        {
            foreach (int[] s in RoomSizes)
            {
                CameraFrame f = QuarterViewCamera.Frame(s[0], s[1], 16f / 9f);
                Vector3 center = new Vector3((s[0] - 1) * 0.5f, 0f, -(s[1] - 1) * 0.5f);
                Vector3 toCenter = center - f.Position;
                Vector3 forward = f.Rotation * Vector3.forward;
                Vector3 right = f.Rotation * Vector3.right;
                Vector3 up = f.Rotation * Vector3.up;
                Assert.AreEqual(0f, Vector3.Dot(toCenter, right), 0.001f, "centered horizontally");
                Assert.AreEqual(0f, Vector3.Dot(toCenter, up), 0.001f, "centered vertically");
                Assert.Greater(Vector3.Dot(toCenter, forward), 0f);
                Assert.Less(f.Position.x, center.x, "camera on the low-x side");
                Assert.Less(f.Position.z, center.z, "camera on the high-tile-y side");
            }
        }

        [Test]
        public void Frame_WholeRoomBoxFitsInView()
        {
            foreach (int[] s in RoomSizes)
            {
                foreach (float aspect in Aspects)
                {
                    CameraFrame f = QuarterViewCamera.Frame(s[0], s[1], aspect);
                    Vector3 right = f.Rotation * Vector3.right;
                    Vector3 up = f.Rotation * Vector3.up;
                    for (int x = 0; x < s[0]; x++)
                    {
                        for (int y = 0; y < s[1]; y++)
                        {
                            foreach (float h in new[] { 0f, RoomLayout.NormalWallHeight })
                            {
                                Vector3 world = RoomLayout.CellToWorld(x, y) + new Vector3(0f, h, 0f);
                                Vector3 offset = world - f.Position;
                                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(offset, up)), f.OrthoSize + 0.001f, "vertical " + s[0] + "x" + s[1]);
                                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(offset, right)), f.OrthoSize * aspect + 0.001f, "horizontal " + s[0] + "x" + s[1] + " a" + aspect);
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void Frame_BiggerRoomNeedsBiggerView_AndNonPositiveAspectFallsBack()
        {
            Assert.Greater(QuarterViewCamera.Frame(16, 12, 16f / 9f).OrthoSize, QuarterViewCamera.Frame(5, 3, 16f / 9f).OrthoSize);
            Assert.AreEqual(QuarterViewCamera.Frame(9, 7, 16f / 9f).OrthoSize, QuarterViewCamera.Frame(9, 7, 0f).OrthoSize, 0.0001f);
        }

        [Test]
        public void Frame_IsDeterministic()
        {
            CameraFrame a = QuarterViewCamera.Frame(9, 7, 1.5f);
            CameraFrame b = QuarterViewCamera.Frame(9, 7, 1.5f);
            Assert.AreEqual(a.Position, b.Position);
            Assert.AreEqual(a.OrthoSize, b.OrthoSize);
        }

        [Test]
        public void WallHeight_LowOnlyOnTheTwoNearEdges()
        {
            int w = 9, h = 7;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool near = x == 0 || y == h - 1;
                    float expected = near ? RoomLayout.LowWallHeight : RoomLayout.NormalWallHeight;
                    Assert.AreEqual(expected, RoomLayout.WallHeight(x, y, w, h), 0.0001f, x + "," + y);
                }
            }

            Assert.Less(RoomLayout.LowWallHeight, RoomLayout.NormalWallHeight);
        }

        [Test]
        public void CellToWorld_MapsTileYToNegativeZ()
        {
            Assert.AreEqual(new Vector3(3f, 0f, -2f), RoomLayout.CellToWorld(3, 2));
        }
    }
}
