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
    /// docs/specs/_archive/entity-facing.md §4.5, §4.6, §6(Unity): 엔티티 선택, 선택 표식, 회전 버튼과 R 키, 상태 줄, 방 뷰 다시 만들기.
    /// 가짜 포인터와 메모리 저장소를 쓴다.
    /// </summary>
    public class EntityFacingUiTests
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

        private static string PlaceWith(EditorBootstrap b, EntityType type, int x, int y)
        {
            b.SelectTool(new ToolSelection(ToolKind.Entity, type));
            EditResult r = b.ClickCell(x, y);
            Assert.IsTrue(r.Ok, "placing " + type + ": " + r.Error);
            return r.NewId;
        }

        private static int FacingOf(EditorBootstrap b, string id)
        {
            foreach (RoomData room in b.Editor.Snapshot().Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e.Id == id)
                    {
                        Assert.IsTrue(e.Facing.HasValue, id + " has a stored facing");
                        return e.Facing.Value;
                    }
                }
            }

            Assert.Fail("no entity " + id);
            return -1;
        }

        private static void PressRotateKey(EditorBootstrap b, FakePointer pointer)
        {
            pointer.RotatePressedThisFrame = true;
            b.UpdateEditor();
            pointer.RotatePressedThisFrame = false;
        }

        [UnityTest]
        public IEnumerator PlacingAPanel_SelectsIt_AndShowsTheMarkerTheRotateButtonAndTheStatus()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            Assert.IsNull(b.SelectedEntityId);
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            Assert.AreEqual(door, b.SelectedEntityId, "the entity just placed is selected");
            Assert.IsTrue(b.View.SelectedVisible);
            Assert.IsTrue(b.Ui.RotateButtonVisible);
            StringAssert.Contains(door, b.StatusText);
            StringAssert.Contains("0°", b.StatusText);
        }

        [UnityTest]
        public IEnumerator SelectingAnEntityThatCannotTurn_ShowsTheMarkerButNotTheRotateButton()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string key = PlaceWith(b, EntityType.KeySmall, 3, 3);
            Assert.AreEqual(key, b.SelectedEntityId);
            Assert.IsTrue(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible, "a key has no facing");
            StringAssert.Contains(key, b.StatusText);
            StringAssert.DoesNotContain("°", b.StatusText);

            Assert.AreEqual(EditError.UnsupportedType, b.RotateSelected().Error);
        }

        [UnityTest]
        public IEnumerator SelectTool_SelectsByClick_AndAnEmptyCellClearsIt()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            b.SelectTool(new ToolSelection(ToolKind.Select));
            Assert.AreEqual(door, b.SelectedEntityId, "changing the tool keeps the selection");

            Assert.IsTrue(b.ClickCell(8, 5).Ok);
            Assert.IsNull(b.SelectedEntityId);
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);

            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.AreEqual(door, b.SelectedEntityId);
            Assert.IsTrue(b.View.SelectedVisible);
            Assert.IsTrue(b.Ui.RotateButtonVisible);
        }

        [UnityTest]
        public IEnumerator RKey_RotatesTheSelection_AndUpdatesTheStatus()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            Assert.AreEqual(0, FacingOf(b, door));

            PressRotateKey(b, pointer);
            Assert.AreEqual(90, FacingOf(b, door));
            StringAssert.Contains("90°", b.StatusText);

            PressRotateKey(b, pointer);
            Assert.AreEqual(0, FacingOf(b, door));
        }

        [UnityTest]
        public IEnumerator RKey_DoesNothingWithoutASelection_AndIsIgnoredInRoomPickModes()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            int revision = b.Editor.Revision;
            PressRotateKey(b, pointer);
            Assert.AreEqual(revision, b.Editor.Revision, "no selection, nothing happens");

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            b.ToggleAddRoomMode();
            PressRotateKey(b, pointer);
            Assert.AreEqual(0, FacingOf(b, door), "ignored while picking a slot");
            b.CancelAddRoomMode();

            PressRotateKey(b, pointer);
            Assert.AreEqual(90, FacingOf(b, door));
        }

        [UnityTest]
        public IEnumerator RotateSelected_IsWhatTheButtonCalls_AndRebuildsTheRoomView()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            GameObject before = GameObject.Find(door);
            Assert.IsNotNull(before, "the door is drawn");
            Quaternion rotationBefore = before.transform.localRotation;
            int objects = b.View.ObjectCount;

            Assert.IsTrue(b.RotateSelected().Ok);
            Assert.AreEqual(90, FacingOf(b, door));
            Assert.AreEqual(objects, b.View.ObjectCount, "the room is rebuilt with the same content");
            Assert.AreEqual(door, b.SelectedEntityId, "the selection survives the rebuild");
            Assert.IsTrue(b.View.SelectedVisible);

            // 옛 방 뷰는 프레임 끝에 파괴되므로 한 프레임 기다린 뒤에 새 오브젝트를 찾는다.
            yield return null;
            GameObject after = GameObject.Find(door);
            Assert.IsNotNull(after);
            if (after.GetComponent<ArtPrefabInstance>() != null)
            {
                Assert.AreEqual(90f, Quaternion.Angle(rotationBefore, after.transform.localRotation), 0.5f,
                    "a model from the catalog turns by the new facing");
            }
        }

        [UnityTest]
        public IEnumerator Selection_GoesAway_WhenTheEntityDisappears_OrAnotherRoomIsActive()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            b.Undo();
            Assert.IsNull(b.SelectedEntityId, "undo removed the entity");
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);

            b.Redo();
            b.SelectTool(new ToolSelection(ToolKind.Select));
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.AreEqual(door, b.SelectedEntityId);

            b.AddRoomAtSlot(0, 1);
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.IsNull(b.SelectedEntityId, "the selected door is in r1, r2 is active");
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);
        }

        [UnityTest]
        public IEnumerator EraseTool_RemovesTheSelectedEntity_AndTheSelectionWithIt()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            PlaceWith(b, EntityType.DoorLocked, 5, 3);
            b.SelectTool(new ToolSelection(ToolKind.Erase));
            Assert.IsTrue(b.ClickCell(5, 3).Ok);
            Assert.IsNull(b.SelectedEntityId);
            Assert.IsFalse(b.View.SelectedVisible);
            Assert.IsFalse(b.Ui.RotateButtonVisible);
        }

        [UnityTest]
        public IEnumerator Facing_SurvivesSavingTheDungeonJson()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            string door = PlaceWith(b, EntityType.DoorLocked, 5, 3);
            PressRotateKey(b, pointer);
            string json = DungeonWriter.Write(b.Editor.Snapshot());
            StringAssert.Contains("\"facing\": 90", json);

            DungeonLoadResult loaded = DungeonLoader.Load(json);
            Assert.IsTrue(loaded.Success);
            foreach (RoomData room in loaded.Data.Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e.Id == door)
                    {
                        Assert.AreEqual(90, e.Facing);
                    }
                }
            }
        }
    }
}
