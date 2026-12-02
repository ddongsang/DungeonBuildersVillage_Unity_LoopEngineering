using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-1-editor-ux.md §4.4: Pan 도구, 가운데 버튼 이동, 휠/핀치 줌, 두 손가락 이동, 부드러운 이동. 가짜 포인터(터치 포함)로 검증한다.</summary>
    public class EditorCameraRigTests
    {
        private const float ViewW = 1600f;
        private const float ViewH = 900f;

        private sealed class FakePointer : IEditorPointer
        {
            public Vector2 Position { get; set; }
            public bool PressedThisFrame { get; set; }
            public bool ReleasedThisFrame { get; set; }
            public bool CancelPressedThisFrame { get; set; }
            public bool IsOverUi { get; set; }
            public bool PrimaryHeld { get; set; }
            public bool MiddleHeld { get; set; }
            public float ScrollY { get; set; }
            public int TouchCount { get; set; }
            public Vector2 TouchA { get; set; }
            public Vector2 TouchB { get; set; }
            public bool RotatePressedThisFrame { get; set; }
            public bool RepeatHeld { get; set; }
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

        private static EditorCameraRig NewRig(float ortho = 20f)
        {
            var rig = new EditorCameraRig();
            rig.Snap(new Vector3(5f, 0f, -3f), ortho);
            return rig;
        }

        [Test]
        public void PanByPixels_KeepsTheGroundPointUnderThePointer()
        {
            EditorCameraRig rig = NewRig();
            Vector3 world = new Vector3(8f, 0f, -1f);
            Vector2 before = Project(rig.Frame(), world);
            Vector2 delta = new Vector2(120f, -75f);
            rig.PanByPixels(delta, ViewH);
            Vector2 after = Project(rig.Frame(), world);
            Assert.AreEqual(before.x + delta.x, after.x, 0.05f);
            Assert.AreEqual(before.y + delta.y, after.y, 0.05f);
            Assert.AreEqual(0f, rig.Focus.y, "the focus stays on the ground");
            Assert.IsFalse(rig.IsMoving, "a drag cancels any smooth move");
        }

        [Test]
        public void PanTool_DragMovesTheCamera_AndSwallowsTheClick()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), PrimaryHeld = true, PressedThisFrame = true };
            Vector3 start = rig.Focus;
            Assert.IsTrue(rig.HandleInput(p, true, ViewW, ViewH), "the press that starts a drag is not a cell click");
            Assert.AreEqual(start, rig.Focus, "no movement on the first frame");
            p.PressedThisFrame = false;
            p.Position = new Vector2(500f, 450f);
            Assert.IsTrue(rig.HandleInput(p, true, ViewW, ViewH));
            Assert.AreNotEqual(start, rig.Focus);
            p.PrimaryHeld = false;
            Assert.IsFalse(rig.HandleInput(p, true, ViewW, ViewH), "released");
        }

        [Test]
        public void WithAnEditTool_PressAndReleaseInPlace_ConfirmsAClickOnRelease()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), PrimaryHeld = true, PressedThisFrame = true };
            Vector3 start = rig.Focus;
            Assert.IsFalse(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.IsFalse(rig.ClickConfirmed, "a click is not confirmed on press");
            p.PressedThisFrame = false;
            p.Position = new Vector2(402f, 401f); // 임계값 안의 떨림
            Assert.IsFalse(rig.HandleInput(p, false, ViewW, ViewH));
            p.PrimaryHeld = false;
            p.ReleasedThisFrame = true;
            Assert.IsFalse(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.IsTrue(rig.ClickConfirmed);
            Assert.AreEqual(new Vector2(400f, 400f), rig.ClickPosition, "the click is where the press happened");
            Assert.AreEqual(start, rig.Focus);
            p.ReleasedThisFrame = false;
            rig.HandleInput(p, false, ViewW, ViewH);
            Assert.IsFalse(rig.ClickConfirmed, "the click is reported once");
        }

        [Test]
        public void WithAnEditTool_PrimaryDragPastTheThreshold_MovesTheCamera_AndIsNotAClick()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), PrimaryHeld = true, PressedThisFrame = true };
            Vector3 start = rig.Focus;
            rig.HandleInput(p, false, ViewW, ViewH);
            p.PressedThisFrame = false;
            p.Position = new Vector2(600f, 500f);
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH), "past the threshold the drag pans");
            Assert.AreNotEqual(start, rig.Focus);
            p.Position = new Vector2(401f, 400f); // 제자리로 돌아와 떼도 클릭이 아니다.
            rig.HandleInput(p, false, ViewW, ViewH);
            p.PrimaryHeld = false;
            p.ReleasedThisFrame = true;
            rig.HandleInput(p, false, ViewW, ViewH);
            Assert.IsFalse(rig.ClickConfirmed, "a drag never becomes a click");
        }

        [Test]
        public void PressOverTheUi_NeverBecomesAClick()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), PrimaryHeld = true, PressedThisFrame = true, IsOverUi = true };
            rig.HandleInput(p, false, ViewW, ViewH);
            p.PressedThisFrame = false;
            p.PrimaryHeld = false;
            p.ReleasedThisFrame = true;
            rig.HandleInput(p, false, ViewW, ViewH);
            Assert.IsFalse(rig.ClickConfirmed);
        }

        [Test]
        public void MiddleButtonDrag_MovesWithAnyTool()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), MiddleHeld = true };
            Vector3 start = rig.Focus;
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            p.Position = new Vector2(350f, 380f);
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.AreNotEqual(start, rig.Focus);
        }

        [Test]
        public void ADragThatStartsOverTheUi_IsIgnored_ButOneAlreadyUnderwayContinues()
        {
            EditorCameraRig rig = NewRig();
            var p = new FakePointer { Position = new Vector2(400f, 400f), MiddleHeld = true, IsOverUi = true };
            Assert.IsFalse(rig.HandleInput(p, false, ViewW, ViewH));
            p.IsOverUi = false;
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            p.IsOverUi = true; // 드래그 중 UI 위를 지나도 이어진다.
            p.Position = new Vector2(450f, 400f);
            Vector3 f = rig.Focus;
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.AreNotEqual(f, rig.Focus);
        }

        [Test]
        public void Wheel_ZoomsInAndOut_WithinTheRange()
        {
            EditorCameraRig rig = NewRig(20f);
            var p = new FakePointer { ScrollY = 120f };
            rig.HandleInput(p, false, ViewW, ViewH);
            Assert.AreEqual(20f * EditorCameraRig.WheelZoomStep, rig.OrthoSize, 0.001f);
            p.ScrollY = -120f;
            rig.HandleInput(p, false, ViewW, ViewH);
            Assert.AreEqual(20f, rig.OrthoSize, 0.001f);

            for (int i = 0; i < 100; i++)
            {
                p.ScrollY = 1f;
                rig.HandleInput(p, false, ViewW, ViewH);
            }

            Assert.AreEqual(EditorCameraRig.MinOrthoSize, rig.OrthoSize, 0.0001f);
            for (int i = 0; i < 200; i++)
            {
                p.ScrollY = -1f;
                rig.HandleInput(p, false, ViewW, ViewH);
            }

            Assert.AreEqual(EditorCameraRig.MaxOrthoSize, rig.OrthoSize, 0.0001f);
        }

        [Test]
        public void Wheel_OverTheUi_DoesNotZoom()
        {
            EditorCameraRig rig = NewRig(20f);
            rig.HandleInput(new FakePointer { ScrollY = 120f, IsOverUi = true }, false, ViewW, ViewH);
            Assert.AreEqual(20f, rig.OrthoSize);
        }

        [Test]
        public void Pinch_ZoomsByTheDistanceRatio_AndTwoFingerDragMoves()
        {
            EditorCameraRig rig = NewRig(20f);
            var p = new FakePointer { TouchCount = 2, TouchA = new Vector2(400f, 400f), TouchB = new Vector2(600f, 400f), PrimaryHeld = true };
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH), "two fingers are always a camera gesture");
            Assert.AreEqual(20f, rig.OrthoSize, 0.0001f, "the first frame only records the fingers");

            // 손가락이 두 배 벌어지면 직교 크기는 절반.
            p.TouchA = new Vector2(300f, 400f);
            p.TouchB = new Vector2(700f, 400f);
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.AreEqual(10f, rig.OrthoSize, 0.001f);

            // 같은 간격으로 같이 움직이면 이동만 한다.
            Vector3 focus = rig.Focus;
            p.TouchA = new Vector2(350f, 450f);
            p.TouchB = new Vector2(750f, 450f);
            Assert.IsTrue(rig.HandleInput(p, false, ViewW, ViewH));
            Assert.AreEqual(10f, rig.OrthoSize, 0.001f);
            Assert.AreNotEqual(focus, rig.Focus);

            // 한 손가락으로 돌아오면 제스처가 끝난다.
            p.TouchCount = 1;
            Assert.IsFalse(rig.HandleInput(p, false, ViewW, ViewH));
        }

        [Test]
        public void FlyTo_ConvergesSmoothly_AndSnapsAtTheEnd()
        {
            EditorCameraRig rig = NewRig(20f);
            Vector3 target = new Vector3(100f, 0f, -50f);
            rig.FlyTo(target, 8f);
            Assert.IsTrue(rig.IsMoving);
            rig.Tick(0.016f);
            float d1 = (rig.Focus - target).magnitude;
            Assert.Greater(d1, 0f, "not there yet after one frame");
            Assert.Less(d1, (new Vector3(5f, 0f, -3f) - target).magnitude, "but closer");
            int frames = 0;
            while (rig.IsMoving && frames < 1000)
            {
                rig.Tick(0.016f);
                frames++;
            }

            Assert.Less(frames, 1000);
            Assert.AreEqual(target, rig.Focus);
            Assert.AreEqual(8f, rig.OrthoSize);
        }

        [Test]
        public void Snap_ClampsTheSizeAndKeepsTheFocusOnTheGround()
        {
            var rig = new EditorCameraRig();
            rig.Snap(new Vector3(1f, 5f, 2f), 1000f);
            Assert.AreEqual(EditorCameraRig.MaxOrthoSize, rig.OrthoSize);
            Assert.AreEqual(0f, rig.Focus.y);
            rig.Snap(Vector3.zero, 0.1f);
            Assert.AreEqual(EditorCameraRig.MinOrthoSize, rig.OrthoSize);
        }

        [Test]
        public void Version_IncreasesOnEveryChange()
        {
            EditorCameraRig rig = NewRig();
            int v = rig.Version;
            rig.ZoomBy(0.5f);
            Assert.Greater(rig.Version, v);
            v = rig.Version;
            rig.PanByPixels(new Vector2(10f, 10f), ViewH);
            Assert.Greater(rig.Version, v);
            v = rig.Version;
            rig.Tick(0.1f);
            Assert.AreEqual(v, rig.Version, "an idle tick changes nothing");
            rig.HandleInput(null, false, ViewW, ViewH);
            Assert.AreEqual(v, rig.Version);
        }
    }
}
