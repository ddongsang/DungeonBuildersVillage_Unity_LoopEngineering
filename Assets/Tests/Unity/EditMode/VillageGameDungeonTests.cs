using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Economy;
using DBV.Core.Village;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/dungeon-operation.md §4: 마을이 저장한 던전을 운영하고 정산하고 저장한다.</summary>
    public class VillageGameDungeonTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly Resources OneRoomUpkeep = new Resources(0, 2, 0);
        private static readonly Resources OneRoomIncome = new Resources(0, 0, 2);

        private ManualClock _clock;
        private MemoryVillageStore _store;
        private MemoryDungeonStorage _dungeons;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock(T0);
            _store = new MemoryVillageStore();
            _dungeons = new MemoryDungeonStorage();
        }

        /// <summary>방 1개짜리 던전을 저장본에 넣는다.</summary>
        private void AddSaved(string key)
        {
            DungeonData data = DungeonEditor.NewDungeon(new SplitMixRandom(1), "t", "Tester").Snapshot();
            data.Id = key;
            Assert.IsTrue(_dungeons.TryWrite(StorageKind.Saved, key, DungeonWriter.Write(data), "{}"));
        }

        /// <summary>건물이 없고 잔액이 balances인 마을 파일.</summary>
        private void Seed(Resources balances)
        {
            var model = new VillageModel(new Ledger(_clock, balances), _clock, BuildTimeTable.Instant);
            _store.Text = VillageSave.Write(balances, model.Snapshot());
        }

        private VillageGame Load()
        {
            return VillageGame.Load(_store, _clock, _dungeons, buildTimes: BuildTimeTable.Instant);
        }

        private List<KeyValuePair<string, OperationSnapshot>> Saved()
        {
            Resources balances;
            VillageSnapshot snapshot;
            List<KeyValuePair<string, OperationSnapshot>> dungeons;
            Assert.AreEqual(VillageSaveError.None, VillageSave.TryRead(_store.Text, out balances, out snapshot, out dungeons));
            return dungeons;
        }

        [Test]
        public void SavedDungeonsWithoutState_StartNow_InKeyOrder_WithoutRetroactiveCharge()
        {
            Seed(new Resources(0, 100, 0));
            _clock.Advance(TimeSpan.FromHours(10));
            AddSaved("b");
            AddSaved("a");

            VillageGame game = Load();
            Assert.AreEqual(new Resources(0, 100, 0), game.Balances);
            CollectionAssert.AreEqual(new[] { "a", "b" }, game.Operations.Order);
            Assert.AreEqual(2, Saved().Count, "시작 시각이 남도록 바로 저장한다");
            Assert.AreEqual(_clock.UtcNow, Saved()[0].Value.LastSettleUtc);
        }

        [Test]
        public void Reload_SettlesElapsedHours_AndSaves()
        {
            Seed(new Resources(0, 100, 0));
            AddSaved("a");
            Load();
            _clock.Advance(TimeSpan.FromHours(3));

            VillageGame game = Load();
            Assert.AreEqual(new Resources(0, 100, 0) - OneRoomUpkeep * 3 + OneRoomIncome * 3, game.Balances);
            Assert.AreEqual(game.Balances, Load().Balances, "다시 읽어도 두 번 받지 않는다");
        }

        [Test]
        public void NothingDue_DoesNotWrite_OrCollect()
        {
            Seed(new Resources(0, 100, 0));
            AddSaved("a");
            VillageGame game = Load();
            int writes = _store.WriteCount;
            _clock.Advance(TimeSpan.FromMinutes(59));

            Assert.IsFalse(game.SettleDungeons());
            Assert.AreEqual(writes, _store.WriteCount);
            _clock.Advance(TimeSpan.FromMinutes(1));
            Assert.IsTrue(game.SettleDungeons());
            Assert.AreEqual(writes + 1, _store.WriteCount);
        }

        [Test]
        public void Settlement_PaysFromWalletOnly_AndLeavesProductionUncollected()
        {
            Seed(new Resources(30, 0, 0));
            AddSaved("a");
            VillageGame game = Load();
            Assert.IsTrue(game.TryLevelUp(BuildingType.Quarry));
            _clock.Advance(TimeSpan.FromHours(2));

            VillageGame reopened = Load();
            Assert.AreEqual(OperationState.Dormant, reopened.Operations.Get("a").State, "생산물이 있어도 지갑이 비면 휴면");
            Assert.AreEqual(0, reopened.Balances.Stone);
            Assert.AreEqual(EconomyTable.QuarryProductionPerHour[0] * 2, reopened.Pending().Stone);

            reopened.Collect();
            Assert.IsTrue(reopened.TryResumeDungeon("a"));
        }

        [Test]
        public void Collect_AddsProductionBeforeSettlingTheDueHour()
        {
            Seed(new Resources(30, 0, 0));
            AddSaved("a");
            VillageGame game = Load();
            Assert.IsTrue(game.TryLevelUp(BuildingType.Quarry));
            _clock.Advance(TimeSpan.FromHours(2));

            game.Collect();
            Assert.AreEqual(OperationState.Active, game.Operations.Get("a").State);
            Assert.AreEqual(EconomyTable.QuarryProductionPerHour[0] * 2 - OneRoomUpkeep.Stone * 2, game.Balances.Stone);
        }

        [Test]
        public void Shortage_GoesDormant_AndResumeSurvivesRestart()
        {
            Seed(new Resources(0, 3, 0));
            AddSaved("a");
            Load();
            _clock.Advance(TimeSpan.FromHours(5));

            VillageGame game = Load();
            Assert.AreEqual(new Resources(0, 1, 2), game.Balances);
            Assert.AreEqual(OperationState.Dormant, game.Operations.Get("a").State);
            Assert.IsTrue(Saved()[0].Value.Dormant);
            Assert.IsFalse(game.TryResumeDungeon("a"), "1시간분이 모자란다");
            Assert.IsFalse(game.TryResumeDungeon("none"));

            VillageGame again = Load();
            Assert.AreEqual(OperationState.Dormant, again.Operations.Get("a").State, "재시작해도 휴면");
            again.Ledger.Credit(OneRoomUpkeep, "test");
            Assert.IsTrue(again.TryResumeDungeon("a"));
            Assert.AreEqual(OperationState.Active, Load().Operations.Get("a").State);
            Assert.AreEqual(new Resources(0, 1, 2), Load().Balances);
        }

        [Test]
        public void RemovedDungeon_IsDroppedFromTheFile()
        {
            Seed(new Resources(0, 100, 0));
            AddSaved("a");
            AddSaved("b");
            Load();
            Assert.IsTrue(_dungeons.Delete(StorageKind.Saved, "a"));

            CollectionAssert.AreEqual(new[] { "b" }, Load().Operations.Order);
            Assert.AreEqual(1, Saved().Count);
        }

        [Test]
        public void UnreadableDungeon_KeepsItsState_AndCostsNothing()
        {
            Seed(new Resources(0, 100, 0));
            AddSaved("a");
            Load();
            Assert.IsTrue(_dungeons.TryWrite(StorageKind.Saved, "a", "{ broken", "{}"));
            _clock.Advance(TimeSpan.FromHours(3));

            VillageGame game = Load();
            Assert.AreEqual(new Resources(0, 100, 0), game.Balances);
            CollectionAssert.AreEqual(new[] { "a" }, game.Operations.Order);
        }

        [Test]
        public void LoadWithoutDungeonStorage_KeepsTheOperationState()
        {
            Seed(new Resources(30, 100, 0));
            AddSaved("a");
            Load();

            VillageGame game = VillageGame.Load(_store, _clock, buildTimes: BuildTimeTable.Instant);
            Assert.IsNull(game.Operations);
            Assert.IsTrue(game.TryLevelUp(BuildingType.Quarry));
            Assert.AreEqual("a", Saved()[0].Key);
        }

        [Test]
        public void ApplySavedDungeon_AddsNewAtTheEnd_AndKeepsDormantOnResave()
        {
            Seed(Resources.Zero);
            AddSaved("a");
            VillageGame game = Load();
            _clock.Advance(TimeSpan.FromHours(1));
            game.SettleDungeons();
            Assert.AreEqual(OperationState.Dormant, game.Operations.Get("a").State);

            AddSaved("b");
            game.ApplySavedDungeon("b");
            game.ApplySavedDungeon("a");

            CollectionAssert.AreEqual(new[] { "a", "b" }, game.Operations.Order);
            Assert.AreEqual(OperationState.Dormant, game.Operations.Get("a").State, "다시 저장해도 휴면은 풀리지 않는다");
        }
    }
}
