using System.Collections;
using System.Collections.Generic;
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
    /// docs/specs/_archive/m5-1-editor-ux.md §5 조건 7: 방 추가, 슬롯 선택, 다른 방 편집, 미니맵 클릭으로 방 전환,
    /// 스위치/도어 자동 연결과 라벨, 크로스룸 링크 유지, 카메라 제스처, 카메라 밖 방 생략.
    /// 전부 가짜 포인터와 메모리 저장소를 쓴다(실제 터치/마우스 입력과 디스크 쓰기 없음).
    /// </summary>
    public class EditorUxTests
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

        private EditorBootstrap Boot(FakePointer pointer = null)
        {
            _root = new GameObject("TestEditor");
            EditorBootstrap b = _root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            DungeonEditor editor = DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester");
            b.Initialize(editor, new MemoryDungeonStorage(), pointer ?? new FakePointer(), Start);
            return b;
        }

        private static bool HasViewport(EditorBootstrap b)
        {
            return b.ViewCamera.pixelWidth > 0 && b.ViewCamera.pixelHeight > 0;
        }

        [UnityTest]
        public IEnumerator AddRoomMode_PicksAnySlot_AndTheOtherRoomCanBeEdited()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            Assert.IsFalse(b.AddRoomMode);
            Assert.AreEqual(0, b.Ui.Minimap.SlotButtonCount);
            b.ToggleAddRoomMode();
            Assert.IsTrue(b.AddRoomMode);
            Assert.Greater(b.Minimap.EmptySlots.Count, 0);
            Assert.AreEqual(b.Minimap.EmptySlots.Count, b.Ui.Minimap.SlotButtonCount);

            // Esc는 방 추가 모드를 끝낸다.
            pointer.CancelPressedThisFrame = true;
            b.UpdateEditor();
            pointer.CancelPressedThisFrame = false;
            Assert.IsFalse(b.AddRoomMode);
            Assert.AreEqual(0, b.Ui.Minimap.SlotButtonCount);
            Assert.AreEqual(1, b.Editor.Snapshot().Rooms.Count);

            // 멀리 있는 빈 슬롯도 고를 수 있다(고립 방 허용).
            b.ToggleAddRoomMode();
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(0, 1), "the + slot button exists and is wired");
            Assert.IsFalse(b.AddRoomMode);
            Assert.AreEqual("r2", b.CurrentRoomId);
            GridPos slot;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r2", out slot));
            Assert.AreEqual(new GridPos(0, 1), slot);
            Assert.AreEqual(EditError.Occupied, b.AddRoomAtSlot(0, 1).Error, "the slot is taken now");

            // 다른 방(r1)을 월드 클릭 경로로 편집하면 그 방이 활성 방이 된다.
            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Assert.IsTrue(b.ClickCell("r1", 4, 3).Ok);
            Assert.AreEqual("r1", b.CurrentRoomId);
            Assert.AreEqual('#', b.Editor.Snapshot().Rooms[0].Tiles[3][4]);
            Assert.IsTrue(b.View.IsRoomBuilt("r1") && b.View.IsRoomBuilt("r2"), "both rooms are drawn at once");
            Assert.Greater(b.View.TintOf("r1"), b.View.TintOf("r2"), "the active room is brighter");
        }

        [UnityTest]
        public IEnumerator MoveRoomMode_MovesToEmptySlot_UndoRestores_EscCancels()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;

            Assert.IsFalse(b.MoveRoomMode);
            b.ToggleMoveRoomMode();
            Assert.IsTrue(b.MoveRoomMode);
            Assert.Greater(b.Ui.Minimap.SlotButtonCount, 0);
            Assert.IsFalse(b.Ui.Minimap.InvokeSlotButton(0, 0), "the active room's own slot is not a candidate");

            pointer.CancelPressedThisFrame = true;
            b.UpdateEditor();
            pointer.CancelPressedThisFrame = false;
            Assert.IsFalse(b.MoveRoomMode);
            Assert.AreEqual(0, b.Ui.Minimap.SlotButtonCount);

            b.ToggleMoveRoomMode();
            Assert.IsTrue(b.Ui.Minimap.InvokeSlotButton(2, 1));
            Assert.IsFalse(b.MoveRoomMode);
            GridPos slot;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r1", out slot));
            Assert.AreEqual(new GridPos(2, 1), slot);

            b.Undo();
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r1", out slot));
            Assert.AreEqual(new GridPos(0, 0), slot);
        }

        [UnityTest]
        public IEnumerator MoveRoomMode_ClickingAnotherRoomSwaps_AsOneUndoStep_AndModesAreExclusive()
        {
            EditorBootstrap b = Boot();
            yield return null;

            b.AddRoomAtSlot(3, 1); // r2, 활성
            b.SelectRoom("r1");
            GridPos s1;
            GridPos s2;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r1", out s1));
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r2", out s2));

            // 이동 모드가 아닐 때 방 사각형 클릭은 방 전환이다.
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.AreEqual("r2", b.CurrentRoomId);
            b.SelectRoom("r1");

            b.ToggleAddRoomMode();
            b.ToggleMoveRoomMode();
            Assert.IsTrue(b.MoveRoomMode);
            Assert.IsFalse(b.AddRoomMode, "turning one mode on turns the other off");
            b.ToggleAddRoomMode();
            Assert.IsTrue(b.AddRoomMode);
            Assert.IsFalse(b.MoveRoomMode);
            b.ToggleMoveRoomMode();

            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1"), "clicking the active room does nothing");
            Assert.IsTrue(b.MoveRoomMode);
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.IsFalse(b.MoveRoomMode);
            Assert.AreEqual("r1", b.CurrentRoomId, "the active room stays the same");
            GridPos n1;
            GridPos n2;
            b.Editor.TryGetRoomLayout("r1", out n1);
            b.Editor.TryGetRoomLayout("r2", out n2);
            Assert.AreEqual(s2, n1);
            Assert.AreEqual(s1, n2);

            b.Undo();
            b.Editor.TryGetRoomLayout("r1", out n1);
            b.Editor.TryGetRoomLayout("r2", out n2);
            Assert.AreEqual(s1, n1);
            Assert.AreEqual(s2, n2);
        }

        [UnityTest]
        public IEnumerator MoveRoomMode_TestPlayTurnsItOff()
        {
            EditorBootstrap b = Boot();
            yield return null;

            b.ToggleMoveRoomMode();
            Assert.IsTrue(b.MoveRoomMode);
            Assert.IsTrue(b.BeginTestPlay(null));
            Assert.IsFalse(b.MoveRoomMode);
            b.EndTestPlay();
        }

        [UnityTest]
        public IEnumerator PointerPicksTheRoomUnderTheCursor_InAnotherSlot()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            if (!HasViewport(b))
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            Assert.IsTrue(b.AddRoomAtSlot(1, 0).Ok);
            b.SelectRoom("r1");
            b.CameraRig.Snap(Vector3.zero, 30f); // 두 방이 모두 보이는 큰 화면
            b.TickCamera(0f);

            b.SelectTool(new ToolSelection(ToolKind.Wall));
            RoomPlacement r2 = b.Placements[1];
            Vector3 screen = b.ViewCamera.WorldToScreenPoint(EditWorld.CellToWorld(r2, 2, 2));
            pointer.Position = new Vector2(screen.x, screen.y);
            pointer.PressedThisFrame = true;
            pointer.PrimaryHeld = true;
            b.UpdateEditor();
            pointer.PressedThisFrame = false;
            pointer.PrimaryHeld = false;
            pointer.ReleasedThisFrame = true;
            b.UpdateEditor();
            pointer.ReleasedThisFrame = false;
            Assert.AreEqual("r2", b.CurrentRoomId, "clicking another room activates it");
            Assert.AreEqual('#', b.Editor.Snapshot().Rooms[1].Tiles[2][2]);
            Assert.AreEqual('.', b.Editor.Snapshot().Rooms[0].Tiles[2][2]);
        }

        [UnityTest]
        public IEnumerator MinimapClick_SwitchesTheRoom_AndTheCameraFliesThere()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(3, 1).Ok);
            b.SelectRoom("r1");
            Assert.AreEqual("r1", b.CurrentRoomId);
            Assert.AreEqual(2, b.Ui.Minimap.RoomButtonCount);

            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            Assert.AreEqual("r2", b.CurrentRoomId);
            Vector3 target = b.CameraRig.TargetFocus;
            Assert.AreEqual(EditWorld.SlotCenter(3, 1).x, target.x, 0.001f);
            Assert.AreEqual(EditWorld.SlotCenter(3, 1).z, target.z, 0.001f);

            b.TickCamera(10f);
            Assert.IsFalse(b.CameraRig.IsMoving, "the smooth move settles");
            Assert.AreEqual(target.x, b.CameraRig.Focus.x, 0.01f);
            Assert.Greater(b.View.ObjectCount, 0, "the active room is drawn");
            Assert.IsTrue(b.View.IsRoomBuilt("r2"));
        }

        [UnityTest]
        public IEnumerator SwitchAndDoor_AutoLink_ShowNumbersAndAStatusLine()
        {
            EditorBootstrap b = Boot();
            yield return null;

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorSwitch));
            EditResult door = b.ClickCell(5, 3);
            Assert.IsTrue(door.Ok);
            Assert.IsNull(door.AutoLinkedId);
            Assert.AreEqual("D?", b.Labels.Entities[door.NewId].Text);
            Assert.IsTrue(b.Labels.Entities[door.NewId].Warn, "an unpaired door uses the warning colour");
            CollectionAssert.Contains(b.View.LabelTexts("r1"), "D?");

            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.Switch));
            EditResult sw = b.ClickCell(3, 3);
            Assert.IsTrue(sw.Ok);
            Assert.AreEqual(door.NewId, sw.AutoLinkedId);
            CollectionAssert.AreEqual(new[] { door.NewId }, b.Editor.SwitchTargets(sw.NewId));
            Assert.AreEqual("S1", b.Labels.Entities[sw.NewId].Text);
            Assert.AreEqual("D1", b.Labels.Entities[door.NewId].Text);
            Assert.IsFalse(b.Labels.Entities[door.NewId].Warn);
            CollectionAssert.Contains(b.View.LabelTexts("r1"), "S1");
            CollectionAssert.Contains(b.View.LabelTexts("r1"), "D1");
            CollectionAssert.DoesNotContain(b.View.LabelTexts("r1"), "D?");
            StringAssert.Contains("Switch S1", b.Message);
            StringAssert.Contains("Door D1 linked", b.Message);

            // 한 명령 = undo 한 단계: 되돌리면 도어와 연결이 함께 사라진다.
            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorSwitch));
            EditResult door2 = b.ClickCell(6, 3);
            Assert.IsNull(door2.AutoLinkedId, "no unpaired switch is left");
            Assert.AreEqual("D?", b.Labels.Entities[door2.NewId].Text);
            b.Undo();
            Assert.IsFalse(b.Labels.Entities.ContainsKey(door2.NewId));

            // 짝 없는 스위치는 S?.
            b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.Switch));
            EditResult sw2 = b.ClickCell(7, 3);
            Assert.AreEqual("S?", b.Labels.Entities[sw2.NewId].Text);
            Assert.IsTrue(b.Labels.Entities[sw2.NewId].Warn);
        }

        [UnityTest]
        public IEnumerator LinkAcrossRooms_SurvivesRoomSwitchesAndShowsLabels()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(1, 0).Ok);
            b.SelectRoom("r1");

            b.SelectTool(new ToolSelection(ToolKind.Link));
            Assert.IsTrue(b.ClickCell(5, 5).Ok);
            Assert.IsTrue(b.Tools.HasPendingLink);
            b.SelectRoom("r2");
            Assert.IsTrue(b.Tools.HasPendingLink, "switching the active room keeps the first click");
            Assert.IsTrue(b.View.PendingVisible, "the pending marker is shown in the other room");
            Assert.IsTrue(b.ClickCell(2, 2).Ok);
            Assert.AreEqual(1, b.Editor.Snapshot().Links.Count);

            CollectionAssert.Contains(b.View.LabelTexts("r1"), "→r2");
            CollectionAssert.Contains(b.View.LabelTexts("r2"), "→r1");
            Assert.AreEqual(1, b.Minimap.Links.Count);
            Assert.AreEqual(1, b.Ui.Minimap.LinkLineCount);

            // 같은 방 안 링크 라벨은 도착 좌표.
            Assert.IsTrue(b.ClickCell(3, 3).Ok);
            Assert.IsTrue(b.ClickCell(6, 3).Ok);
            CollectionAssert.Contains(b.View.LabelTexts("r2"), "→(6,3)");
            Assert.AreEqual(1, b.Minimap.Links.Count, "same-room links are not drawn on the minimap");
        }

        [UnityTest]
        public IEnumerator PanTool_AndMiddleDrag_MoveTheCamera_WithoutEditing()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(pointer);
            yield return null;
            if (!HasViewport(b))
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            string before = DungeonWriter.Write(b.Editor.Snapshot());
            b.SelectPanTool();
            Assert.IsTrue(b.PanTool);
            StringAssert.Contains("Tool: Pan", b.StatusText);
            Vector3 focus = b.CameraRig.Focus;

            pointer.Position = new Vector2(300f, 300f);
            pointer.PrimaryHeld = true;
            pointer.PressedThisFrame = true;
            b.UpdateEditor();
            pointer.PressedThisFrame = false;
            pointer.Position = new Vector2(380f, 340f);
            b.UpdateEditor();
            pointer.PrimaryHeld = false;
            b.UpdateEditor();
            Assert.AreNotEqual(focus, b.CameraRig.Focus, "dragging with the pan tool moves the camera");
            Assert.AreEqual(before, DungeonWriter.Write(b.Editor.Snapshot()), "pan never edits");

            // 편집 도구에서는 가운데 버튼 드래그가 이동이고 클릭은 편집이 아니다.
            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Assert.IsFalse(b.PanTool);
            focus = b.CameraRig.Focus;
            pointer.MiddleHeld = true;
            pointer.Position = new Vector2(400f, 300f);
            b.UpdateEditor();
            pointer.Position = new Vector2(350f, 280f);
            b.UpdateEditor();
            pointer.MiddleHeld = false;
            Assert.AreNotEqual(focus, b.CameraRig.Focus);

            // 휠 줌.
            float size = b.CameraRig.OrthoSize;
            pointer.ScrollY = 120f;
            b.UpdateEditor();
            pointer.ScrollY = 0f;
            Assert.Less(b.CameraRig.OrthoSize, size);
            Assert.AreEqual(b.CameraRig.Frame().Position.y, b.ViewCamera.transform.position.y, 0.001f, "the camera follows the rig");
        }

        [UnityTest]
        public IEnumerator RoomsFarFromTheCamera_AreNotDrawn_UntilTheyComeIntoView()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(30, 0).Ok);
            Assert.IsTrue(b.AddRoomAtSlot(-30, 0).Ok);
            b.SelectRoom("r1");
            b.TickCamera(10f);
            Assert.IsTrue(b.View.IsRoomBuilt("r1"));
            Assert.IsFalse(b.View.IsRoomBuilt("r2"), "a room far off screen is not built");
            Assert.IsFalse(b.View.IsRoomBuilt("r3"));
            Assert.AreEqual(1, b.View.BuiltRoomCount);

            b.SelectRoom("r2");
            b.TickCamera(10f);
            Assert.IsTrue(b.View.IsRoomBuilt("r2"));
            Assert.IsFalse(b.View.IsRoomBuilt("r1"), "the room left behind is dropped again");
            Assert.AreEqual(1, b.View.BuiltRoomCount);

            // 큰 줌아웃에서는 가까운 방들이 함께 그려진다.
            b.CameraRig.Snap(Vector3.zero, EditorCameraRig.MaxOrthoSize);
            b.TickCamera(0f);
            Assert.IsTrue(b.View.IsRoomBuilt("r1"));
        }

        [UnityTest]
        public IEnumerator ManyRooms_AllStayConsistentWithTheEditor()
        {
            EditorBootstrap b = Boot();
            yield return null;
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(b.AddRoomAtSlot((i % 5) + 1, i / 5 + 1).Ok);
            }

            Assert.AreEqual(21, b.Editor.Snapshot().Rooms.Count);
            // 미니맵은 고정 크기 박스라 먼 방은 박스 밖일 수 있다: 보이는 범위(마름모) 안 방만 모델과 UI가 일치한다.
            float reach = MinimapLayout.VisibleReach(EditorMinimap.BoxWidth, b.MinimapCell) + 2f;
            int inView = 0;
            foreach (RoomPlacement p in b.Placements)
            {
                if (System.Math.Abs(p.SlotX - b.Minimap.BaseX) + System.Math.Abs(p.SlotY - b.Minimap.BaseY) <= reach)
                {
                    inView++;
                }
            }

            Assert.AreEqual(inView, b.Minimap.Rooms.Count);
            Assert.AreEqual(b.Minimap.Rooms.Count, b.Ui.Minimap.RoomButtonCount);
            Assert.Greater(b.Minimap.Rooms.Count, 1);
            b.CameraRig.Snap(Vector3.zero, EditorCameraRig.MaxOrthoSize);
            b.TickCamera(0f);
            DungeonData d = b.Editor.Snapshot();
            Assert.AreEqual(EditGridView.ExpectedObjectCount(d, d.Rooms.Find(r => r.Id == b.CurrentRoomId)), b.View.ObjectCount);
            Assert.Greater(b.View.BuiltRoomCount, 1);
            Assert.AreEqual(0, b.Editor.Validate().Count);
        }

        [UnityTest]
        public IEnumerator MinimapDrag_MovesTheContentByTheDragSensitivity_AndBackAgain()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(4, 2).Ok);
            b.SelectRoom("r1");
            Vector2 before;
            Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out before));

            // 안쪽(r2 쪽)으로 끌어서 경계에 막히지 않게 한다: 포인터가 왼쪽으로 20 움직이면 내용은 감도(0.75)만큼, 즉 왼쪽으로 15 움직여야 한다.
            b.Ui.Minimap.DragBy(new Vector2(-20f, 0f));
            Vector2 after;
            Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out after));
            Assert.AreEqual(-20f * EditorMinimap.DragSensitivity, after.x - before.x, 0.1f, "content follows the pointer horizontally, scaled by the drag sensitivity");
            Assert.AreEqual(0f, after.y - before.y, 0.1f);

            // 위쪽으로 12 끌기(가로 폭 안쪽이 되도록 반대로 되돌린 뒤).
            b.Ui.Minimap.DragBy(new Vector2(20f, 0f));
            Vector2 again;
            Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out again));
            Assert.AreEqual(0f, again.x - before.x, 0.1f, "dragging back returns to the start");
            Assert.AreEqual(0f, again.y - before.y, 0.1f);
        }

        [UnityTest]
        public IEnumerator ViewChange_RedrawsTheMinimapAndKeepsTheDragOneToOne()
        {
            ViewSetting.Current = ViewPresets.Quarter;
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(4, 2).Ok);
            b.SelectRoom("r1");
            try
            {
                Vector2 quarter;
                Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out quarter));
                foreach (ViewPreset preset in new[] { ViewPresets.Top60, ViewPresets.Top60Persp, ViewPresets.Quarter })
                {
                    ViewSetting.Current = preset;
                    b.TickCamera(0f);
                    Vector2 before;
                    Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out before), preset.Name);
                    if (!preset.Diagonal)
                    {
                        Assert.Greater(Mathf.Abs(quarter.x - before.x), 0.5f, "front view draws the grid unrotated: " + preset.Name);
                    }
                    else
                    {
                        Assert.AreEqual(quarter.x, before.x, 0.1f, "back to the quarter view layout");
                        Assert.AreEqual(quarter.y, before.y, 0.1f);
                    }

                    b.Ui.Minimap.DragBy(new Vector2(-20f, 0f));
                    Vector2 after;
                    Assert.IsTrue(b.Ui.Minimap.TryGetRoomLocalPosition("r2", out after), preset.Name);
                    Assert.AreEqual(-20f * EditorMinimap.DragSensitivity, after.x - before.x, 0.1f, "drag follows the pointer: " + preset.Name);
                    Assert.AreEqual(0f, after.y - before.y, 0.1f, preset.Name);
                    b.Ui.Minimap.DragBy(new Vector2(20f, 0f));
                }
            }
            finally
            {
                ViewSetting.Reset();
            }
        }

        [UnityTest]
        public IEnumerator Pick_OnTopOfAModel_PicksTheModelCell_NotTheFloorBehindIt()
        {
            EditorBootstrap b = Boot();
            yield return null;
            b.TickCamera(0f);
            DungeonData d = b.Editor.Snapshot();
            RoomData room = d.Rooms[0];
            RoomPlacement place;
            Assert.IsTrue(EditWorld.TryFind(EditWorld.Placements(d), room.Id, out place));

            int checkedWalls = 0;
            for (int x = 0; x < room.Size.W; x++)
            {
                if (room.Tiles[0][x] != TileLegend.Wall)
                {
                    continue;
                }

                // 북쪽 벽 윗면의 먼 가장자리: 지면으로 그으면 방 밖이지만, 화면에서는 이 벽 위다.
                Vector3 top = EditWorld.CellToWorld(place, x, 0) + new Vector3(0f, RoomLayout.NormalWallHeight - 0.02f, 0.4f);
                string roomId;
                int cx, cy;
                Assert.IsTrue(b.TryPick(b.ViewCamera.WorldToScreenPoint(top), out roomId, out cx, out cy), "wall " + x);
                Assert.AreEqual(room.Id, roomId);
                Assert.AreEqual(x, cx);
                Assert.AreEqual(0, cy);
                checkedWalls++;
            }

            Assert.Greater(checkedWalls, 0, "the room has walls on its north row");
        }

        [UnityTest]
        public IEnumerator Minimap_SelectingARoom_EasesTheFocusInsteadOfJumping()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(4, 2).Ok);
            Assert.AreEqual("r2", b.CurrentRoomId);
            // 방을 만든 직후에도 초점은 아직 이전 방(r1, 0,0) 근처에 있다.
            Assert.Less(b.Minimap.FocusX, 1f, "the focus does not jump to the new room");
            float last = b.Minimap.FocusX;

            b.TickMinimap(0.05f);
            Assert.Greater(b.Minimap.FocusX, last, "it moves toward the new room");
            Assert.Less(b.Minimap.FocusX, 4f, "but not all at once");

            for (int i = 0; i < 60; i++)
            {
                b.TickMinimap(0.05f);
            }

            Assert.AreEqual(4f, b.Minimap.FocusX, 0.05f);
            Assert.AreEqual(2f, b.Minimap.FocusY, 0.05f);

            // 미니맵에서 방을 고르는 경로도 같다.
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1"));
            Assert.AreEqual("r1", b.CurrentRoomId);
            Assert.Greater(b.Minimap.FocusX, 3f, "starts from where the view was");
            for (int i = 0; i < 60; i++)
            {
                b.TickMinimap(0.05f);
            }

            Assert.AreEqual(0f, b.Minimap.FocusX, 0.05f);

            // 끌기 시작하면 이동이 멈추고 사용자 위치를 따른다.
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r2"));
            b.PanMinimapBy(0.5f, 0f);
            float held = b.Minimap.FocusX;
            b.TickMinimap(0.5f);
            Assert.AreEqual(held, b.Minimap.FocusX, 1e-4f, "a user drag cancels the easing");
        }

        [UnityTest]
        public IEnumerator MinimapZoom_StopsAtTheCellRange_AndKeepsTheFocus()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(4, 2).Ok);
            for (int i = 0; i < 60; i++)
            {
                b.TickMinimap(0.05f);
            }

            float fx = b.Minimap.FocusX;
            float fy = b.Minimap.FocusY;
            Assert.AreEqual(MinimapLayout.DefaultCell, b.MinimapCell);

            for (int i = 0; i < 20; i++)
            {
                b.ZoomMinimap(MinimapLayout.ZoomStep);
            }

            Assert.AreEqual(MinimapLayout.MaxCell, b.MinimapCell, "zooming in stops at the maximum cell size");
            Assert.AreEqual(MinimapLayout.MaxCell, b.Minimap.Cell);
            Assert.AreEqual(fx, b.Minimap.FocusX, 1e-4f, "zoom never moves the focus");
            Assert.AreEqual(fy, b.Minimap.FocusY, 1e-4f);

            for (int i = 0; i < 40; i++)
            {
                b.ZoomMinimap(1f / MinimapLayout.ZoomStep);
            }

            Assert.AreEqual(MinimapLayout.MinCell, b.MinimapCell, "zooming out stops at the minimum cell size");
            Assert.AreEqual(fx, b.Minimap.FocusX, 1e-4f);
            Assert.AreEqual(fy, b.Minimap.FocusY, 1e-4f);
            Assert.IsTrue(b.Ui.Minimap.InvokeRoomButton("r1") && b.CurrentRoomId == "r1", "the minimap still works after zooming");
        }

        [UnityTest]
        public IEnumerator SavedLayout_IsKept_WhenTheDungeonIsReopened()
        {
            EditorBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(b.AddRoomAtSlot(4, 2).Ok);
            Assert.AreEqual(DraftError.None, b.SaveDraft());
            Assert.IsTrue(b.AddRoomAtSlot(0, 3).Ok);
            Assert.AreEqual(DraftError.None, b.LoadDraft());
            Assert.AreEqual(2, b.Editor.Snapshot().Rooms.Count);
            GridPos slot;
            Assert.IsTrue(b.Editor.TryGetRoomLayout("r2", out slot));
            Assert.AreEqual(new GridPos(4, 2), slot);
            Assert.AreEqual(2, b.Minimap.Rooms.Count);
        }
    }
}
