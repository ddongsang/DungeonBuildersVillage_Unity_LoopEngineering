using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Economy;
using DBV.Core.Village;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/village-economy.md §4.6, §5 조건 7(에디터): 에디터가 마을 원장을 쓰고, 던전 저장 차감이 마을 파일과 마을 화면에 남는다.
    /// 시계는 ManualClock, 던전·마을 저장소는 메모리다. 문구는 영문으로 고정해서 확인한다.
    /// </summary>
    public class EditorVillageLedgerTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly CoreResources Seed = new CoreResources(1000, 1000, 0);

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

        private sealed class NoClipboard : IClipboard
        {
            public string GetText() { return string.Empty; }
            public void SetText(string text) { }
        }

        private sealed class NoLoader : ISceneLoader
        {
            public void Load(SceneId scene) { }
        }

        private readonly List<GameObject> _roots = new List<GameObject>();
        private string _tempDir;
        private UiLanguage _language;

        [SetUp]
        public void SetUp()
        {
            SceneArgs.Reset();
            _language = UiText.Current;
            UiText.Current = UiLanguage.En;
            _tempDir = Path.Combine(Path.GetTempPath(), "dbv_editor_village_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject root in _roots)
            {
                if (root != null)
                {
                    ViewObjects.Dispose(root);
                }
            }

            _roots.Clear();
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            UiText.Current = _language;
            UiLanguageSetting.Save(_language);
            SceneArgs.Reset();
        }

        /// <summary>벌목장 Lv1, 잔액 Seed인 마을 파일을 저장소에 넣는다.</summary>
        private static MemoryVillageStore SeededStore(IClock clock, CoreResources balances)
        {
            var ledger = new Ledger(clock, balances + new CoreResources(20, 0, 0));
            var model = new VillageModel(ledger, clock, BuildTimeTable.Instant);
            CoreResources ignored;
            Assert.IsTrue(model.TryStartBuild(BuildingType.LumberYard) && model.TryCompleteBuild(BuildingType.LumberYard, out ignored));
            Assert.AreEqual(balances, ledger.Balances);
            return new MemoryVillageStore { Text = VillageSave.Write(ledger.Balances, model.Snapshot()) };
        }

        private EditorBootstrap BootEditor(VillageGame village, MemoryDungeonStorage storage)
        {
            var root = new GameObject("TestEditorVillage");
            _roots.Add(root);
            EditorBootstrap b = root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            b.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester"), storage, new FakePointer(), village);
            return b;
        }

        private VillageBootstrap BootVillage(IClock clock, IVillageStore store, IDungeonStorage dungeons = null)
        {
            var root = new GameObject("TestVillageAfterEditor");
            _roots.Add(root);
            VillageBootstrap v = root.AddComponent<VillageBootstrap>();
            v.Initialize(dungeons ?? new MemoryDungeonStorage(), new NoClipboard(), new FileShareFiles(Path.Combine(_tempDir, "share")),
                new ImmediateJobRunner(), new NoLoader(), clock, store, BuildTimeTable.Instant);
            return v;
        }

        private static void Click(EditorBootstrap b, ToolSelection tool, int x, int y)
        {
            b.SelectTool(tool);
            Assert.IsTrue(b.ClickCell(x, y).Ok, "click " + tool.Kind + " " + tool.Entity + " at " + x + "," + y);
        }

        /// <summary>열쇠와 잠긴 문을 놓고 시험 플레이로 클리어해 증명을 얻는다(EditorBootstrapTests 시나리오 3과 같은 던전).</summary>
        private static IEnumerator ClearOnce(EditorBootstrap b)
        {
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.KeySmall), 3, 3);
            Click(b, new ToolSelection(ToolKind.Entity, EntityType.DoorLocked), 5, 3);
            SolveResult s = DungeonSolver.Solve(b.Editor.Snapshot(), new SolverOptions(), new ManualClock(T0));
            Assert.AreEqual(SolveStatus.Solvable, s.Status);
            Assert.IsTrue(b.BeginTestPlay(null));
            int total = s.Path.Count * PlayerMotion.TicksPerCell + 1;
            for (int t = 1; t <= total; t++)
            {
                int step = (t - 1) / PlayerMotion.TicksPerCell;
                b.Play.Tick(step < s.Path.Count ? (MoveDirection?)s.Path[step].ToDirection() : null);
            }

            b.PollTestPlay();
            yield return null;
            Assert.AreEqual(EditorMode.Edit, b.Mode);
            Assert.IsTrue(b.ProofIsValid);
        }

        [UnityTest]
        public IEnumerator LinkedEditor_ShowsVillageResources_InsteadOfSandbox()
        {
            var clock = new ManualClock(T0);
            VillageGame village = VillageGame.Load(SeededStore(clock, Seed), clock, buildTimes: BuildTimeTable.Instant);
            EditorBootstrap b = BootEditor(village, new MemoryDungeonStorage());
            yield return null;

            Assert.AreSame(village.Ledger, b.Ledger, "에디터는 마을 원장을 그대로 쓴다");
            Assert.AreSame(village, b.Village);
            StringAssert.Contains("Wood 1000    Stone 1000    Gold 0", b.StatusText);
            StringAssert.DoesNotContain("SANDBOX", b.StatusText);
        }

        [UnityTest]
        public IEnumerator Save_ChargesTheVillage_AndTheFileKeepsIt()
        {
            var clock = new ManualClock(T0);
            MemoryVillageStore store = SeededStore(clock, Seed);
            VillageGame village = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = BootEditor(village, storage);
            yield return null;
            yield return ClearOnce(b);

            int writes = store.WriteCount;
            SaveResult r = b.Save();
            Assert.IsTrue(r.Ok, r.Error.ToString());
            Assert.IsFalse(r.Quote.Charge.IsZero);
            CoreResources expected = Seed - r.Quote.Charge;
            Assert.AreEqual(expected, b.Ledger.Balances);
            Assert.AreEqual(writes + 1, store.WriteCount, "저장 성공 직후 마을 파일을 한 번 쓴다");
            StringAssert.Contains("Saved. Charged", b.Message);
            StringAssert.Contains("Wood " + expected.Wood, b.StatusText);

            clock.Advance(TimeSpan.FromMinutes(30));
            VillageGame reloaded = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Loaded, reloaded.Outcome);
            Assert.AreEqual(expected, reloaded.Balances);
            Assert.AreEqual(1, reloaded.Model.Level(BuildingType.LumberYard), "건물 레벨은 그대로");
            Assert.AreEqual(T0, reloaded.Model.Snapshot().LastCollectUtc, "에디터 저장은 마지막 수령 시각을 바꾸지 않는다(미수령 생산이 남는다)");
            Assert.IsFalse(reloaded.Pending().IsZero, "에디터에 있던 30분의 생산이 쌓여 있다");
        }

        [UnityTest]
        public IEnumerator SavedDungeon_IsOperated_GoesDormant_AndResumesAcrossRestarts()
        {
            var clock = new ManualClock(T0);
            // 건설비(Wood 55, Stone 35)를 내면 Stone 4가 남아 2시간만 버틴다.
            MemoryVillageStore store = SeededStore(clock, new CoreResources(100, 39, 0));
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = BootEditor(VillageGame.Load(store, clock, storage, buildTimes: BuildTimeTable.Instant), storage);
            yield return null;
            yield return ClearOnce(b);
            SaveResult r = b.Save();
            Assert.IsTrue(r.Ok, r.Error.ToString());
            string key = storage.List(StorageKind.Saved)[0];
            Assert.AreEqual(4, b.Ledger.Balances.Stone);

            clock.Advance(TimeSpan.FromHours(1));
            VillageBootstrap v = BootVillage(clock, store, storage);
            Assert.AreEqual(2, v.Game.Balances.Stone, "마을을 열면 유지비가 나간다");
            Assert.AreEqual(r.Quote.IncomePerHour.Gold, v.Game.Balances.Gold);

            // 마을 화면이 열려 있는 동안의 정산
            clock.Advance(TimeSpan.FromHours(3));
            v.SettleDungeons();
            Assert.AreEqual(OperationState.Dormant, v.Game.Operations.Get(key).State);
            Assert.AreEqual(0, v.Game.Balances.Stone);

            DBV.Core.Economy.Resources ignoredGain;
            Assert.IsTrue(v.Game.TryStartBuild(BuildingType.Quarry) && v.Game.CompleteBuild(BuildingType.Quarry, out ignoredGain));
            clock.Advance(TimeSpan.FromHours(1));
            v.Collect();
            Assert.IsTrue(v.Game.TryResumeDungeon(key));

            VillageGame reloaded = VillageGame.Load(store, clock, storage, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(OperationState.Active, reloaded.Operations.Get(key).State);
            Assert.AreEqual(v.Game.Balances, reloaded.Balances);
        }

        [UnityTest]
        public IEnumerator MyDungeonsPopup_ShowsState_BlocksDormantExplore_AndResumes()
        {
            var clock = new ManualClock(T0);
            MemoryVillageStore store = SeededStore(clock, new CoreResources(100, 39, 0));
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = BootEditor(VillageGame.Load(store, clock, storage, buildTimes: BuildTimeTable.Instant), storage);
            yield return null;
            yield return ClearOnce(b);
            Assert.IsTrue(b.Save().Ok);
            string key = storage.List(StorageKind.Saved)[0];
            // 같은 던전을 하나 더 두어 순서 버튼을 확인한다.
            string json;
            string proof;
            Assert.IsTrue(storage.TryRead(StorageKind.Saved, key, out json, out proof));
            Assert.IsTrue(storage.TryWrite(StorageKind.Saved, "zz", json, proof));

            VillageBootstrap v = BootVillage(clock, store, storage);
            v.ToggleMyDungeons();
            Assert.IsTrue(v.MineOpen);
            CollectionAssert.AreEqual(new[] { key, "zz" }, v.MinePopup.RowKeys);
            Assert.IsFalse(v.MinePopup.InvokeUp(key), "맨 위는 올릴 수 없다");
            Assert.IsTrue(v.MinePopup.InvokeDown(key));
            CollectionAssert.AreEqual(new[] { "zz", key }, v.MinePopup.RowKeys);
            Assert.IsTrue(v.MinePopup.InvokeUp(key));

            // Stone 4는 두 던전의 1시간분뿐이다.
            clock.Advance(TimeSpan.FromHours(3));
            v.SettleDungeons();
            Assert.AreEqual(2, v.Game.DormantCount());
            StringAssert.Contains("2", v.BannerText);
            StringAssert.Contains("Dormant", v.MinePopup.RowText(key));
            Assert.IsFalse(v.MinePopup.InvokeExplore(key), "휴면 던전은 탐험 버튼이 꺼진다");
            Assert.IsFalse(v.ExploreMine(key));
            Assert.IsNull(SceneArgs.PendingExploreKey);
            Assert.IsFalse(v.ResumeDungeon(key), "Stone이 없다");

            v.Game.Ledger.Credit(new CoreResources(0, 2, 0), "test");
            Assert.IsTrue(v.MinePopup.InvokeResume(key));
            Assert.AreEqual(1, v.Game.DormantCount());
            Assert.IsTrue(v.MinePopup.InvokeExplore(key));
            Assert.AreEqual(StorageKind.Saved, SceneArgs.PendingExploreKind);
            Assert.AreEqual(key, SceneArgs.TakeExploreKey());

            var playGo = new GameObject("TestPlayMine");
            _roots.Add(playGo);
            PlayBootstrap play = playGo.AddComponent<PlayBootstrap>();
            play.AutoTick = false;
            ExploreHost host = playGo.AddComponent<ExploreHost>();
            Assert.IsTrue(host.Begin(storage, new SceneFlow(new NoLoader()), play, key, false, StorageKind.Saved));
        }

        [UnityTest]
        public IEnumerator NotEnoughResources_RejectsSave_AndLeavesTheVillageFileAlone()
        {
            var clock = new ManualClock(T0);
            MemoryVillageStore store = SeededStore(clock, CoreResources.Zero);
            VillageGame village = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = BootEditor(village, storage);
            yield return null;
            yield return ClearOnce(b);

            string before = store.Text;
            int writes = store.WriteCount;
            SaveResult r = b.Save();
            Assert.IsFalse(r.Ok);
            Assert.AreEqual(CoreResources.Zero, b.Ledger.Balances);
            Assert.AreEqual(writes, store.WriteCount);
            Assert.AreEqual(before, store.Text);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
        }

        [UnityTest]
        public IEnumerator VillageWriteFailure_KeepsTheDungeon_AndWarns()
        {
            var clock = new ManualClock(T0);
            MemoryVillageStore store = SeededStore(clock, Seed);
            VillageGame village = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            var storage = new MemoryDungeonStorage();
            EditorBootstrap b = BootEditor(village, storage);
            yield return null;
            yield return ClearOnce(b);

            store.FailWrites = true;
            SaveResult r = b.Save();
            Assert.IsTrue(r.Ok, r.Error.ToString());
            Assert.AreEqual(1, storage.List(StorageKind.Saved).Count, "던전 저장은 되돌리지 않는다");
            StringAssert.Contains("the village could not be saved", b.Message);
            Assert.IsTrue(village.LastSaveFailed);
        }

        [UnityTest]
        public IEnumerator UnreadableVillageFile_WarnsThatProgressIsNotSaved()
        {
            var clock = new ManualClock(T0);
            var store = new MemoryVillageStore { Text = "{}", FailReads = true };
            VillageGame village = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.SaveDisabled, village.Outcome);
            EditorBootstrap b = BootEditor(village, new MemoryDungeonStorage());
            yield return null;

            StringAssert.Contains("Progress will not be saved", b.Message);
        }

        [UnityTest]
        public IEnumerator EditorCharge_ShowsInTheVillageHud_OnReturn()
        {
            var clock = new ManualClock(T0);
            MemoryVillageStore store = SeededStore(clock, Seed);
            EditorBootstrap b = BootEditor(VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant), new MemoryDungeonStorage());
            yield return null;
            yield return ClearOnce(b);
            SaveResult r = b.Save();
            Assert.IsTrue(r.Ok, r.Error.ToString());
            CoreResources expected = Seed - r.Quote.Charge;

            // 씬을 옮기면 마을은 파일에서 다시 읽는다(§4.4).
            VillageBootstrap v = BootVillage(clock, store);
            Assert.AreEqual(VillageLoadOutcome.Loaded, v.Game.Outcome);
            Assert.AreEqual(expected, v.Game.Balances);
            StringAssert.Contains("Wood " + expected.Wood + "    Stone " + expected.Stone, v.Hud.ResourceText);
        }
    }
}
