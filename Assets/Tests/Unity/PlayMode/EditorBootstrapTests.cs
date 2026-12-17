using System.Collections;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m5-editor.md §6 PlayMode 굵은 시나리오 4개(+ 포인터 경로). 전부 가짜 포인터와 Tick(held) 직접 호출이고
    /// 저장소는 메모리다(프레임 대기와 실제 키/마우스 입력, 디스크 쓰기 없음).
    /// </summary>
    public class EditorBootstrapTests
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

        private EditorBootstrap Boot(MemoryDungeonStorage storage, FakePointer pointer = null)
        {
            _root = new GameObject("TestEditor");
            EditorBootstrap b = _root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            DungeonEditor editor = DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester");
            b.Initialize(editor, storage, pointer ?? new FakePointer(), Start);
            return b;
        }

        private static IClock Clock()
        {
            return new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc));
        }

        private static List<PlayAction> SolverPath(EditorBootstrap b)
        {
            SolveResult r = DungeonSolver.Solve(b.Editor.Snapshot(), new SolverOptions(), Clock());
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            return r.Path;
        }

        /// <summary>경로를 "계속 누름"으로 바꿔 넣는다(마지막에 한 틱 더 넣어 도착을 처리한다).</summary>
        private static void PlayPath(PlayBootstrap play, List<PlayAction> path)
        {
            Assert.IsTrue(play.DrivePath(path), "the path was followed with free motion");
        }

        private static void Click(EditorBootstrap b, ToolSelection tool, int x, int y)
        {
            b.SelectTool(tool);
            Assert.IsTrue(b.ClickCell(x, y).Ok, "click " + tool.Kind + " " + tool.Entity + " at " + x + "," + y);
        }

        [UnityTest]
        public IEnumerator ToggleLanguage_SwitchesStatusAndMessages_AndKeepsObjectNames()
        {
            UiLanguage original = UiText.Current;
            try
            {
                UiText.Current = UiLanguage.En;
                EditorBootstrap b = Boot(new MemoryDungeonStorage());
                yield return null;
                int buttons = b.Ui.ButtonCount;
                StringAssert.Contains("Tool:", b.StatusText);
                StringAssert.Contains("Check:", b.StatusText);

                b.ToggleLanguage();
                Assert.AreEqual(UiLanguage.Ko, UiText.Current);
                StringAssert.Contains("검사:", b.StatusText);
                StringAssert.Contains("증명:", b.StatusText);
                StringAssert.Contains("샌드박스", b.StatusText);
                b.SelectTool(new ToolSelection(ToolKind.Entity, EntityType.DoorLocked));
                StringAssert.Contains("도구: 개체 잠긴 문", b.StatusText);
                Assert.AreEqual(buttons, b.Ui.ButtonCount, "the language button is outside the tool panel");
                Assert.IsNotNull(b.transform.Find("EditorCanvas/ToolPanel/Page_Room/Add Room"), "object names stay English");

                b.Solve();
                StringAssert.Contains("풀", b.Message);

                b.ToggleLanguage();
                Assert.AreEqual(UiLanguage.En, UiText.Current);
                StringAssert.Contains("Check:", b.StatusText);
            }
            finally
            {
                UiText.Current = original;
                UiLanguageSetting.Save(original);
            }
        }

        [UnityTest]
        public IEnumerator ToolPanel_ShowsOneTabAtATime_FitsTheScreen_AndKeepsClearOfTheLanguageButton()
        {
            EditorBootstrap b = Boot(new MemoryDungeonStorage());
            yield return null;
            Assert.AreEqual(4, b.Ui.TabCount);
            Assert.AreEqual(EditorUi.TabDraw, b.Ui.CurrentTab);
            Transform panel = b.transform.Find("EditorCanvas/ToolPanel");
            string[] pages = { "Page_Draw", "Page_Place", "Page_Room", "Page_File" };
            for (int t = 0; t < pages.Length; t++)
            {
                b.Ui.SelectTab(t);
                for (int p = 0; p < pages.Length; p++)
                {
                    Assert.AreEqual(p == t, panel.Find(pages[p]).gameObject.activeSelf, pages[p] + " on tab " + t);
                }

                // 기준 해상도 1280x720에서 패널(위 여백 8)이 화면 안에 든다.
                Assert.LessOrEqual(b.Ui.PanelHeight + 8f, 720f, "tab " + t + " fits on screen");
            }

            Assert.IsNotNull(panel.Find("Page_File/" + UiText.English("editor.btn.back_village")), "back to village lives in the file tab");

            // 언어 버튼은 패널과 다른 모서리(오른쪽 위)에 있다.
            var lang = (RectTransform)b.transform.Find("EditorCanvas/" + UiText.English("lang.switch"));
            Assert.IsNotNull(lang);
            Assert.AreEqual(new Vector2(1f, 1f), lang.anchorMin);

            // 테스트 플레이 나가기 버튼도 오른쪽 위다. 왼쪽 위는 플레이 HUD 판 자리.
            var exit = (RectTransform)b.transform.Find("EditorCanvas/" + UiText.English("editor.btn.exit_test"));
            Assert.IsNotNull(exit);
            Assert.AreEqual(new Vector2(1f, 1f), exit.anchorMin, "the exit button keeps clear of the play HUD panel");
        }

        // 시나리오 1
        [UnityTest]
        public IEnumerator Boot_CreatesANewDungeon_AndTheGridMatchesIt()
        {
            EditorBootstrap b = Boot(new MemoryDungeonStorage());
            yield return null;
            DungeonData d = b.Editor.Snapshot();
            Assert.AreEqual("r1", b.CurrentRoomId);
            Assert.AreEqual(EditorMode.Edit, b.Mode);
            Assert.Greater(b.View.ObjectCount, 0);
            Assert.AreEqual(EditGridView.ExpectedObjectCount(d, d.Rooms[0]), b.View.ObjectCount);
            Assert.IsNotNull(b.transform.Find("EditorCanvas"), "the uGUI canvas should exist");
            Assert.Greater(b.Ui.ButtonCount, 25);
            StringAssert.Contains("SANDBOX", b.StatusText);

            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Click(b, new ToolSelection(ToolKind.Wall), 4, 3);
            Assert.AreEqual(EditGridView.ExpectedObjectCount(b.Editor.Snapshot(), b.Editor.Snapshot().Rooms[0]), b.View.ObjectCount);
            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Assert.AreEqual(EditError.Occupied, b.ClickCell(3, 3).Error, "painting under the key is refused");
            StringAssert.Contains("Occupied", b.Message);
        }

        // 시나리오 2
        [UnityTest]
        public IEnumerator SavingBeforeClearing_IsRejected_WithNoCharge()
        {
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = Boot(storage);
            yield return null;
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.DoorLocked), 5, 3);
            Click(b, new ToolSelection(ToolKind.Start), 2, 2);
            Click(b, new ToolSelection(ToolKind.GoalExit), 8, 5);

            SaveResult r = b.Save();
            Assert.AreEqual(SaveError.NotCleared, r.Error);
            Assert.AreEqual(0, b.Ledger.Transactions.Count);
            Assert.AreEqual(Start, b.Ledger.Balances);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
            StringAssert.Contains("clear it yourself", b.Message);
        }

        // 시나리오 3
        [UnityTest]
        public IEnumerator TestPlay_RecordsAProof_AndSavingChargesTheQuote()
        {
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = Boot(storage);
            yield return null;
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.DoorLocked), 5, 3);
            Assert.AreEqual(DraftError.None, b.SaveDraft());
            string id = b.Editor.Snapshot().Id;
            CollectionAssert.AreEqual(new[] { id }, storage.List(StorageKind.Draft));

            Assert.IsTrue(b.BeginTestPlay(null));
            Assert.AreEqual(EditorMode.TestPlay, b.Mode);
            Assert.IsNotNull(b.Play);
            PlayPath(b.Play, SolverPath(b));
            b.PollTestPlay();
            yield return null;

            Assert.AreEqual(EditorMode.Edit, b.Mode);
            Assert.IsNull(b.Play);
            Assert.IsNotNull(b.Proof);
            Assert.IsTrue(b.ProofIsValid);
            StringAssert.Contains("Proof: valid", b.StatusText);

            BudgetQuote quote = b.Quote;
            SaveResult r = b.Save();
            Assert.IsTrue(r.Ok, r.Error.ToString());
            Assert.AreEqual(quote.Charge, r.Quote.Charge);
            Assert.IsFalse(r.Quote.Charge.IsZero);
            Assert.AreEqual(Start - r.Quote.Charge, b.Ledger.Balances);
            CollectionAssert.AreEqual(new[] { id }, storage.List(StorageKind.Saved));
            Assert.AreEqual(0, storage.List(StorageKind.Draft).Count);
        }

        // 시나리오 4
        [UnityTest]
        public IEnumerator OpenedSave_InvalidatesItsProofWhenBlocked_AndUndoRestoresIt()
        {
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = Boot(storage);
            yield return null;
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Assert.IsTrue(b.BeginTestPlay(null));
            PlayPath(b.Play, SolverPath(b));
            b.PollTestPlay();
            Assert.IsTrue(b.Save().Ok);
            int transactions = b.Ledger.Transactions.Count;
            Assert.AreEqual(1, transactions);

            Assert.AreEqual(DraftError.None, b.OpenSaved());
            Assert.IsTrue(b.ProofIsValid, "the stored proof replays on the opened dungeon");

            // 증명의 첫 걸음이 닿는 칸에 열쇠 없는 잠긴 문을 놓아 증명을 막는다.
            DungeonData d = b.Editor.Snapshot();
            PlayAction first;
            Assert.IsTrue(ClearProof.TryAction(b.Proof.Moves[0], out first));
            int x = d.Start.Pos.X + (first == PlayAction.Right ? 1 : first == PlayAction.Left ? -1 : 0);
            int y = d.Start.Pos.Y + (first == PlayAction.Down ? 1 : first == PlayAction.Up ? -1 : 0);
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.DoorLocked), x, y);
            Assert.IsFalse(b.ProofIsValid);
            StringAssert.Contains("Proof: invalid", b.StatusText);

            SaveResult rejected = b.Save();
            Assert.AreEqual(SaveError.NotCleared, rejected.Error);
            Assert.AreEqual(transactions, b.Ledger.Transactions.Count);

            b.Undo();
            Assert.IsTrue(b.ProofIsValid);
            SaveResult again = b.Save();
            Assert.IsTrue(again.Ok, again.Error.ToString());
            Assert.IsTrue(again.Quote.Charge.IsZero, "nothing was added to the saved version");
            Assert.AreEqual(transactions, b.Ledger.Transactions.Count);
        }

        [UnityTest]
        public IEnumerator PointerPipeline_ClicksTheCellUnderTheCursor()
        {
            var pointer = new FakePointer();
            EditorBootstrap b = Boot(new MemoryDungeonStorage(), pointer);
            yield return null;
            if (b.ViewCamera.pixelWidth <= 0 || b.ViewCamera.pixelHeight <= 0)
            {
                Assert.Ignore("no viewport in this environment (batch mode without graphics)");
            }

            b.SelectTool(new ToolSelection(ToolKind.Wall));
            Vector3 screen = b.ViewCamera.WorldToScreenPoint(EditWorld.CellToWorld(b.Placements[0], 4, 3));
            pointer.Position = new Vector2(screen.x, screen.y);
            pointer.PressedThisFrame = true;
            pointer.PrimaryHeld = true;
            b.UpdateEditor();
            Assert.AreEqual('.', b.Editor.Snapshot().Rooms[0].Tiles[3][4], "a click is confirmed on release, not on press");
            pointer.PressedThisFrame = false;
            pointer.PrimaryHeld = false;
            pointer.ReleasedThisFrame = true;
            b.UpdateEditor();
            pointer.ReleasedThisFrame = false;
            Assert.AreEqual('#', b.Editor.Snapshot().Rooms[0].Tiles[3][4]);
            Assert.IsTrue(b.View.CursorVisible);

            pointer.IsOverUi = true;
            Vector3 other = b.ViewCamera.WorldToScreenPoint(EditWorld.CellToWorld(b.Placements[0], 6, 3));
            pointer.Position = new Vector2(other.x, other.y);
            b.UpdateEditor();
            Assert.AreEqual('.', b.Editor.Snapshot().Rooms[0].Tiles[3][6], "a click over the UI is not a cell click");
        }

        [UnityTest]
        public IEnumerator TestPlay_IsRefused_WhenTheDungeonIsStructurallyInvalid()
        {
            EditorBootstrap b = Boot(new MemoryDungeonStorage());
            yield return null;
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.Switch), 3, 3); // 대상 없는 스위치
            Assert.IsFalse(b.BeginTestPlay(null));
            Assert.AreEqual(EditorMode.Edit, b.Mode);
            Assert.IsNull(b.Play);
            StringAssert.Contains("Cannot test play", b.Message);
        }

        [UnityTest]
        public IEnumerator LinkTool_CanBeFinishedInAnotherRoom()
        {
            EditorBootstrap b = Boot(new MemoryDungeonStorage());
            yield return null;
            b.AddRoom();
            b.PreviousRoom();
            Assert.AreEqual("r1", b.CurrentRoomId);
            b.SelectTool(new ToolSelection(ToolKind.Link));
            Assert.IsTrue(b.ClickCell(5, 5).Ok);
            b.NextRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            Assert.IsTrue(b.Tools.HasPendingLink, "changing rooms keeps the pending first click");
            Assert.IsTrue(b.ClickCell(2, 2).Ok);
            LinkData link = b.Editor.Snapshot().Links[0];
            Assert.AreEqual("r1", link.From.Room);
            Assert.AreEqual("r2", link.To.Room);
            Assert.IsFalse(b.Tools.HasPendingLink);
        }

        [UnityTest]
        public IEnumerator RoomsAndUndo_KeepTheViewInSync()
        {
            EditorBootstrap b = Boot(new MemoryDungeonStorage());
            yield return null;
            b.AddRoom();
            Assert.AreEqual("r2", b.CurrentRoomId);
            DungeonData d = b.Editor.Snapshot();
            Assert.AreEqual(EditGridView.ExpectedObjectCount(d, d.Rooms[1]), b.View.ObjectCount);
            b.PreviousRoom();
            Assert.AreEqual("r1", b.CurrentRoomId);
            b.Undo();
            Assert.AreEqual(1, b.Editor.Snapshot().Rooms.Count);
            Assert.AreEqual("r1", b.CurrentRoomId);
            b.Redo();
            Assert.AreEqual(2, b.Editor.Snapshot().Rooms.Count);
        }
    }
}
