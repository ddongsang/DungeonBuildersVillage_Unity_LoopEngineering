using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m6-2-share-ui.md §4.3, §4.6 (3단계): 마을 씬의 가져온 던전 팝업. 클립보드, 공유 폴더, 씬 로더는 가짜이고 저장소는 메모리다.
    /// </summary>
    public class VillageUiTests
    {
        private GameObject _root;
        private string _tempDir;

        private sealed class FakeClipboard : IClipboard
        {
            public string Text = string.Empty;

            public string GetText()
            {
                return Text;
            }

            public void SetText(string text)
            {
                Text = text;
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
            public VillageBootstrap V;
            public MemoryDungeonStorage Storage;
            public FakeClipboard Clipboard;
            public FileShareFiles Files;
            public FakeLoader Loader;
        }

        [SetUp]
        public void SetUp()
        {
            SceneArgs.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }

            if (_tempDir != null && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            SceneArgs.Reset();
        }

        private Rig Boot(IJobRunner runner = null)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "dbv_village_" + System.Guid.NewGuid().ToString("N"));
            var rig = new Rig
            {
                Storage = new MemoryDungeonStorage(),
                Clipboard = new FakeClipboard(),
                Files = new FileShareFiles(Path.Combine(_tempDir, "share")),
                Loader = new FakeLoader()
            };
            _root = new GameObject("TestVillage");
            rig.V = _root.AddComponent<VillageBootstrap>();
            rig.V.Initialize(rig.Storage, rig.Clipboard, rig.Files, runner ?? new ImmediateJobRunner(), rig.Loader, Clock());
            return rig;
        }

        private static IClock Clock()
        {
            return new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc));
        }

        /// <summary>풀 수 있는 던전을 저장하고 내보내서 공유 코드를 만든다(원본 저장소는 따로 둔다).</summary>
        private static string MakeCode(string name, ulong seed)
        {
            DungeonData d = DungeonEditor.NewDungeon(new SplitMixRandom(seed), "t", "Tester").Snapshot();
            d.Name = name;
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), Clock());
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);
            var source = new MemoryDungeonStorage();
            Assert.IsTrue(source.TryWrite(StorageKind.Saved, "src", DungeonWriter.Write(d), ClearProofJson.Write(ClearProof.FromMoves(solved.Path))));
            ExportResult exported = ShareExporter.Export(source, "src", Clock());
            Assert.IsTrue(exported.Ok, exported.Error.ToString());
            return exported.Code;
        }

        private static string OnlyKey(MemoryDungeonStorage s)
        {
            Assert.AreEqual(1, s.List(StorageKind.Imported).Count);
            return s.List(StorageKind.Imported)[0];
        }

        [UnityTest]
        public IEnumerator Boot_ShowsTheVillage_WithTheImportedPopupClosed()
        {
            Rig r = Boot();
            yield return null;
            Assert.IsNotNull(r.V.transform.Find("VillageCanvas"));
            Assert.IsFalse(r.V.PopupOpen);
            Assert.IsFalse(r.V.Popup.IsVisible);
            Assert.AreEqual(0, r.Loader.Loaded.Count);
        }

        [UnityTest]
        public IEnumerator BuildDungeon_LoadsTheEditor()
        {
            Rig r = Boot();
            yield return null;
            r.V.BuildDungeon();
            CollectionAssert.AreEqual(new[] { SceneId.Editor }, r.Loader.Loaded);
        }

        [UnityTest]
        public IEnumerator Notice_FromTheLastScene_IsShownOnce()
        {
            SceneArgs.SetNotice("Cleared! (3 moves)");
            Rig r = Boot();
            yield return null;
            Assert.AreEqual("Cleared! (3 moves)", r.V.Message);
            StringAssert.Contains("Cleared!", r.V.StatusText);
            Assert.IsNull(SceneArgs.Notice);
        }

        [UnityTest]
        public IEnumerator Popup_TogglesAndListsNothingAtFirst()
        {
            Rig r = Boot();
            yield return null;
            r.V.TogglePopup();
            Assert.IsTrue(r.V.Popup.IsVisible);
            Assert.AreEqual(0, r.V.Popup.ImportedRowCount);
            Assert.IsTrue(r.V.Popup.EmptyNoticeVisible);
            StringAssert.Contains("Nothing imported yet", r.V.Popup.EmptyNoticeText);
            r.V.TogglePopup();
            Assert.IsFalse(r.V.Popup.IsVisible);
        }

        [UnityTest]
        public IEnumerator ToggleLanguage_SwitchesTextAndFont_AndKeepsMessagesInTheNewLanguage()
        {
            UiLanguage original = UiText.Current;
            try
            {
                UiText.Current = UiLanguage.En;
                Rig r = Boot();
                yield return null;
                r.V.TogglePopup();
                StringAssert.Contains("Nothing imported yet", r.V.Popup.EmptyNoticeText);

                r.V.ToggleLanguage();
                Assert.AreEqual(UiLanguage.Ko, UiText.Current);
                StringAssert.Contains("가져온 던전이 없습니다", r.V.Popup.EmptyNoticeText);

                r.V.ToggleLanguage();
                Assert.AreEqual(UiLanguage.En, UiText.Current);
                StringAssert.Contains("Nothing imported yet", r.V.Popup.EmptyNoticeText);
            }
            finally
            {
                UiText.Current = original;
                UiLanguageSetting.Save(original);
            }
        }

        [UnityTest]
        public IEnumerator PasteCode_ImportsTheDungeon_AndListsIt()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();

            Assert.IsTrue(r.V.Popup.InvokePaste());

            Assert.AreEqual(1, r.V.Catalog.Entries.Count);
            Assert.AreEqual("Alpha", r.V.Catalog.Entries[0].DisplayName);
            Assert.AreEqual(1, r.V.Popup.ImportedRowCount);
            StringAssert.StartsWith("Imported: Alpha", r.V.Message);
            Assert.AreEqual(1, r.Storage.List(StorageKind.Imported).Count);
            Assert.AreEqual(0, r.Storage.List(StorageKind.Saved).Count);
            Assert.AreEqual(0, r.Storage.List(StorageKind.Draft).Count);
        }

        [UnityTest]
        public IEnumerator PasteTheSameCodeTwice_KeepsOneEntry_AndSaysSo()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            Assert.IsTrue(r.V.PasteCode());
            Assert.IsTrue(r.V.PasteCode());

            Assert.AreEqual(1, r.Storage.List(StorageKind.Imported).Count);
            StringAssert.EndsWith(ShareImportActions.AlreadySuffix, r.V.Message);
        }

        [UnityTest]
        public IEnumerator TwoDifferentDungeons_AreTwoEntries()
        {
            Rig r = Boot();
            yield return null;
            r.V.TogglePopup();
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.PasteCode();
            r.Clipboard.Text = MakeCode("Alpha", 8);
            r.V.PasteCode();

            Assert.AreEqual(2, r.V.Catalog.Entries.Count);
            Assert.AreNotEqual(r.V.Catalog.Entries[0].ShortHash, r.V.Catalog.Entries[1].ShortHash);
        }

        [UnityTest]
        public IEnumerator BadClipboards_AreRefused_WithAMessage_AndNoChange()
        {
            Rig r = Boot();
            yield return null;
            r.V.TogglePopup();
            string good = MakeCode("Alpha", 7);
            char[] broken = good.ToCharArray();
            broken[broken.Length / 2] = broken[broken.Length / 2] == 'A' ? 'B' : 'A';

            var cases = new[]
            {
                new[] { string.Empty, ShareImportActions.EmptyClipboardText },
                new[] { "   ", ShareImportActions.EmptyClipboardText },
                new[] { "hello world", ShareMessages.Describe(ShareError.UnknownFormat) },
                new[] { "DBV1:!!!", ShareMessages.Describe(ShareError.BadEncoding) },
                new[] { new string(broken), null }
            };
            foreach (string[] c in cases)
            {
                r.Clipboard.Text = c[0];
                r.V.PasteCode();
                if (c[1] != null)
                {
                    Assert.AreEqual(c[1], r.V.Message, c[0]);
                }

                Assert.AreEqual(0, r.Storage.List(StorageKind.Imported).Count, "nothing is stored for: " + c[0]);
                Assert.AreEqual(0, r.V.Catalog.Entries.Count);
            }

            Assert.IsFalse(r.V.Message.StartsWith("Imported"));
        }

        [UnityTest]
        public IEnumerator Inbox_ListsFiles_AndImportsOne()
        {
            Rig r = Boot();
            yield return null;
            Directory.CreateDirectory(r.Files.InboxDirectory);
            File.WriteAllText(Path.Combine(r.Files.InboxDirectory, "friend.json"), MakeCode("Beta", 7));
            r.V.TogglePopup();
            r.V.SetTab(SharePopup.TabInbox);

            Assert.AreEqual(1, r.V.Popup.InboxRowCount);
            Assert.IsTrue(r.V.Popup.InvokeInbox("friend.json"));

            Assert.AreEqual(1, r.Storage.List(StorageKind.Imported).Count);
            StringAssert.StartsWith("Imported: Beta", r.V.Message);
        }

        [UnityTest]
        public IEnumerator Inbox_Empty_ShowsTheFolder()
        {
            Rig r = Boot();
            yield return null;
            r.V.TogglePopup();
            r.V.SetTab(SharePopup.TabInbox);
            Assert.IsTrue(r.V.Popup.EmptyNoticeVisible);
            StringAssert.Contains(r.Files.InboxDirectory, r.V.Popup.EmptyNoticeText);
        }

        [UnityTest]
        public IEnumerator Inbox_OversizedFile_IsRefused_WithoutReadingIt()
        {
            Rig r = Boot();
            yield return null;
            Directory.CreateDirectory(r.Files.InboxDirectory);
            string path = Path.Combine(r.Files.InboxDirectory, "huge.json");
            using (var fs = new FileStream(path, FileMode.Create))
            {
                fs.SetLength(FileShareFiles.MaxReadBytes + 1);
            }

            r.V.TogglePopup();
            r.V.SetTab(SharePopup.TabInbox);
            r.V.Popup.InvokeInbox("huge.json");

            Assert.AreEqual(ShareMessages.Describe(ShareError.TooLarge), r.V.Message);
            Assert.AreEqual(0, r.Storage.List(StorageKind.Imported).Count);
        }

        [UnityTest]
        public IEnumerator NamesWithTrickCharacters_AreShownCleaned()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Evil‮   Name", 7);
            r.V.TogglePopup();
            r.V.PasteCode();
            Assert.AreEqual("Evil Name", r.V.Catalog.Entries[0].DisplayName);
            StringAssert.StartsWith("Imported: Evil Name", r.V.Message);
        }

        [UnityTest]
        public IEnumerator Explore_GoesToThePlayScene_WithTheKey()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            r.V.PasteCode();
            string key = OnlyKey(r.Storage);

            Assert.IsTrue(r.V.Popup.InvokeExplore(key));

            CollectionAssert.AreEqual(new[] { SceneId.Play }, r.Loader.Loaded);
            Assert.AreEqual(key, SceneArgs.PendingExploreKey);
        }

        [UnityTest]
        public IEnumerator Explore_UnknownKey_DoesNotMove()
        {
            Rig r = Boot();
            yield return null;
            Assert.IsFalse(r.V.Explore("iunknown00000"));
            Assert.IsFalse(r.V.Explore("../evil"));
            Assert.AreEqual(0, r.Loader.Loaded.Count);
            Assert.IsNull(SceneArgs.PendingExploreKey);
            Assert.AreEqual(ShareImportActions.DamagedText, r.V.Message);
        }

        [UnityTest]
        public IEnumerator Explore_AfterTheFileWasDamaged_DoesNotMove_AndRefreshesTheList()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            r.V.PasteCode();
            string key = OnlyKey(r.Storage);
            Assert.IsTrue(r.Storage.TryWrite(StorageKind.Imported, key, "{ broken", "{}"));

            Assert.IsFalse(r.V.Explore(key));

            Assert.AreEqual(0, r.Loader.Loaded.Count);
            Assert.AreEqual(ShareImportActions.DamagedText, r.V.Message);
            Assert.AreEqual(0, r.V.Catalog.Entries.Count);
        }

        [UnityTest]
        public IEnumerator Delete_AsksFirst_CancelKeeps_ConfirmRemoves()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            r.V.PasteCode();
            string key = OnlyKey(r.Storage);

            Assert.IsTrue(r.V.Popup.InvokeDelete(key));
            Assert.IsTrue(r.V.DialogOpen);
            Assert.AreEqual(1, r.Storage.List(StorageKind.Imported).Count);

            Assert.IsTrue(r.V.Dialog.InvokeCancel());
            Assert.IsFalse(r.V.DialogOpen);
            Assert.AreEqual(1, r.Storage.List(StorageKind.Imported).Count);

            r.V.Popup.InvokeDelete(key);
            Assert.IsTrue(r.V.Dialog.InvokeConfirm());
            Assert.AreEqual(0, r.Storage.List(StorageKind.Imported).Count);
            Assert.AreEqual(0, r.V.Catalog.Entries.Count);
            Assert.AreEqual(ShareImportActions.DeletedText, r.V.Message);
        }

        [UnityTest]
        public IEnumerator Escape_ClosesTheDialogFirst_ThenThePopup()
        {
            Rig r = Boot();
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            r.V.PasteCode();
            r.V.Popup.InvokeDelete(OnlyKey(r.Storage));
            Assert.IsTrue(r.V.DialogOpen);

            r.V.HandleEscape();
            Assert.IsFalse(r.V.DialogOpen);
            Assert.IsTrue(r.V.PopupOpen);

            r.V.HandleEscape();
            Assert.IsFalse(r.V.PopupOpen);
            Assert.IsFalse(r.V.Popup.IsVisible);
        }

        [UnityTest]
        public IEnumerator FullList_RefusesNewImports_AndChangesNothing()
        {
            Rig r = Boot();
            yield return null;
            for (int i = 0; i < ImportedCatalog.MaxImported; i++)
            {
                Assert.IsTrue(r.Storage.TryWrite(StorageKind.Imported, "k" + i.ToString("D3"), "x", "{}"));
            }

            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            Assert.IsFalse(r.V.PasteCode());

            Assert.AreEqual(ShareImportActions.FullText, r.V.Message);
            Assert.AreEqual(ImportedCatalog.MaxImported, r.Storage.List(StorageKind.Imported).Count);
        }

        [UnityTest]
        public IEnumerator ImportJob_ShowsProgress_BlocksOtherActions_AndFinishesLater()
        {
            var runner = new ManualJobRunner();
            Rig r = Boot(runner);
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();

            Assert.IsTrue(r.V.PasteCode());
            Assert.IsTrue(r.V.Busy);
            Assert.AreEqual(ShareImportActions.WorkingText, r.V.Message);
            Assert.IsFalse(r.V.Popup.PasteInteractable);
            Assert.IsFalse(r.V.Popup.InvokePaste());
            Assert.IsFalse(r.V.PasteCode());
            Assert.AreEqual(ShareImportActions.BusyText, r.V.Message);
            Assert.AreEqual(0, r.Storage.List(StorageKind.Imported).Count, "nothing is written before the worker finishes");

            Assert.IsTrue(runner.RunNext());
            Assert.IsFalse(r.V.Busy);
            Assert.IsTrue(r.V.Popup.PasteInteractable);
            Assert.AreEqual(1, r.V.Catalog.Entries.Count);
            StringAssert.StartsWith("Imported: Alpha", r.V.Message);
        }

        [UnityTest]
        public IEnumerator LeavingWhileImporting_DropsTheResult()
        {
            var runner = new ManualJobRunner();
            Rig r = Boot(runner);
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            r.V.PasteCode();

            r.V.BuildDungeon();
            CollectionAssert.AreEqual(new[] { SceneId.Editor }, r.Loader.Loaded);

            runner.RunNext();
            Assert.AreEqual(ShareImportActions.WorkingText, r.V.Message, "the cancelled job reports nothing");
            Assert.IsFalse(r.V.Busy);
        }

        [UnityTest]
        public IEnumerator ImportJob_WithTheRealRunner_FinishesThroughUpdate()
        {
            Rig r = Boot(new ThreadPoolJobRunner());
            yield return null;
            r.Clipboard.Text = MakeCode("Alpha", 7);
            r.V.TogglePopup();
            Assert.IsTrue(r.V.PasteCode());

            var watch = Stopwatch.StartNew();
            while (r.V.Catalog.Entries.Count == 0 && watch.ElapsedMilliseconds < 10000)
            {
                yield return null;
            }

            Assert.AreEqual(1, r.V.Catalog.Entries.Count);
            Assert.IsFalse(r.V.Busy);
            StringAssert.StartsWith("Imported: Alpha", r.V.Message);
        }
    }
}
