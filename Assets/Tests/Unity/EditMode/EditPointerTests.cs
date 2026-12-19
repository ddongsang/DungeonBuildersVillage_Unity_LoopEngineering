using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-editor.md §5 조건 14: 화면 -> 칸 변환은 카메라 프레임의 역변환이다.</summary>
    public class EditPointerTests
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

        public static readonly int[][] RoomSizes =
        {
            new[] { 11, 8 }, new[] { 3, 3 }, new[] { 16, 12 }, new[] { 9, 7 }, new[] { 5, 12 }
        };

        /// <summary>월드 점을 직교 카메라 프레임으로 화면(왼쪽 아래 원점)에 투영한다. ScreenToCell과 독립으로 쓴 공식이다.</summary>
        private static Vector2 Project(CameraFrame f, Vector3 world, float w, float h)
        {
            Vector3 right = f.Rotation * Vector3.right;
            Vector3 up = f.Rotation * Vector3.up;
            float aspect = w / h;
            Vector3 d = world - f.Position;
            float nx = Vector3.Dot(d, right) / (f.OrthoSize * aspect);
            float ny = Vector3.Dot(d, up) / f.OrthoSize;
            return new Vector2((nx + 1f) * 0.5f * w, (ny + 1f) * 0.5f * h);
        }

        [Test]
        public void EveryCellCenter_MapsBackToItsCell([ValueSource(nameof(RoomSizes))] int[] size)
        {
            int rw = size[0];
            int rh = size[1];
            CameraFrame f = QuarterViewCamera.Frame(rw, rh, ViewW / ViewH);
            for (int y = 0; y < rh; y++)
            {
                for (int x = 0; x < rw; x++)
                {
                    Vector2 s = Project(f, RoomLayout.CellToWorld(x, y), ViewW, ViewH);
                    int cx, cy;
                    Assert.IsTrue(EditPointer.TryScreenToCell(f, rw, rh, s, ViewW, ViewH, out cx, out cy), "cell " + x + "," + y);
                    Assert.AreEqual(x, cx);
                    Assert.AreEqual(y, cy);
                }
            }
        }

        [Test]
        public void PointsInsideACell_MapToThatCell()
        {
            const int rw = 11;
            const int rh = 8;
            CameraFrame f = QuarterViewCamera.Frame(rw, rh, ViewW / ViewH);
            float[] offsets = { -0.4f, 0f, 0.4f };
            for (int y = 0; y < rh; y++)
            {
                for (int x = 0; x < rw; x++)
                {
                    foreach (float ox in offsets)
                    {
                        foreach (float oz in offsets)
                        {
                            Vector3 world = RoomLayout.CellToWorld(x, y) + new Vector3(ox, 0f, oz);
                            int cx, cy;
                            Assert.IsTrue(EditPointer.TryScreenToCell(f, rw, rh, Project(f, world, ViewW, ViewH), ViewW, ViewH, out cx, out cy));
                            Assert.AreEqual(x, cx);
                            Assert.AreEqual(y, cy);
                        }
                    }
                }
            }
        }

        [Test]
        public void OutsideTheRoom_IsNotACell()
        {
            const int rw = 11;
            const int rh = 8;
            CameraFrame f = QuarterViewCamera.Frame(rw, rh, ViewW / ViewH);
            foreach (Vector3 world in new[]
            {
                RoomLayout.CellToWorld(-1, 0), RoomLayout.CellToWorld(rw, 0), RoomLayout.CellToWorld(0, -1),
                RoomLayout.CellToWorld(0, rh), RoomLayout.CellToWorld(-3, -3), RoomLayout.CellToWorld(rw + 2, rh + 2)
            })
            {
                int cx, cy;
                Assert.IsFalse(EditPointer.TryScreenToCell(f, rw, rh, Project(f, world, ViewW, ViewH), ViewW, ViewH, out cx, out cy), world.ToString());
                Assert.AreEqual(-1, cx);
                Assert.AreEqual(-1, cy);
            }
        }

        [Test]
        public void DegenerateViewport_IsNotACell()
        {
            CameraFrame f = QuarterViewCamera.Frame(11, 8, 1.7f);
            int cx, cy;
            Assert.IsFalse(EditPointer.TryScreenToCell(f, 11, 8, new Vector2(10f, 10f), 0f, 900f, out cx, out cy));
            Assert.IsFalse(EditPointer.TryScreenToCell(f, 11, 8, new Vector2(10f, 10f), 1600f, 0f, out cx, out cy));
        }

        [Test]
        public void WorksForOtherAspectRatios()
        {
            foreach (float[] vp in new[] { new[] { 1024f, 768f }, new[] { 800f, 800f }, new[] { 2560f, 1080f } })
            {
                CameraFrame f = QuarterViewCamera.Frame(9, 7, vp[0] / vp[1]);
                for (int y = 0; y < 7; y++)
                {
                    for (int x = 0; x < 9; x++)
                    {
                        Vector2 s = Project(f, RoomLayout.CellToWorld(x, y), vp[0], vp[1]);
                        int cx, cy;
                        Assert.IsTrue(EditPointer.TryScreenToCell(f, 9, 7, s, vp[0], vp[1], out cx, out cy));
                        Assert.AreEqual(x, cx);
                        Assert.AreEqual(y, cy);
                    }
                }
            }
        }
    }
}
