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
    /// docs/specs/_archive/m5-3-room-preset.md §6 PlayMode: 프리셋 팝업/탭/선택, Add Room과 + 슬롯이 선택 프리셋을 씀,
    /// 프리셋 모드(미니맵의 기존 방 덮어쓰기)의 제약 메시지와 확인 대화창, Save as Preset, 삭제 대화창, 실행 취소, 편집기 교체 때 복귀.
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
            Assert.IsNull(b.SelectedPresetId, "no preset is picked outside the preset mode");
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
        public IEnumerator PickingAPreset_ClosesThePopup_AndTheAddRoomButtonStillAddsAnEmptyRoom()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.KeyDoorId));
            Assert.AreEqual(RoomPresets.KeyDoorId, b.SelectedPresetId);
            Assert.IsFalse(b.PresetPopupOpen);
            Assert.IsFalse(b.Ui.Presets.IsVisible);

            // Add Room 버튼 경로는 프리셋과 무관하게 빈 방이다.
            b.AddRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(0, Room(b, "r2").Entities.Count);
            Assert.IsTrue(b.Editor.Undo().Ok);
            Assert.AreEqual(1, b.Editor.Snapshot().Rooms.Count, "adding a room is one undo step");

            Assert.IsFalse(b.PickPreset("nope"));
            Assert.AreEqual(RoomPresets.KeyDoorId, b.SelectedPresetId, "an unknown id changes nothing");
        }

        [UnityTest]
        public IEnumerator PlainAddRoomMode_PlusSlotAddsAnEmptyRoom_EvenAfterAPresetWasUsed()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(0, 1));
            Assert.AreEqual(2, Room(b, "r2").Entities.Count(e => e.Type == EntityType.EnemyBasic));

            // 한 번 쓰고 나면 선택은 남지 않는다: 일반 방 추가 모드는 빈 방을 만든다.
            Assert.IsNull(b.SelectedPresetId);
            b.ToggleAddRoomMode();
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(1, 1));
            Assert.AreEqual("r3", b.CurrentRoomId);
            Assert.AreEqual(0, Room(b, "r3").Entities.Count);
            GridPos slot;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r3", out slot));
            Assert.AreEqual(1, slot.X);
            Assert.AreEqual(1, slot.Y);
        }

        [UnityTest]
        public IEnumerator PickedPreset_EndsWithTheMode_WhateverEndsIt()
        {
            EditorBootstrap b = Boot();
            yield return null;

            // Esc 같은 취소.
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsNotNull(b.SelectedPreset);
            b.CancelAddRoomMode();
            Assert.IsNull(b.SelectedPresetId);
            Assert.IsNull(b.SelectedPreset);
            Assert.IsFalse(b.OverwritePresetMode);

            // Add Room 모드 버튼으로 끄기.
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            b.ToggleAddRoomMode();
            Assert.IsNull(b.SelectedPresetId);

            // 이동 모드로 가기.
            b.AddRoom();
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            b.ToggleMoveRoomMode();
            Assert.IsNull(b.SelectedPresetId);
            Assert.IsFalse(b.OverwritePresetMode);
        }

        [UnityTest]
        public IEnumerator Overwrite_ExplainsConstraints_WithoutADialog()
        {
            EditorBootstrap b = Boot();
            yield return null;

            // r1에는 시작점과 출구가 있다.
            string before = DungeonWriter.Write(b.Editor.Snapshot());
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1"));
            Assert.IsFalse(b.DialogOpen);
            StringAssert.Contains("start or goal", b.Message);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()));

            // 링크가 있는 방.
            b.CancelAddRoomMode();
            b.AddRoom();
            Assert.IsTrue(b.Editor.AddLink("r2", 1, 1, "r1", 2, 2, false).Ok);
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsFalse(b.DialogOpen);
            StringAssert.Contains("links", b.Message);
        }

        [UnityTest]
        public IEnumerator Overwrite_ConfirmDialog_CancelKeeps_ConfirmOverwrites_UndoRestores()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.AddRoom();
            Place(b, EntityType.EnemyBasic, 3, 3);
            string before = DungeonWriter.Write(b.Editor.Snapshot());

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.KeyDoorId));
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsTrue(b.DialogOpen);
            StringAssert.Contains("Overwrite", b.Ui.Dialog.Message);
            Assert.AreEqual("Overwrite", b.Ui.Dialog.ConfirmLabel);
            Assert.IsTrue(b.Ui.Dialog.InvokeCancel());
            Assert.IsFalse(b.DialogOpen);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()), "cancel changes nothing");

            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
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
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsTrue(b.AddRoomMode);
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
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
            Assert.IsNull(b.SelectedPresetId, "saving does not pick the preset");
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
            Assert.IsNull(b.SelectedPresetId);
            Assert.IsFalse(b.Ui.Presets.InvokeDelete("u1"));
        }

        [UnityTest]
        public IEnumerator SavedPreset_CanBeAppliedToAnotherRoom()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Place(b, EntityType.KeySmall, 3, 3);
            b.SaveRoomAsPreset();

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabCustom));
            Assert.IsTrue(b.Ui.Presets.InvokeItem("u1"));
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(0, 1));
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(1, Room(b, "r2").Entities.Count, "a + slot in the preset mode uses the picked custom preset");
            Assert.AreEqual(EntityType.KeySmall, Room(b, "r2").Entities[0].Type);
        }

        [UnityTest]
        public IEnumerator DeletingThePickedPreset_EndsThePresetMode()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Place(b, EntityType.KeySmall, 3, 3);
            b.SaveRoomAsPreset();
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabCustom));
            Assert.IsTrue(b.Ui.Presets.InvokeItem("u1"));
            Assert.IsTrue(b.OverwritePresetMode);

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeDelete("u1"));
            Assert.IsTrue(b.Ui.Dialog.InvokeConfirm());
            Assert.IsNull(b.SelectedPresetId);
            Assert.IsFalse(b.AddRoomMode, "the mode ends because its preset is gone");
            Assert.AreEqual(0, b.UserPresets.Count);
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
            b.AddRoom();
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeTab(PresetPopup.TabCustom));
            Assert.IsTrue(b.Ui.Presets.InvokeItem("u1"));
            Assert.AreEqual("u1", b.SelectedPresetId);
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsTrue(b.DialogOpen);

            b.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(9), "t", "Tester"), new MemoryDungeonStorage(), new FakePointer(), Start);
            Assert.IsNull(b.SelectedPresetId);
            Assert.IsFalse(b.OverwritePresetMode);
            Assert.IsFalse(b.PresetPopupOpen);
            Assert.IsFalse(b.DialogOpen);
            Assert.AreEqual(1, b.UserPresets.Count, "the saved presets stay");
        }

        [UnityTest]
        public IEnumerator PopupItems_AreFullyInsideThePopup()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            yield return null;
            Canvas.ForceUpdateCanvases();
            var popup = (RectTransform)b.transform.Find("EditorCanvas/PresetPopup");
            var area = new Vector3[4];
            popup.GetWorldCorners(area);
            var cell = new Vector3[4];
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                Transform item = popup.Find("Viewport/Content/Preset_" + p.Id);
                Assert.IsNotNull(item, p.Id);
                ((RectTransform)item).GetWorldCorners(cell);
                for (int i = 0; i < 4; i++)
                {
                    Assert.GreaterOrEqual(cell[i].x, area[0].x - 0.01f, p.Id + " left edge is inside the popup");
                    Assert.LessOrEqual(cell[i].x, area[2].x + 0.01f, p.Id + " right edge is inside the popup");
                    Assert.GreaterOrEqual(cell[i].y, area[0].y - 0.01f, p.Id + " bottom edge is inside the popup");
                    Assert.LessOrEqual(cell[i].y, area[2].y + 0.01f, p.Id + " top edge is inside the popup");
                }
            }
        }

        [UnityTest]
        public IEnumerator PickingAPreset_TurnsOnPlusSlots_AndASlotClickAddsARoomWithIt()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.AreEqual(RoomPresets.GuardId, b.SelectedPresetId);
            Assert.IsFalse(b.PresetPopupOpen);
            Assert.IsTrue(b.AddRoomMode);
            Assert.IsTrue(b.OverwritePresetMode);
            Assert.Greater(b.Ui.Minimap.SlotButtonCount, 0, "the + slots appear right after picking a preset");

            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(0, 1));
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.AreEqual(2, Room(b, "r2").Entities.Count(e => e.Type == EntityType.EnemyBasic));
            Assert.IsFalse(b.AddRoomMode, "the mode ends after adding");
        }

        [UnityTest]
        public IEnumerator PickingAPreset_ThenClickingARoom_AsksBeforeOverwriting()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.AddRoom();
            Place(b, EntityType.EnemyBasic, 3, 3);
            b.SelectRoom("r1");
            Assert.AreEqual("r1", b.CurrentRoomId);
            string before = DungeonWriter.Write(b.Editor.Snapshot());

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.KeyDoorId));

            // 시작점/출구가 있는 r1은 대화창 없이 이유를 알리고 모드는 유지한다.
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1"));
            Assert.IsFalse(b.DialogOpen);
            StringAssert.Contains("start or goal", b.Message);
            Assert.IsTrue(b.OverwritePresetMode);

            // r2는 확인 대화창을 거친다. 취소하면 그대로이고 모드는 유지된다.
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsTrue(b.DialogOpen);
            StringAssert.Contains("r2", b.Ui.Dialog.Message);
            Assert.IsTrue(b.Ui.Dialog.InvokeCancel());
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()));
            Assert.AreEqual("r1", b.CurrentRoomId, "cancelling does not change the active room");
            Assert.IsTrue(b.OverwritePresetMode);

            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsTrue(b.Ui.Dialog.InvokeConfirm());
            Assert.AreEqual(2, Room(b, "r2").Entities.Count);
            Assert.IsTrue(Room(b, "r2").Entities.Any(e => e.Type == EntityType.DoorLocked));
            Assert.AreEqual("r2", b.CurrentRoomId, "the overwritten room becomes active");
            Assert.IsFalse(b.AddRoomMode, "the mode ends after overwriting");

            Assert.IsTrue(b.Editor.Undo().Ok);
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()), "one undo restores the room");
        }

        [UnityTest]
        public IEnumerator PlainAddRoomMode_RoomClickStillSelectsTheRoom_AndMoveModeIsExclusive()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.AddRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            b.ToggleAddRoomMode();
            Assert.IsFalse(b.OverwritePresetMode, "the plain Add Room button is not the preset mode");
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1"));
            Assert.AreEqual("r1", b.CurrentRoomId);
            Assert.IsFalse(b.DialogOpen);

            b.TogglePresetPopup();
            Assert.IsTrue(b.Ui.Presets.InvokeItem(RoomPresets.GuardId));
            Assert.IsTrue(b.OverwritePresetMode);
            b.ToggleMoveRoomMode();
            Assert.IsFalse(b.OverwritePresetMode);
            Assert.IsTrue(b.MoveRoomMode);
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
