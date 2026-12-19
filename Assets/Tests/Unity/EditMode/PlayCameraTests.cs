using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>플레이 카메라의 고정 거리와 따라가기, 모델 선택 시선(docs/specs/_archive/viewpoint.md §8 Q6).</summary>
    public sealed class PlayCameraTests
    {
        [SetUp]
        public void SetUp()
        {
            ViewSetting.Reset();
        }

        [Test]
        public void Focus_SmallOrReferenceRoom_StaysAtCenter()
        {
            Vector3 small = QuarterViewCamera.PlayFocus(3, 3, new Vector3(0f, 0f, -2f));
            Assert.AreEqual(1f, small.x, 1e-4f);
            Assert.AreEqual(-1f, small.z, 1e-4f);

            Vector3 reference = QuarterViewCamera.PlayFocus(9, 7, new Vector3(8f, 0f, 0f));
            Assert.AreEqual(4f, reference.x, 1e-4f);
            Assert.AreEqual(-3f, reference.z, 1e-4f);
        }

        [Test]
        public void Focus_LargeRoom_FollowsThePlayer_AndStopsAtTheRoomEdges()
        {
            Vector3 middle = QuarterViewCamera.PlayFocus(16, 12, new Vector3(8f, 0f, -6f));
            Assert.AreEqual(8f, middle.x, 1e-4f);
            Assert.AreEqual(-6f, middle.z, 1e-4f);

            Vector3 topLeft = QuarterViewCamera.PlayFocus(16, 12, Vector3.zero);
            Assert.AreEqual(4f, topLeft.x, 1e-4f);
            Assert.AreEqual(-3f, topLeft.z, 1e-4f);

            Vector3 bottomRight = QuarterViewCamera.PlayFocus(16, 12, new Vector3(15f, 0f, -11f));
            Assert.AreEqual(11f, bottomRight.x, 1e-4f);
            Assert.AreEqual(-8f, bottomRight.z, 1e-4f);
        }

        [Test]
        public void Frame_KeepsTheReferenceRoomDistance_WhereverItLooks()
        {
            CameraFrame reference = QuarterViewCamera.Frame(9, 7, 16f / 9f);
            var focus = new Vector3(11f, 0f, -8f);
            CameraFrame f = QuarterViewCamera.PlayFrame(focus, 16f / 9f);
            Assert.AreEqual(reference.OrthoSize, f.OrthoSize, 1e-4f);
            Assert.AreEqual(reference.Position.y, f.Position.y, 1e-4f);
            Assert.AreEqual(reference.Position.x + 7f, f.Position.x, 1e-4f);
            Assert.AreEqual(reference.Position.z - 5f, f.Position.z, 1e-4f);
        }

        [Test]
        public void ScreenRay_AimsAtTheSamePointAsTheGroundPick()
        {
            CameraFrame f = QuarterViewCamera.Frame(9, 7, 16f / 9f);
            var screen = new Vector2(500f, 300f);
            Ray ray;
            Vector3 ground;
            Assert.IsTrue(EditPointer.TryScreenToRay(f, screen, 1600f, 900f, out ray));
            Assert.IsTrue(EditPointer.TryScreenToGround(f, screen, 1600f, 900f, out ground));
            Assert.Less(Vector3.Cross(ray.direction, ground - ray.origin).magnitude, 1e-3f);
        }
    }
}
