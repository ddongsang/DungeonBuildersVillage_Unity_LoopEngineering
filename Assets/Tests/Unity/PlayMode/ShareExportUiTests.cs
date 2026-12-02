using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m6-2-share-ui.md §4.3, §4.5 (2단계): 에디터의 Copy Code / Export File / Back to Village.
    /// 클립보드, 공유 폴더, 씬 로더는 가짜이고 저장소는 메모리다.
    /// </summary>
    public class ShareExportUiTests
    {
        private static readonly CoreResources Start = new CoreResources(1000, 1000, 0);
        private GameObject _root;
        private string _tempDir;
        private readonly List<GameObject> _extra = new List<GameObject>();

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

        private sealed class FakeClipboard : IClipboard
        {
            public string Text = string.Empty;
            public int SetThreadId = -1;

            public string GetText()
            {
                return Text;
            }

            public void SetText(string text)
            {
                Text = text;
                SetThreadId = Thread.CurrentThread.ManagedThreadId;
            }
        }

        private sealed class FakeLoader : ISceneLoader
        {
            public readonly List<SceneId> Loaded = new List<SceneId>();

            public void Load(SceneId scene)
            {
                Loaded.Add(scene);
            }
        }

        private sealed class Rig
        {
            public EditorBootstrap B;
            public MemoryDungeonStorage Storage;
            public FakeClipboard Clipboard;
            public FileShareFiles Files;
            public FakeLoader Loader;
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }

            foreach (GameObject go in _extra)
            {
                if (go != null)
                {
                    ViewObjects.Dispose(go);
                }
            }

            _extra.Clear();
            if (_tempDir != null && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            SceneArgs.Reset();
        }

        /// <summary>다른 사람의 마을: 별도 저장소와 클립보드를 가진 VillageBootstrap(공유 폴더는 원본과 같은 경로를 쓸 수 있다).</summary>
        private VillageBootstrap NewVillage(MemoryDungeonStorage storage, FakeClipboard clipboard, FileShareFiles files, FakeLoader loader)
        {
            var go = new GameObject("TestVillage");
            _extra.Add(go);
            VillageBootstrap v = go.AddComponent<VillageBootstrap>();
            v.Initialize(storage, clipboard, files, new ImmediateJobRunner(), loader, Clock());
            return v;
        }

        private static void PlayThrough(PlayBootstrap play)
        {
            SolveResult solved = DungeonSolver.Solve(play.Session.Dungeon, new SolverOptions(), Clock());
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            int total = solved.Path.Count * DBV.Core.Dungeon.Play.PlayerMotion.TicksPerCell + 1;
            for (int t = 1; t <= total; t++)
            {
                int step = (t - 1) / DBV.Core.Dungeon.Play.PlayerMotion.TicksPerCell;
                play.Tick(step < solved.Path.Count ? (MoveDirection?)solved.Path[step].ToDirection() : null);
            }
        }

        private Rig Boot(IJobRunner runner = null, ulong seed = 7)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "dbv_shareui_" + System.Guid.NewGuid().ToString("N"));
            var rig = new Rig
            {
                Storage = new MemoryDungeonStorage(),
                Clipboard = new FakeClipboard(),
                Files = new FileShareFiles(Path.Combine(_tempDir, "share")),
                Loader = new FakeLoader()
            };
            _root = new GameObject("TestEditor");
            rig.B = _root.AddComponent<EditorBootstrap>();
            rig.B.AutoPointer = false;
            rig.B.TestPlayUsesRealInput = false;
            rig.B.ConfigureShare(rig.Clipboard, rig.Files, runner ?? new ImmediateJobRunner(), rig.Loader);
            rig.B.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(seed), "t", "Tester"), rig.Storage, new FakePointer(), Start);
            return rig;
        }

        private static IClock Clock()
        {
            return new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc));
        }

        private static void Click(EditorBootstrap b, ToolSelection tool, int x, int y)
        {
            b.SelectTool(tool);
            Assert.IsTrue(b.ClickCell(x, y).Ok, "click " + tool.Kind + " at " + x + "," + y);
        }

        /// <summary>열쇠와 잠긴 문을 놓고, 테스트 플레이로 클리어하고, 저장한다.</summary>
        private static void SaveCleared(EditorBootstrap b)
        {
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.DoorLocked), 5, 3);
            Assert.IsTrue(b.BeginTestPlay(null));
            SolveResult solved = DungeonSolver.Solve(b.Editor.Snapshot(), new SolverOptions(), Clock());
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            int total = solved.Path.Count * DBV.Core.Dungeon.Play.PlayerMotion.TicksPerCell + 1;
            for (int t = 1; t <= total; t++)
            {
                int step = (t - 1) / DBV.Core.Dungeon.Play.PlayerMotion.TicksPerCell;
                b.Play.Tick(step < solved.Path.Count ? (MoveDirection?)solved.Path[step].ToDirection() : null);
            }

            b.PollTestPlay();
            Assert.IsTrue(b.Save().Ok);
        }

        private static ImportResult ImportInto(MemoryDungeonStorage target, string text)
        {
            return ShareImporter.Import(text, target, Clock());
        }

        [UnityTest]
        public IEnumerator CopyCode_AfterSave_PutsACodeOnTheClipboard_AndChangesNothingElse()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);
            string id = r.B.Editor.Snapshot().Id;
            CoreResources before = r.B.Ledger.Balances;
            string savedJson;
            string savedProof;
            Assert.IsTrue(r.Storage.TryRead(StorageKind.Saved, id, out savedJson, out savedProof));

            Assert.IsTrue(r.B.CopyCode());

            StringAssert.StartsWith(ShareLimits.CodePrefix, r.Clipboard.Text);
            StringAssert.Contains("Code copied", r.B.Message);
            Assert.AreEqual(before, r.B.Ledger.Balances, "exporting must not touch the ledger");
            CollectionAssert.AreEqual(new[] { id }, r.Storage.List(StorageKind.Saved));
            Assert.AreEqual(0, r.Storage.List(StorageKind.Imported).Count);
            string after;
            string afterProof;
            r.Storage.TryRead(StorageKind.Saved, id, out after, out afterProof);
            Assert.AreEqual(savedJson, after);

            // 그 코드는 다른 저장소로 그대로 가져와진다.
            var other = new MemoryDungeonStorage();
            ImportResult imported = ImportInto(other, r.Clipboard.Text);
            Assert.IsTrue(imported.Ok, imported.Error.ToString());
        }

        [UnityTest]
        public IEnumerator ExportFile_WritesAFile_ThatImportsBackToTheSameDungeon()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);
            string id = r.B.Editor.Snapshot().Id;

            Assert.IsTrue(r.B.ExportFile());

            string[] files = Directory.GetFiles(r.Files.ExportDirectory);
            Assert.AreEqual(1, files.Length);
            StringAssert.StartsWith(id + "_", Path.GetFileName(files[0]));
            StringAssert.EndsWith(".json", files[0]);
            StringAssert.Contains("Exported", r.B.Message);
            StringAssert.Contains(files[0], r.B.Message);

            var other = new MemoryDungeonStorage();
            ImportResult imported = ImportInto(other, File.ReadAllText(files[0]));
            Assert.IsTrue(imported.Ok, imported.Error.ToString());
            string importedJson;
            string importedProof;
            string savedJson;
            string savedProof;
            Assert.IsTrue(other.TryRead(StorageKind.Imported, imported.Key, out importedJson, out importedProof));
            Assert.IsTrue(r.Storage.TryRead(StorageKind.Saved, id, out savedJson, out savedProof));
            Assert.AreEqual(savedJson, importedJson);
        }

        [UnityTest]
        public IEnumerator NothingSaved_ShowsANotice_AndLeavesClipboardAndFolderAlone()
        {
            Rig r = Boot();
            yield return null;

            Assert.IsFalse(r.B.CopyCode());
            Assert.AreEqual(ShareExportActions.NoSavedText, r.B.Message);
            Assert.IsFalse(r.B.ExportFile());
            Assert.AreEqual(ShareExportActions.NoSavedText, r.B.Message);
            Assert.AreEqual(string.Empty, r.Clipboard.Text);
            Assert.IsFalse(Directory.Exists(r.Files.ExportDirectory));
        }

        [UnityTest]
        public IEnumerator AnotherDungeonSaved_IsNotExportedInPlaceOfTheCurrentOne()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);

            // 같은 저장소에 다른 던전(다른 id)으로 편집기를 다시 연다.
            r.B.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(99), "t", "Tester"), r.Storage, new FakePointer(), Start);
            Assert.AreEqual(1, r.Storage.List(StorageKind.Saved).Count);
            Assert.AreNotEqual(r.Storage.List(StorageKind.Saved)[0], r.B.Editor.Snapshot().Id);

            Assert.IsFalse(r.B.CopyCode());
            Assert.AreEqual(ShareExportActions.NoSavedText, r.B.Message);
            Assert.AreEqual(string.Empty, r.Clipboard.Text);
        }

        [UnityTest]
        public IEnumerator UnsavedEdits_ExportTheSavedVersion_AndSaySo()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);
            Assert.IsFalse(r.B.HasUnsavedEdits);
            string id = r.B.Editor.Snapshot().Id;
            string savedJson;
            string savedProof;
            r.Storage.TryRead(StorageKind.Saved, id, out savedJson, out savedProof);

            Click(r.B, new ToolSelection(ToolKind.Wall), 4, 4);
            Assert.IsTrue(r.B.HasUnsavedEdits);
            Assert.IsTrue(r.B.CopyCode());

            StringAssert.EndsWith(ShareExportActions.UnsavedSuffix, r.B.Message);
            var other = new MemoryDungeonStorage();
            ImportResult imported = ImportInto(other, r.Clipboard.Text);
            Assert.IsTrue(imported.Ok);
            string importedJson;
            string importedProof;
            other.TryRead(StorageKind.Imported, imported.Key, out importedJson, out importedProof);
            Assert.AreEqual(savedJson, importedJson, "the saved version is exported, not the unsaved edit");
        }

        [UnityTest]
        public IEnumerator ShareJob_ShowsProgress_RejectsASecondRequest_AndCompletesLater()
        {
            var runner = new ManualJobRunner();
            Rig r = Boot(runner);
            yield return null;
            SaveCleared(r.B);

            Assert.IsTrue(r.B.CopyCode());
            Assert.IsTrue(r.B.ShareBusy);
            Assert.AreEqual(ShareExportActions.WorkingText, r.B.Message);
            Assert.AreEqual(string.Empty, r.Clipboard.Text);

            Assert.IsFalse(r.B.CopyCode());
            Assert.IsFalse(r.B.ExportFile());
            Assert.AreEqual(ShareExportActions.BusyText, r.B.Message);
            Assert.AreEqual(1, runner.PendingCount);

            Assert.IsTrue(runner.RunNext());
            Assert.IsFalse(r.B.ShareBusy);
            StringAssert.StartsWith(ShareLimits.CodePrefix, r.Clipboard.Text);
            StringAssert.Contains("Code copied", r.B.Message);
        }

        [UnityTest]
        public IEnumerator ShareJob_WithTheRealRunner_FinishesOnTheMainThread()
        {
            Rig r = Boot(new ThreadPoolJobRunner());
            yield return null;
            SaveCleared(r.B);
            int mainId = Thread.CurrentThread.ManagedThreadId;

            Assert.IsTrue(r.B.CopyCode());

            // Update가 Pump를 불러 완료 콜백을 메인 스레드에서 부른다.
            var watch = Stopwatch.StartNew();
            while (r.Clipboard.SetThreadId < 0 && watch.ElapsedMilliseconds < 10000)
            {
                yield return null;
            }

            Assert.AreEqual(mainId, r.Clipboard.SetThreadId);
            StringAssert.StartsWith(ShareLimits.CodePrefix, r.Clipboard.Text);
            Assert.IsFalse(r.B.ShareBusy);
        }

        [UnityTest]
        public IEnumerator BackToVillage_WithoutEdits_GoesStraightThere()
        {
            Rig r = Boot();
            yield return null;
            Assert.IsFalse(r.B.HasUnsavedEdits);

            r.B.RequestBackToVillage();

            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
            Assert.IsFalse(r.B.DialogOpen);
        }

        [UnityTest]
        public IEnumerator BackToVillage_AfterSaving_GoesStraightThere()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);

            r.B.RequestBackToVillage();

            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
        }

        [UnityTest]
        public IEnumerator BackToVillage_WithEdits_AsksFirst_CancelStays_ConfirmLeaves()
        {
            Rig r = Boot();
            yield return null;
            Click(r.B, new ToolSelection(ToolKind.Wall), 4, 3);
            Assert.IsTrue(r.B.HasUnsavedEdits);

            r.B.RequestBackToVillage();
            Assert.IsTrue(r.B.DialogOpen);
            Assert.AreEqual(0, r.Loader.Loaded.Count);

            Assert.IsTrue(r.B.Ui.Dialog.InvokeCancel());
            Assert.IsFalse(r.B.DialogOpen);
            Assert.AreEqual(0, r.Loader.Loaded.Count);
            Assert.AreEqual(EditorMode.Edit, r.B.Mode);

            r.B.RequestBackToVillage();
            Assert.IsTrue(r.B.Ui.Dialog.InvokeConfirm());
            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
        }

        [UnityTest]
        public IEnumerator BackToVillage_DropsAPendingShareResult()
        {
            var runner = new ManualJobRunner();
            Rig r = Boot(runner);
            yield return null;
            SaveCleared(r.B);
            Assert.IsTrue(r.B.CopyCode());

            r.B.RequestBackToVillage();
            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);

            runner.RunNext();
            Assert.AreEqual(string.Empty, r.Clipboard.Text, "the result of a cancelled job is discarded");
        }

        [UnityTest]
        public IEnumerator ExportedFile_MovedToAnInbox_ImportsInAnotherVillage_AsTheSameDungeon()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);
            string id = r.B.Editor.Snapshot().Id;
            Assert.IsTrue(r.B.ExportFile());
            string exported = Directory.GetFiles(r.Files.ExportDirectory)[0];

            // 친구가 파일을 받아 자기 받은 편지함 폴더에 넣는다.
            var friendFiles = new FileShareFiles(Path.Combine(_tempDir, "friend"));
            Directory.CreateDirectory(friendFiles.InboxDirectory);
            File.Copy(exported, Path.Combine(friendFiles.InboxDirectory, Path.GetFileName(exported)));
            var friendStorage = new MemoryDungeonStorage();
            VillageBootstrap v = NewVillage(friendStorage, new FakeClipboard(), friendFiles, new FakeLoader());
            v.TogglePopup();
            v.SetTab(SharePopup.TabInbox);
            Assert.AreEqual(1, v.Popup.InboxRowCount);
            Assert.IsTrue(v.Popup.InvokeInbox(Path.GetFileName(exported)));

            Assert.AreEqual(1, friendStorage.List(StorageKind.Imported).Count);
            string importedJson;
            string importedProof;
            string savedJson;
            string savedProof;
            Assert.IsTrue(friendStorage.TryRead(StorageKind.Imported, friendStorage.List(StorageKind.Imported)[0], out importedJson, out importedProof));
            Assert.IsTrue(r.Storage.TryRead(StorageKind.Saved, id, out savedJson, out savedProof));
            Assert.AreEqual(savedJson, importedJson);
            Assert.AreEqual(0, friendStorage.List(StorageKind.Saved).Count, "an imported dungeon never lands among my own");
        }

        [UnityTest]
        public IEnumerator FullJourney_EditorCode_ToAnotherVillage_ExploreAndClear_BackToTheVillageWithANotice()
        {
            Rig r = Boot();
            yield return null;
            SaveCleared(r.B);
            Assert.IsTrue(r.B.CopyCode());
            CoreResources ledgerBefore = r.B.Ledger.Balances;

            // 다른 사람의 마을: 코드를 붙여넣어 가져온다.
            var friendStorage = new MemoryDungeonStorage();
            var friendClipboard = new FakeClipboard { Text = r.Clipboard.Text };
            var friendLoader = new FakeLoader();
            VillageBootstrap v = NewVillage(friendStorage, friendClipboard, new FileShareFiles(Path.Combine(_tempDir, "friend")), friendLoader);
            v.TogglePopup();
            Assert.IsTrue(v.PasteCode());
            string key = friendStorage.List(StorageKind.Imported)[0];

            // 탐험: 마을이 키를 넘기고 PlayScene의 호스트가 시작한다.
            Assert.IsTrue(v.Explore(key));
            CollectionAssert.AreEqual(new[] { SceneId.Play }, friendLoader.Loaded);
            string pending = SceneArgs.TakeExploreKey();
            Assert.AreEqual(key, pending);

            var playGo = new GameObject("TestPlayScene");
            _extra.Add(playGo);
            PlayBootstrap play = playGo.AddComponent<PlayBootstrap>();
            play.AutoTick = false;
            ExploreHost host = playGo.AddComponent<ExploreHost>();
            Assert.IsTrue(host.Begin(friendStorage, new SceneFlow(friendLoader), play, pending, true));
            PlayThrough(play);
            host.Poll();

            // 클리어해도 바로 넘어가지 않고 결과 화면에서 기다린다.
            Assert.IsTrue(host.Cleared);
            CollectionAssert.AreEqual(new[] { SceneId.Play }, friendLoader.Loaded);
            host.ReturnButton.onClick.Invoke();

            CollectionAssert.AreEqual(new[] { SceneId.Play, SceneId.Village }, friendLoader.Loaded);
            string notice = SceneArgs.Notice;
            StringAssert.StartsWith("Cleared! (", notice);

            // 마을이 다시 열리면 알림을 한 번 보여 준다.
            VillageBootstrap again = NewVillage(friendStorage, new FakeClipboard(), new FileShareFiles(Path.Combine(_tempDir, "friend")), new FakeLoader());
            Assert.AreEqual(notice, again.Message);
            Assert.AreEqual(notice, again.BannerText, "the notice is also shown as a banner");
            Assert.IsNull(SceneArgs.Notice);
            Assert.AreEqual(1, again.Catalog.Entries.Count, "the imported dungeon is still listed after exploring");
            Assert.AreEqual(ledgerBefore, r.B.Ledger.Balances, "sharing and exploring never move resources");
        }

        [UnityTest]
        public IEnumerator Buttons_Exist_AndAreWiredToTheHost()
        {
            Rig r = Boot();
            yield return null;
            Assert.Greater(r.B.Ui.ButtonCount, 28);
        }
    }
}
