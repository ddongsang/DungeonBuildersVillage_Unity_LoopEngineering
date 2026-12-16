using System;
using System.IO;
using DBV.Core.Common;
using DBV.Core.Economy;
using DBV.Core.Village;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/village-economy.md §4.3, §4.4: 마을 읽기/쓰기 시점, 손상 파일 처리, 파일 저장소.</summary>
    public class VillageGameTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "dbv_village_store_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        [Test]
        public void NoFile_CreatesNewVillage_AndSavesAtOnce()
        {
            var store = new MemoryVillageStore();
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Created, game.Outcome);
            Assert.AreEqual(EconomyTable.StartBalances, game.Balances);
            Assert.AreEqual(1, store.WriteCount, "새 마을의 시작 시각이 다음 실행에도 이어지도록 바로 저장한다");
            Assert.IsFalse(game.LastSaveFailed);

            Resources b;
            VillageSnapshot s;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(store.Text, out b, out s));
            Assert.AreEqual(T0, s.LastCollectUtc);
        }

        [Test]
        public void Reload_KeepsLevelsBalancesAndProductionTime()
        {
            var store = new MemoryVillageStore();
            var clock = new ManualClock(T0);
            VillageGame first = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            Assert.IsTrue(first.TryLevelUp(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromHours(2));

            VillageGame second = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Loaded, second.Outcome);
            Assert.AreEqual(1, second.Model.Level(BuildingType.LumberYard));
            Assert.AreEqual(new Resources(30, 0, 0), second.Balances);
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour[0] * 2, second.Pending().Wood, "껐다 켠 동안의 생산도 쌓인다");
        }

        [Test]
        public void Collect_SavesOnlyWhenSomethingArrived()
        {
            var store = new MemoryVillageStore();
            var clock = new ManualClock(T0);
            VillageGame game = VillageGame.Load(store, clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(Resources.Zero, game.Collect());
            Assert.AreEqual(1, store.WriteCount);

            Assert.IsTrue(game.TryLevelUp(BuildingType.LumberYard));
            Assert.AreEqual(3, store.WriteCount, "건설 시작과 완료가 각각 한 번씩 저장한다");
            clock.Advance(TimeSpan.FromHours(1));
            Assert.AreEqual(EconomyTable.LumberYardProductionPerHour[0], game.Collect().Wood);
            Assert.AreEqual(4, store.WriteCount);
        }

        [Test]
        public void FailedLevelUp_DoesNotSave()
        {
            var store = new MemoryVillageStore();
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            Assert.IsTrue(game.TryLevelUp(BuildingType.Quarry)); // 50 - 30 = 20
            Assert.IsFalse(game.TryLevelUp(BuildingType.Quarry)); // 54 필요
            Assert.AreEqual(3, store.WriteCount, "새 마을 1번 + 첫 건설의 시작과 완료. 실패한 시도는 저장하지 않는다");
        }

        [Test]
        public void DamagedFile_IsMovedAside_AndANewVillageStarts()
        {
            var store = new MemoryVillageStore { Text = "{ not json" };
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Recovered, game.Outcome);
            Assert.AreEqual(VillageSaveError.Malformed, game.ReadError);
            Assert.AreEqual("{ not json", store.Aside, "원본은 덮어쓰지 않고 옮겨 둔다");
            Assert.AreEqual(FileVillageStore.AsideName(T0), game.AsideName);
            Assert.AreEqual(EconomyTable.StartBalances, game.Balances);
            Assert.IsNotNull(store.Text);
            Assert.AreNotEqual("{ not json", store.Text);
        }

        [Test]
        public void DamagedFile_ThatCannotBeMoved_IsNeverOverwritten()
        {
            var store = new MemoryVillageStore { Text = "[]", FailMoves = true };
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.SaveDisabled, game.Outcome);
            Assert.IsTrue(game.TryLevelUp(BuildingType.LumberYard), "이번 실행에서는 계속 놀 수 있다");
            Assert.IsTrue(game.LastSaveFailed);
            Assert.AreEqual("[]", store.Text);
            Assert.AreEqual(0, store.WriteCount);
        }

        [Test]
        public void UnreadableFile_IsNeverOverwritten()
        {
            var store = new MemoryVillageStore { Text = "keep me", FailReads = true };
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.SaveDisabled, game.Outcome);
            Assert.IsFalse(game.Save());
            Assert.AreEqual("keep me", store.Text);
            Assert.IsNull(store.Aside);
        }

        [Test]
        public void WriteFailure_IsReported()
        {
            var store = new MemoryVillageStore();
            VillageGame game = VillageGame.Load(store, new ManualClock(T0), buildTimes: BuildTimeTable.Instant);
            store.FailWrites = true;
            Assert.IsTrue(game.TryLevelUp(BuildingType.LumberYard));
            Assert.IsTrue(game.LastSaveFailed);
            store.FailWrites = false;
            Assert.IsTrue(game.Save());
            Assert.IsFalse(game.LastSaveFailed);
        }

        // ---- 파일 저장소 ----

        [Test]
        public void FileStore_MissingThenRoundTrip()
        {
            var store = new FileVillageStore(_root);
            string text;
            Assert.AreEqual(StoreRead.Missing, store.TryRead(out text));
            Assert.IsNull(text);

            Assert.IsTrue(store.TryWrite("first"));
            Assert.IsTrue(store.TryWrite("second"), "있는 파일을 교체한다");
            Assert.AreEqual(StoreRead.Ok, store.TryRead(out text));
            Assert.AreEqual("second", text);
            Assert.IsFalse(File.Exists(store.FilePath + ".tmp"));
        }

        [Test]
        public void FileStore_MoveAside_KeepsEveryDamagedFile()
        {
            var store = new FileVillageStore(_root);
            Assert.IsTrue(store.TryWrite("bad 1"));
            string first = store.MoveAside(T0);
            Assert.AreEqual("village.bad-20260101000000.json", first);
            Assert.IsTrue(store.TryWrite("bad 2"));
            string second = store.MoveAside(T0);
            Assert.AreEqual("village.bad-20260101000000-1.json", second);

            string text;
            Assert.AreEqual(StoreRead.Missing, store.TryRead(out text));
            Assert.AreEqual("bad 1", File.ReadAllText(Path.Combine(_root, first)));
            Assert.AreEqual("bad 2", File.ReadAllText(Path.Combine(_root, second)));
        }

        [Test]
        public void FileStore_GameRoundTrip()
        {
            var clock = new ManualClock(T0);
            VillageGame first = VillageGame.Load(new FileVillageStore(_root), clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Created, first.Outcome);
            Assert.IsTrue(first.TryLevelUp(BuildingType.Quarry));

            VillageGame second = VillageGame.Load(new FileVillageStore(_root), clock, buildTimes: BuildTimeTable.Instant);
            Assert.AreEqual(VillageLoadOutcome.Loaded, second.Outcome);
            Assert.AreEqual(1, second.Model.Level(BuildingType.Quarry));
            Assert.AreEqual(new Resources(20, 0, 0), second.Balances);
        }
    }
}
