using System.Collections;
using System.Linq;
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
    /// docs/specs/m5-3-room-preset.md §6 PlayMode: 프리셋 팝업/탭/선택, Add Room과 + 슬롯이 선택 프리셋을 씀,
    /// Apply Preset의 제약 메시지와 확인 대화창, Save as Preset, 삭제 대화창, 실행 취소, 편집기 교체 때 복귀.
    /// 가짜 포인터와 메모리 저장소를 쓴다(디스크에 쓰지 않는다).
    /// </summary>
    public class PresetUiTests
    {
        private static readonly CoreResources Start = new CoreResources(1000, 1000, 0);
        private GameObject _root;
        private MemoryPresetStorage _presetStorage;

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
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private EditorBootstrap Boot(FakePointer pointer = null, MemoryPresetStorage presets = null)
        {
            _root = new GameObject("TestEditor");
            EditorBootstrap b = _root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            _presetStorage = presets ?? new MemoryPresetStorage();
            DungeonEditor editor = DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester");
            b.Initialize(editor, new MemoryDungeonStorage(), pointer ?? new FakePointer(), Start, _presetStorage);
            return b;
        }

        private static void Place(EditorBootstrap b, EntityType type, int x, int y)
        {
            b.SelectTool(new ToolSelection(ToolKind.Entity, type));
            Assert.IsTrue(b.ClickCell(x, y).Ok);
        }

        private static RoomData Room(EditorBootstrap b, string id)
        {
            return b.Editor.Snapshot().Rooms.First(r => r.Id == id);
        }

        [UnityTest]
        public IEnumerator Popup_OpensWithTwoTabsAndFiveBuiltInThumbnails()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.AreEqual(RoomPresets.EmptyId, b.SelectedPresetId);
            Assert.IsFalse(b.Ui.Presets.IsVisible);

            b.TogglePresetPopup();
            Assert.IsTrue(b.PresetPopupOpen);
            Assert.IsTrue(b.Ui.Presets.IsVisible);
            Assert.AreEqual(RoomPresets.BuiltIn.Count, b.Ui.Presets.ItemCount);
            Assert.AreEqual(0, b.Ui.Presets.DeleteButtonCount, "built-in presets cannot be deleted");

            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabCustom));
            Assert.AreEqual(PresetPopup.TabCustom, b.PresetTab);
            Assert.AreEqual(0, b.Ui.Presets.ItemCount);
            Assert.IsTrue(b.Ui.Presets.EmptyNoticeVisible);
            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabBuiltIn));
            Assert.IsFalse(b.Ui.Presets.EmptyNoticeVisible);
            Assert.IsFalse(b.Ui.Presets.InvokeTab(5));

            b.TogglePresetPopup();
            Assert.IsFalse(b.Ui.Presets.IsVisible);
        }

        [UnityTest]
        public IEnumerator SelectingAPreset_ClosesThePopup_AndAddRoomUsesIt()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.KeyDoorId));
            Assert.AreEqual(RoomPresets.KeyDoorId, b.SelectedPresetId);
            Assert.IsFalse(b.PresetPopupOpen);
            Assert.IsFalse(b.Ui.Presets.IsVisible);

            b.AddRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(2, Room(b, "r2").Entities.Count);
            Assert.IsTrue(Room(b, "r2").Entities.Any(e => e.Type == EntityType.DoorLocked));

            Assert.IsTrue(b.Editor.Undo().Ok);
            Assert.AreEqual(1, b.Editor.Snapshot().Rooms.Count, "adding a preset room is one undo step");
            Assert.IsFalse(b.SelectPreset("nope"));
            Assert.AreEqual(RoomPresets.KeyDoorId, b.SelectedPresetId);
        }

        [UnityTest]
        public IEnumerator PlusSlotUsesTheSelectedPreset()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.SelectPreset(RoomPresets.GuardId));
            b.ToggleAddRoomMode();
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(0, 1));
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(2, Room(b, "r2").Entities.Count(e => e.Type == EntityType.EnemyBasic));
            GridPos slot;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r2", out slot));
            Assert.AreEqual(0, slot.X);
            Assert.AreEqual(1, slot.Y);
        }

        [UnityTest]
        public IEnumerator ApplyPreset_ExplainsConstraints_WithoutADialog()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.SelectPreset(RoomPresets.GuardId));

            // r1에는 시작점과 출구가 있다.
            string before = DungeonWriter.Write(b.Editor.Snapshot());
            b.RequestApplyPreset();
            Assert.IsFalse(b.DialogOpen);
            StringAssert.Contains("start or goal", b.Message);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()));

            // 링크가 있는 방.
            b.AddRoom();
            Assert.IsTrue(b.Editor.AddLink("r2", 1, 1, "r1", 2, 2, false).Ok);
            b.RequestApplyPreset();
            Assert.IsFalse(b.DialogOpen);
            StringAssert.Contains("links", b.Message);
        }

        [UnityTest]
        public IEnumerator ApplyPreset_ConfirmDialog_CancelKeeps_ConfirmOverwrites_UndoRestores()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.SelectPreset(RoomPresets.EmptyId));
            b.AddRoom();
            Place(b, EntityType.EnemyBasic, 3, 3);
            Assert.IsTrue(b.SelectPreset(RoomPresets.KeyDoorId));
            string before = DungeonWriter.Write(b.Editor.Snapshot());

            b.RequestApplyPreset();
            Assert.IsTrue(b.DialogOpen);
            StringAssert.Contains("Overwrite", b.Ui.Dialog.Message);
            Assert.AreEqual("Overwrite", b.Ui.Dialog.ConfirmLabel);
            Assert.IsTrue(b.Ui.Dialog.InvokeCancel());
            Assert.IsFalse(b.DialogOpen);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()), "cancel changes nothing");

            b.RequestApplyPreset();
            Assert.IsTrue(b.Ui.Dialog.InvokeConfirm());
            Assert.IsFalse(b.DialogOpen);
            Assert.AreEqual(2, Room(b, "r2").Entities.Count);
            Assert.IsFalse(Room(b, "r2").Entities.Any(e => e.Type == EntityType.EnemyBasic));

            Assert.IsTrue(b.Editor.Undo().Ok);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()), "one undo restores the room");
        }

        [UnityTest]
        public IEnumerator Escape_ClosesTheDialogFirst_ThenThePopup_ThenTheMode()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            b.AddRoom();
            b.ToggleAddRoomMode();
            b.TogglePresetPopup();
            b.RequestApplyPreset();
            Assert.IsTrue(b.DialogOpen);

            pointer.CancelPressedThisFrame = true;
            b.UpdateEditor();
            Assert.IsFalse(b.DialogOpen, "the first Esc closes the dialog");
            Assert.IsTrue(b.AddRoomMode);

            b.TogglePresetPopup();
            Assert.IsTrue(b.PresetPopupOpen);
            b.UpdateEditor();
            Assert.IsFalse(b.PresetPopupOpen, "the next Esc closes the popup");
            Assert.IsTrue(b.AddRoomMode);

            b.UpdateEditor();
            Assert.IsFalse(b.AddRoomMode, "then the mode ends");
        }

        [UnityTest]
        public IEnumerator SaveAsPreset_AppearsInCustom_IsPersisted_AndCanBeDeletedAfterConfirm()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Place(b, EntityType.KeySmall, 3, 3);
            Place(b, EntityType.EnemyBasic, 5, 3);

            b.SaveRoomAsPreset();
            Assert.AreEqual("u1", b.SelectedPresetId);
            StringAssert.Contains("saved", b.Message);
            Assert.AreEqual(1, b.UserPresets.Count);
            CollectionAssert.AreEqual(new[] { "u1" }, _presetStorage.List().ToArray());

            // 저장본에는 시작/출구가 없고 열쇠와 적만 있다.
            RoomPreset saved = b.UserPresets[0];
            Assert.AreEqual(2, saved.Room.Entities.Count);

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabCustom));
            Assert.AreEqual(1, b.Ui.Presets.ItemCount);
            Assert.AreEqual(1, b.Ui.Presets.DeleteButtonCount);

            Assert.IsTrue(b.Ui.Presets.InvokeDelete("u1"));
            Assert.IsTrue(b.DialogOpen);
            Assert.AreEqual("Delete", b.Ui.Dialog.ConfirmLabel);
            Assert.IsTrue(b.Ui.Dialog.InvokeCancel());
            Assert.AreEqual(1, _presetStorage.List().Count, "cancel keeps the preset");

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeDelete("u1"));
            Assert.IsTrue(b.Ui.Dialog.InvokeConfirm());
            Assert.AreEqual(0, _presetStorage.List().Count);
            Assert.AreEqual(0, b.UserPresets.Count);
            Assert.AreEqual(RoomPresets.EmptyId, b.SelectedPresetId, "deleting the selected preset falls back to the empty room");
            Assert.IsFalse(b.Ui.Presets.InvokeDelete("u1"));
        }

        [UnityTest]
        public IEnumerator SavedPreset_CanBeAppliedToAnotherRoom()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Place(b, EntityType.KeySmall, 3, 3);
            b.SaveRoomAsPreset();
            Assert.AreEqual("u1", b.SelectedPresetId);

            b.AddRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(1, Room(b, "r2").Entities.Count, "Add Room uses the selected custom preset");
            Assert.AreEqual(EntityType.KeySmall, Room(b, "r2").Entities[0].Type);
        }

        [UnityTest]
        public IEnumerator Boot_LoadsExistingUserPresets_AndReplacingTheEditorResetsTheSelection()
        {
            var storage = new MemoryPresetStorage();
            var lib = new PresetLibrary(storage);
            RoomPreset src = RoomPresets.BuiltIn.First(x => x.Id == RoomPresets.GuardId);
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(new RoomPreset { Id = "u1", Room = new RoomData { Id = "u1", Size = src.Room.Size, Tiles = src.Room.Tiles, Entities = src.Room.Entities } }));

            EditorBootstrap b = Boot(null, storage);
            yield return null;
            Assert.AreEqual(1, b.UserPresets.Count);
            Assert.IsTrue(b.SelectPreset("u1"));
            b.TogglePresetPopup();
            b.AddRoom();
            b.RequestApplyPreset();
            Assert.IsTrue(b.DialogOpen);

            b.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(9), "t", "Tester"), new MemoryDungeonStorage(), new FakePointer(), Start);
            Assert.AreEqual(RoomPresets.EmptyId, b.SelectedPresetId);
            Assert.IsFalse(b.PresetPopupOpen);
            Assert.IsFalse(b.DialogOpen);
            Assert.AreEqual(1, b.UserPresets.Count, "the saved presets stay");
        }

        [UnityTest]
        public IEnumerator PresetThumbnailsAreDrawnForEveryItem()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            Transform popup = b.transform.Find("EditorCanvas/PresetPopup");
            Assert.IsNotNull(popup);
            var pictures = popup.GetComponentsInChildren<UnityEngine.UI.RawImage>(true);
            Assert.AreEqual(RoomPresets.BuiltIn.Count, pictures.Count(p => p.texture != null));
        }
    }
}
