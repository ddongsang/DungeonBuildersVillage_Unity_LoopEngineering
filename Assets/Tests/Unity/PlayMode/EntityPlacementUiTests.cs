using System.Collections;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/entity-placement.md §4.1~4.8, §6(Unity): 한 번 놓기, 연속 버튼/Ctrl, Esc 두 단계, 커서 미리보기(빨간 틴트), 놓을 방향 R.
    /// 가짜 포인터와 메모리 저장소를 쓴다.
    /// </summary>
    public class EntityPlacementUiTests
    {
        private static readonly CoreResources Start = new CoreResources(1000, 1000, 0);
        private GameObject _root;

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

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private EditorBootstrap Boot(FakePointer pointer)
        {
            _root = new GameObject("TestEditor");
            EditorBootstrap b = _root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            DungeonEditor editor = DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester");
            b.Initialize(editor, new MemoryDungeonStorage(), pointer, Start);
            return b;
        }

        private static int Count(EditorBootstrap b, EntityType type)
        {
            int n = 0;
            foreach (EntityData e in b.Editor.Snapshot().Rooms[0].Entities)
            {
                if (e.Type == type)
                {
                    n++;
                }
            }

            return n;
        }

        private static void Hover(EditorBootstrap b, FakePointer pointer, int x, int y)
        {
            Vector3 screen = b.ViewCamera.WorldToScreenPoint(EditWorld.CellToWorld(b.Placements[0], x, y));
            pointer.Position = new Vector2(screen.x, screen.y);
            pointer.IsOverUi = false;
            b.UpdateEditor();
        }

        private static void PressCancel(EditorBootstrap b, FakePointer pointer)
        {
            pointer.CancelPressedThisFrame = true;
            b.UpdateEditor();
            pointer.CancelPressedThisFrame = false;
        }

        private static void PressRotate(EditorBootstrap b, FakePointer pointer)
        {
            pointer.RotatePressedThisFrame = true;
            b.UpdateEditor();
            pointer.RotatePressedThisFrame = false;
        }

        private static bool NoViewport(EditorBootstrap b)
        {
            return b.ViewCamera.pixelWidth <= 0 || b.ViewCamera.pixelHeight <= 0;
        }

        [UnityTest]
        public IEnumerator PlacingOnce_ReturnsToTheSelectTool_AndASecondClickPlacesNothing()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.AreEqual(ToolKind.Select, b.Tools.Selection.Kind);
            Assert.IsNotNull(b.SelectedEntityId, "the placed door stays selected");

            Assert.IsTrue(b.ClickCell(8, 5).Ok);
            Assert.AreEqual(1, Count(b, EntityType.DoorLocked), "no second door");
        }

        [UnityTest]
        public IEnumerator RepeatButton_KeepsTheToolAndIsPaintedActive_UntilToggledOff()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            Assert.IsFalse(b.Ui.RepeatButtonActive);
            b.ToggleRepeatPlacement();
            Assert.IsTrue(b.Ui.RepeatButtonActive);

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            StringAssert.Contains("(repeat)", b.StatusText);
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.IsTrue(b.ClickCell(7, 3).Ok);
            Assert.AreEqual(2, Count(b, EntityType.DoorLocked));
            Assert.AreEqual(ToolKind.Entity, b.Tools.Selection.Kind);

            b.ToggleRepeatPlacement();
            Assert.IsFalse(b.Ui.RepeatButtonActive);
            Assert.IsTrue(b.ClickCell(9, 3).Ok);
            Assert.AreEqual(ToolKind.Select, b.Tools.Selection.Kind);
        }

        [UnityTest]
        public IEnumerator PressingCtrl_TogglesRepeat_EachPress_LikeTheButton()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            Assert.IsFalse(b.Ui.RepeatButtonActive);

            pointer.RepeatHeld = true;
            b.UpdateEditor();
            b.UpdateEditor(); // 누르고 있는 동안 다시 토글되지 않는다
            pointer.RepeatHeld = false;
            b.UpdateEditor();
            Assert.IsTrue(b.Tools.RepeatPlacement);
            Assert.IsTrue(b.Ui.RepeatButtonActive);
            StringAssert.Contains("(repeat)", b.StatusText);

            pointer.RepeatHeld = true;
            b.UpdateEditor();
            pointer.RepeatHeld = false;
            b.UpdateEditor();
            Assert.IsFalse(b.Tools.RepeatPlacement);
            Assert.IsFalse(b.Ui.RepeatButtonActive);
            StringAssert.DoesNotContain("(repeat)", b.StatusText);
        }

        [UnityTest]
        public IEnumerator CtrlClick_KeepsTheToolForThatClickOnly()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            pointer.RepeatHeld = true;
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.AreEqual(ToolKind.Entity, b.Tools.Selection.Kind);

            pointer.RepeatHeld = false;
            Assert.IsTrue(b.ClickCell(7, 3).Ok);
            Assert.AreEqual(ToolKind.Select, b.Tools.Selection.Kind);
            Assert.AreEqual(2, Count(b, EntityType.DoorLocked));
        }

        [UnityTest]
        public IEnumerator Cancel_GoesBackToTheSelectToolFirst_ThenDeselects()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            if (NoViewport(b))
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            pointer.RepeatHeld = true;
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            pointer.RepeatHeld = false;
            Assert.AreEqual(ToolKind.Entity, b.Tools.Selection.Kind);

            PressCancel(b, pointer);
            Assert.AreEqual(ToolKind.Select, b.Tools.Selection.Kind);
            Assert.IsNotNull(b.SelectedEntityId, "the first cancel keeps the selection");

            PressCancel(b, pointer);
            Assert.IsNull(b.SelectedEntityId, "the second cancel deselects");
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);
        }

        [UnityTest]
        public IEnumerator Preview_FollowsTheCursor_AndTurnsRedOnABlockedCell()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            if (NoViewport(b))
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Hover(b, pointer, 5, 3);
            Assert.IsFalse(b.View.PreviewVisible, "only the entity tool shows a preview");

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            Hover(b, pointer, 5, 3);
            Assert.IsTrue(b.View.PreviewVisible);
            Assert.IsFalse(b.View.PreviewBlocked);
            int objects = b.View.ObjectCount;

            Hover(b, pointer, 6, 3);
            Assert.IsTrue(b.View.PreviewVisible);
            Assert.AreEqual(objects, b.View.ObjectCount, "the preview is an overlay, not room content");

            // 놓을 수 없는 칸(이미 엔티티가 있는 칸)에서는 빨간 틴트
            Assert.IsTrue(b.Editor.PlaceEntity("r1", EntityType.KeyBoss, 3, 3).Ok);
            Hover(b, pointer, 3, 3);
            Assert.IsTrue(b.View.PreviewVisible);
            Assert.IsTrue(b.View.PreviewBlocked);

            Hover(b, pointer, 6, 3);
            Assert.IsFalse(b.View.PreviewBlocked);

            pointer.IsOverUi = true;
            b.UpdateEditor();
            Assert.IsFalse(b.View.PreviewVisible, "hidden over the UI");

            b.SelectTool(new ToolSelection(ToolKind.Select));
            Hover(b, pointer, 6, 3);
            Assert.IsFalse(b.View.PreviewVisible);
        }

        [UnityTest]
        public IEnumerator RKey_RotatesThePlacementFacing_BeforePlacing_AndTheDoorIsPlacedThatWay()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            if (NoViewport(b))
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
            Assert.IsTrue(b.Ui.RotateButtonVisible, "the rotate button also shows for a panel tool");
            Hover(b, pointer, 5, 3);
            string before = b.View.PreviewKey;
            PressRotate(b, pointer);
            Assert.AreEqual(90, b.Tools.PlacementFacing);
            Assert.AreNotEqual(before, b.View.PreviewKey, "the preview is rebuilt with the new facing");
            StringAssert.Contains("90°", b.StatusText);

            EditResult r = b.ClickCell(5, 3);
            Assert.IsTrue(r.Ok);
            foreach (EntityData e in b.Editor.Snapshot().Rooms[0].Entities)
            {
                if (e.Id == r.NewId)
                {
                    Assert.AreEqual(90, e.Facing);
                }
            }

            // 놓은 뒤에는 선택 도구이므로 R은 선택된 문을 돌린다(90 -> 0).
            PressRotate(b, pointer);
            foreach (EntityData e in b.Editor.Snapshot().Rooms[0].Entities)
            {
                if (e.Id == r.NewId)
                {
                    Assert.AreEqual(0, e.Facing);
                }
            }
        }

        [UnityTest]
        public IEnumerator RotateButton_IsHiddenForAToolThatCannotTurn()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.KeySmall));
            Assert.IsFalse(b.Ui.RotateButtonVisible);
            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.BombWall));
            Assert.IsTrue(b.Ui.RotateButtonVisible);
            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Assert.IsFalse(b.Ui.RotateButtonVisible);
        }
    }
}
