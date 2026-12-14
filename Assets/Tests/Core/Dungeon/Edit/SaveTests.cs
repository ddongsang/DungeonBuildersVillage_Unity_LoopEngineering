using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Economy;
using DBV.Core.Tests.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-editor.md §4.4, §5 조건 8~10: 예산, 저장 게이트, 보존 법칙, 저장소.</summary>
    public class SaveTests
    {
        private static readonly Resources Rich = new Resources(1000, 1000, 0);

        private static Ledger NewLedger(Resources initial)
        {
            return new Ledger(EditUtil.Clock(), initial);
        }

        private static ClearProof ProofFor(DungeonEditor e)
        {
            SolveResult s = e.Solve(new SolverOptions(), EditUtil.Clock());
            Assert.AreEqual(SolveStatus.Solvable, s.Status);
            return ClearProof.FromMoves(s.Path);
        }

        /// <summary>모든 경로에서 성립해야 하는 보존 법칙: 거래 합계 = 잔액 변화.</summary>
        private static void AssertConserved(Ledger l)
        {
            Resources sum = Resources.Zero;
            foreach (LedgerTransaction t in l.Transactions)
            {
                sum = sum + t.SignedDelta;
            }

            Assert.AreEqual(l.Balances - l.InitialBalances, sum);
        }

        private static SaveResult Save(DungeonEditor e, ClearProof proof, Ledger l, IDungeonStorage s)
        {
            return DungeonSaver.SaveCleared(e.Snapshot(), proof, l, s, EditUtil.Clock());
        }

        // ---- 던전 개수 한도 (docs/specs/_archive/dungeon-operation.md §2) ----

        [Test]
        public void Save_RejectsANewDungeonOverTheLimit_WithoutCharging_ButAllowsResave()
        {
            Ledger ledger = NewLedger(Rich);
            var storage = new MemoryDungeonStorage();
            DungeonData data = EditUtil.New().Snapshot();
            ClearProof proof = ProofFor(EditUtil.New());
            for (int i = 0; i < EconomyTable.MaxDungeons; i++)
            {
                data.Id = "d" + i;
                Assert.IsTrue(DungeonSaver.SaveCleared(data, proof, ledger, storage, EditUtil.Clock()).Ok);
            }

            Resources before = ledger.Balances;
            data.Id = "extra";
            SaveResult r = DungeonSaver.SaveCleared(data, proof, ledger, storage, EditUtil.Clock());
            Assert.AreEqual(SaveError.TooManyDungeons, r.Error);
            Assert.AreEqual(before, ledger.Balances);
            Assert.AreEqual(EconomyTable.MaxDungeons, storage.List(StorageKind.Saved).Count);

            data.Id = "d0";
            Assert.IsTrue(DungeonSaver.SaveCleared(data, proof, ledger, storage, EditUtil.Clock()).Ok);
            AssertConserved(ledger);
        }

        // ---- 예산 ----

        [Test]
        public void Quote_NewDungeon_ChargesTheWholeBuildCost()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            BudgetQuote q = DungeonBudget.Quote(e.Snapshot(), null);
            Resources expected = DungeonCosts.Calculate(e.Snapshot()).Build;
            Assert.AreEqual(expected, q.Total);
            Assert.AreEqual(Resources.Zero, q.Paid);
            Assert.AreEqual(expected, q.Charge);
            Assert.AreEqual(DungeonCosts.Calculate(e.Snapshot()).UpkeepPerHour, q.UpkeepPerHour);
            Assert.AreEqual(DungeonCosts.Calculate(e.Snapshot()).IncomePerHour, q.IncomePerHour);
            Assert.Greater(q.Charge.Wood, 0);
        }

        [Test]
        public void Quote_FirstDungeon_TotalMatchesDungeonCosts()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            Assert.AreEqual(DungeonCosts.Calculate(d).Build, DungeonBudget.Quote(d, null).Total);
        }

        [Test]
        public void Quote_ChargesOnlyTheIncrease()
        {
            DungeonEditor e = EditUtil.New();
            DungeonData saved = e.Snapshot();
            Resources keyCost = Resources.Zero;
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            BudgetQuote q = DungeonBudget.Quote(e.Snapshot(), saved);
            keyCost = DungeonCosts.Calculate(e.Snapshot()).Build - DungeonCosts.Calculate(saved).Build;
            Assert.AreEqual(keyCost, q.Charge);
            Assert.AreEqual(DungeonCosts.Calculate(saved).Build, q.Paid);
        }

        [Test]
        public void Quote_SameDungeon_ChargesNothing()
        {
            DungeonEditor e = EditUtil.New();
            Assert.IsTrue(DungeonBudget.Quote(e.Snapshot(), e.Snapshot()).Charge.IsZero);
        }

        [Test]
        public void Quote_NoRefundWhenSmaller()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.Boss, 3, 3);
            DungeonData saved = e.Snapshot();
            e.RemoveEntity("e1");
            BudgetQuote q = DungeonBudget.Quote(e.Snapshot(), saved);
            Assert.IsTrue(q.Charge.IsZero);
            Assert.IsFalse(q.Charge.HasNegative);
        }

        [Test]
        public void Quote_IsPerResource()
        {
            // 저장본: Stone이 더 큰 던전(보스). 새 것: Wood가 더 큰 던전(열쇠 여러 개). Stone은 청구하지 않고 Wood만 청구한다.
            DungeonEditor a = EditUtil.New();
            a.PlaceEntity("r1", EntityType.Boss, 3, 3);
            DungeonEditor b = EditUtil.New();
            for (int x = 2; x < 9; x++)
            {
                b.PlaceEntity("r1", EntityType.KeySmall, x, 3);
            }

            Resources ca = DungeonCosts.Calculate(a.Snapshot()).Build;
            Resources cb = DungeonCosts.Calculate(b.Snapshot()).Build;
            Assert.Greater(ca.Stone, cb.Stone);
            Assert.Greater(cb.Wood, ca.Wood);
            BudgetQuote q = DungeonBudget.Quote(b.Snapshot(), a.Snapshot());
            Assert.AreEqual(new Resources(cb.Wood - ca.Wood, 0, 0), q.Charge);
        }

        [Test]
        public void Quote_Covers()
        {
            DungeonEditor e = EditUtil.New();
            BudgetQuote q = DungeonBudget.Quote(e.Snapshot(), null);
            Assert.IsTrue(q.Covers(NewLedger(Rich)));
            Assert.IsFalse(q.Covers(NewLedger(new Resources(1, 1, 0))));
        }

        // ---- 저장 게이트 ----

        [Test]
        public void Save_Success_ChargesStoresAndDeletesDraft()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            var storage = new MemoryDungeonStorage();
            Assert.AreEqual(DraftError.None, DungeonDrafts.Save(e.Snapshot(), storage));
            Ledger ledger = NewLedger(Rich);
            SaveResult r = Save(e, ProofFor(e), ledger, storage);
            Assert.IsTrue(r.Ok, r.Error.ToString());
            Assert.AreEqual(Rich - r.Quote.Charge, ledger.Balances);
            Assert.AreEqual(1, ledger.Transactions.Count);
            string id = e.Snapshot().Id;
            CollectionAssert.AreEqual(new[] { id }, storage.List(StorageKind.Saved));
            Assert.AreEqual(0, storage.List(StorageKind.Draft).Count);
            AssertConserved(ledger);

            OpenSavedResult opened = DungeonDrafts.OpenSaved(storage, id);
            Assert.AreEqual(DraftError.None, opened.Error);
            Assert.AreEqual(ProofState.Valid, opened.ProofState);
            Assert.AreEqual(EditUtil.Json(e), EditUtil.Json(opened.Editor));
        }

        [Test]
        public void Save_InvalidId_IsRejectedFirst_WithNoSideEffects()
        {
            DungeonEditor e = EditUtil.New();
            DungeonData d = e.Snapshot();
            d.Id = "../evil";
            var storage = new MemoryDungeonStorage();
            Ledger ledger = NewLedger(Rich);
            SaveResult r = DungeonSaver.SaveCleared(d, null, ledger, storage, EditUtil.Clock());
            Assert.AreEqual(SaveError.InvalidId, r.Error);
            Assert.AreEqual(0, ledger.Transactions.Count);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
        }

        [Test]
        public void Save_StructuralErrors_AreInvalidDungeon_BeforeProofIsLooked_At()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.Switch, 3, 3); // 대상 없는 스위치: 초안에서는 허용, 저장은 거부
            Ledger ledger = NewLedger(Rich);
            var storage = new MemoryDungeonStorage();
            SaveResult r = Save(e, null, ledger, storage);
            Assert.AreEqual(SaveError.InvalidDungeon, r.Error);
            Assert.Greater(r.ValidationErrors.Count, 0);
            Assert.AreEqual(0, ledger.Transactions.Count);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
        }

        [Test]
        public void Save_Unsolvable_IsNotSolvable_EvenWithoutProof()
        {
            DungeonEditor e = EditUtil.New();
            e.SetTile("r1", 8, 6, '#');
            e.SetTile("r1", 9, 5, '#');
            Ledger ledger = NewLedger(Rich);
            SaveResult r = Save(e, null, ledger, new MemoryDungeonStorage());
            Assert.AreEqual(SaveError.NotSolvable, r.Error);
            Assert.AreEqual(0, ledger.Transactions.Count);
        }

        [Test]
        public void Save_NoOrWrongProof_IsNotCleared()
        {
            DungeonEditor e = EditUtil.New();
            Ledger ledger = NewLedger(Rich);
            var storage = new MemoryDungeonStorage();
            SaveResult none = Save(e, null, ledger, storage);
            Assert.AreEqual(SaveError.NotCleared, none.Error);
            Assert.AreEqual(ProofFailure.InvalidProof, none.Proof.Reason);
            SaveResult wrong = Save(e, new ClearProof { Moves = "R" }, ledger, storage);
            Assert.AreEqual(SaveError.NotCleared, wrong.Error);
            Assert.AreEqual(ProofFailure.NotCleared, wrong.Proof.Reason);
            Assert.AreEqual(0, ledger.Transactions.Count);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
        }

        [Test]
        public void Save_ProofForAnEarlierVersion_IsRejectedAfterTheDungeonChanged()
        {
            DungeonEditor e = EditUtil.New();
            ClearProof proof = ProofFor(e);

            // 증명 경로가 지나지 않는 칸으로 목표를 옮긴다: 던전은 여전히 해결 가능하지만 옛 증명은 무효다.
            var visited = new HashSet<string>();
            DungeonSession s = DungeonSession.Create(e.Snapshot()).Session;
            visited.Add(s.X + "," + s.Y);
            foreach (char c in proof.Moves)
            {
                PlayAction action;
                Assert.IsTrue(ClearProof.TryAction(c, out action));
                Assert.IsTrue(s.TryAct(action));
                visited.Add(s.X + "," + s.Y);
            }

            bool moved = false;
            for (int y = 1; y <= 6 && !moved; y++)
            {
                for (int x = 1; x <= 9 && !moved; x++)
                {
                    if (!visited.Contains(x + "," + y))
                    {
                        EditUtil.AssertOk(e.SetGoal("r1", x, y, GoalType.Exit));
                        moved = true;
                    }
                }
            }

            Assert.IsTrue(moved);
            Ledger ledger = NewLedger(Rich);
            SaveResult r = Save(e, proof, ledger, new MemoryDungeonStorage());
            Assert.AreEqual(SaveError.NotCleared, r.Error);
            Assert.AreEqual(0, ledger.Transactions.Count);
        }

        [Test]
        public void Save_InsufficientFunds_NoSideEffects()
        {
            DungeonEditor e = EditUtil.New();
            Ledger ledger = NewLedger(new Resources(1, 1, 0));
            var storage = new MemoryDungeonStorage();
            SaveResult r = Save(e, ProofFor(e), ledger, storage);
            Assert.AreEqual(SaveError.InsufficientFunds, r.Error);
            Assert.AreEqual(new Resources(1, 1, 0), ledger.Balances);
            Assert.AreEqual(0, ledger.Transactions.Count);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
            AssertConserved(ledger);
        }

        [Test]
        public void Save_StorageFailure_RefundsTheCharge()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            Ledger ledger = NewLedger(Rich);
            var storage = new MemoryDungeonStorage { FailWrites = true };
            SaveResult r = Save(e, ProofFor(e), ledger, storage);
            Assert.AreEqual(SaveError.StorageFailed, r.Error);
            Assert.AreEqual(Rich, ledger.Balances);
            Assert.AreEqual(2, ledger.Transactions.Count);
            Assert.AreEqual(TransactionKind.Debit, ledger.Transactions[0].Kind);
            Assert.AreEqual(TransactionKind.Credit, ledger.Transactions[1].Kind);
            Assert.AreEqual(0, storage.List(StorageKind.Saved).Count);
            AssertConserved(ledger);
        }

        [Test]
        public void Save_Resave_ChargesOnlyTheIncrease_AndSameDungeonChargesNothing()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.KeySmall, 3, 3);
            Ledger ledger = NewLedger(Rich);
            var storage = new MemoryDungeonStorage();
            Assert.IsTrue(Save(e, ProofFor(e), ledger, storage).Ok);
            Resources afterFirst = ledger.Balances;
            int tx = ledger.Transactions.Count;
            Resources buildBefore = DungeonCosts.Calculate(e.Snapshot()).Build;

            SaveResult same = Save(e, ProofFor(e), ledger, storage);
            Assert.IsTrue(same.Ok);
            Assert.IsTrue(same.Quote.Charge.IsZero);
            Assert.AreEqual(afterFirst, ledger.Balances);
            Assert.AreEqual(tx, ledger.Transactions.Count, "a zero charge makes no transaction");

            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.KeyBoss, 4, 3));
            Resources increase = DungeonCosts.Calculate(e.Snapshot()).Build - buildBefore;
            Assert.IsFalse(increase.IsZero);
            SaveResult more = Save(e, ProofFor(e), ledger, storage);
            Assert.IsTrue(more.Ok);
            Assert.AreEqual(increase, more.Quote.Charge);
            Assert.AreEqual(buildBefore, more.Quote.Paid);
            Assert.AreEqual(afterFirst - increase, ledger.Balances);
            AssertConserved(ledger);
        }

        [Test]
        public void Save_CorruptExistingSave_IsTreatedAsNoBaseline()
        {
            DungeonEditor e = EditUtil.New();
            var storage = new MemoryDungeonStorage();
            Assert.IsTrue(storage.TryWrite(StorageKind.Saved, e.Snapshot().Id, "{ not json", "{}"));
            Ledger ledger = NewLedger(Rich);
            SaveResult r = Save(e, ProofFor(e), ledger, storage);
            Assert.IsTrue(r.Ok);
            Assert.AreEqual(r.Quote.Total, r.Quote.Charge);
            AssertConserved(ledger);
        }

        [Test]
        public void Save_GateOrder_EarlierErrorsWin()
        {
            // 잘못된 id + 구조 오류 + 증명 없음 + 잔액 없음이 겹치면 InvalidId가 먼저다.
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.Switch, 3, 3);
            DungeonData d = e.Snapshot();
            d.Id = "a b";
            Ledger poor = NewLedger(Resources.Zero);
            Assert.AreEqual(SaveError.InvalidId, DungeonSaver.SaveCleared(d, null, poor, new MemoryDungeonStorage(), EditUtil.Clock()).Error);
            d.Id = "ok-id";
            Assert.AreEqual(SaveError.InvalidDungeon, DungeonSaver.SaveCleared(d, null, poor, new MemoryDungeonStorage(), EditUtil.Clock()).Error);

            DungeonEditor f = EditUtil.New();
            Assert.AreEqual(SaveError.NotCleared, Save(f, null, poor, new MemoryDungeonStorage()).Error);
            Assert.AreEqual(SaveError.InsufficientFunds, Save(f, ProofFor(f), poor, new MemoryDungeonStorage()).Error);
            AssertConserved(poor);
        }

        [Test]
        public void Save_FirstDungeonContent_WithSolverProof_Works()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            ClearProof proof = ClearProof.FromMoves(PlayFiles.Solve(d).Path);
            Ledger ledger = NewLedger(new Resources(100000, 100000, 0));
            var storage = new MemoryDungeonStorage();
            SaveResult r = DungeonSaver.SaveCleared(d, proof, ledger, storage, EditUtil.Clock());
            Assert.IsTrue(r.Ok, r.Error.ToString());
            Assert.AreEqual(DungeonCosts.Calculate(d).Build, r.Quote.Charge);
            AssertConserved(ledger);
        }

        [Test]
        public void Save_NullArguments_ThrowOnlyForInfrastructure()
        {
            Assert.Throws<ArgumentNullException>(() => DungeonSaver.SaveCleared(null, null, null, new MemoryDungeonStorage(), EditUtil.Clock()));
            Assert.Throws<ArgumentNullException>(() => DungeonSaver.SaveCleared(null, null, NewLedger(Rich), null, EditUtil.Clock()));
            Assert.AreEqual(SaveError.InvalidDungeon, DungeonSaver.SaveCleared(null, null, NewLedger(Rich), new MemoryDungeonStorage(), EditUtil.Clock()).Error);
        }

        // ---- 저장소 ----

        public static IEnumerable<string> BadKeys()
        {
            yield return null;
            yield return "";
            yield return "../x";
            yield return "..";
            yield return ".";
            yield return "a/b";
            yield return "a\\b";
            yield return "a b";
            yield return "a.json";
            yield return new string('a', 65);
            yield return "한글";
            yield return "x\0";
            yield return "a:b";
        }

        [TestCaseSource(nameof(BadKeys))]
        public void StorageKey_RejectsUnsafeKeys(string key)
        {
            Assert.IsFalse(StorageKey.IsValid(key));
            var storage = new MemoryDungeonStorage();
            string d, p;
            Assert.IsFalse(storage.TryWrite(StorageKind.Saved, key, "{}", "{}"));
            Assert.IsFalse(storage.TryWrite(StorageKind.Draft, key, "{}", null));
            Assert.IsFalse(storage.TryRead(StorageKind.Saved, key, out d, out p));
            Assert.IsFalse(storage.Delete(StorageKind.Saved, key));
        }

        [Test]
        public void StorageKey_AcceptsSafeKeys()
        {
            foreach (string k in new[] { "a", "d-0123456789ab", "First_Dungeon-1", new string('z', 64) })
            {
                Assert.IsTrue(StorageKey.IsValid(k), k);
            }
        }

        [Test]
        public void MemoryStorage_RoundTripsAndSeparatesKinds()
        {
            var s = new MemoryDungeonStorage();
            Assert.IsTrue(s.TryWrite(StorageKind.Saved, "b", "dj", "pj"));
            Assert.IsTrue(s.TryWrite(StorageKind.Saved, "a", "dj2", "pj2"));
            Assert.IsTrue(s.TryWrite(StorageKind.Draft, "a", "draft", null));
            CollectionAssert.AreEqual(new[] { "a", "b" }, s.List(StorageKind.Saved));
            CollectionAssert.AreEqual(new[] { "a" }, s.List(StorageKind.Draft));
            string d, p;
            Assert.IsTrue(s.TryRead(StorageKind.Saved, "a", out d, out p));
            Assert.AreEqual("dj2", d);
            Assert.AreEqual("pj2", p);
            Assert.IsTrue(s.TryRead(StorageKind.Draft, "a", out d, out p));
            Assert.AreEqual("draft", d);
            Assert.IsNull(p);
            Assert.IsTrue(s.Delete(StorageKind.Draft, "a"));
            Assert.IsFalse(s.Delete(StorageKind.Draft, "a"));
            Assert.IsFalse(s.TryRead(StorageKind.Draft, "a", out d, out p));
        }

        [Test]
        public void MemoryStorage_RejectsInconsistentKinds()
        {
            var s = new MemoryDungeonStorage();
            Assert.IsFalse(s.TryWrite(StorageKind.Saved, "a", "dj", null));
            Assert.IsFalse(s.TryWrite(StorageKind.Draft, "a", "dj", "pj"));
            Assert.IsFalse(s.TryWrite(StorageKind.Draft, "a", null, null));
        }

        // ---- 초안과 저장본 열기 ----

        [Test]
        public void Draft_RoundTrips_IncludingAnUnfinishedSwitch()
        {
            DungeonEditor e = EditUtil.New();
            e.PlaceEntity("r1", EntityType.Switch, 3, 3);
            e.PlaceEntity("r1", EntityType.DoorLocked, 4, 3);
            var storage = new MemoryDungeonStorage();
            Assert.AreEqual(DraftError.None, DungeonDrafts.Save(e.Snapshot(), storage));
            DraftLoadResult loaded = DungeonDrafts.Load(storage, e.Snapshot().Id);
            Assert.AreEqual(DraftError.None, loaded.Error);
            Assert.AreEqual(EditUtil.Json(e), EditUtil.Json(loaded.Editor));
            Assert.Greater(loaded.Editor.Validate().Count, 0, "the unfinished switch is still reported by the validator");
        }

        [Test]
        public void Draft_Errors()
        {
            var storage = new MemoryDungeonStorage();
            DungeonData d = EditUtil.New().Snapshot();
            d.Id = "../x";
            Assert.AreEqual(DraftError.InvalidId, DungeonDrafts.Save(d, storage));
            Assert.AreEqual(DraftError.InvalidId, DungeonDrafts.Save(null, storage));
            storage.FailWrites = true;
            d.Id = "ok";
            Assert.AreEqual(DraftError.StorageFailed, DungeonDrafts.Save(d, storage));
            storage.FailWrites = false;
            Assert.AreEqual(DraftError.NotFound, DungeonDrafts.Load(storage, "missing").Error);
            Assert.AreEqual(DraftError.NotFound, DungeonDrafts.Load(storage, "../x").Error);
            storage.TryWrite(StorageKind.Draft, "junk", "{ not json", null);
            Assert.AreEqual(DraftError.Unreadable, DungeonDrafts.Load(storage, "junk").Error);
            // 읽히지만 편집 불변을 어기는 초안(벽 위의 엔티티)
            DungeonData bad = EditUtil.New().Snapshot();
            bad.Rooms[0].Entities.Add(new EntityData { Id = "a", Type = EntityType.KeySmall, Pos = new GridPos(0, 0) });
            storage.TryWrite(StorageKind.Draft, "bad", DungeonWriter.Write(bad), null);
            Assert.AreEqual(DraftError.InvalidDungeon, DungeonDrafts.Load(storage, "bad").Error);
        }

        [Test]
        public void OpenSaved_ProofStates()
        {
            DungeonEditor e = EditUtil.New();
            string id = e.Snapshot().Id;
            string dungeonJson = DungeonWriter.Write(e.Snapshot());
            string good = ClearProofJson.Write(ProofFor(e));

            var s = new MemoryDungeonStorage();
            s.TryWrite(StorageKind.Saved, id, dungeonJson, good);
            Assert.AreEqual(ProofState.Valid, DungeonDrafts.OpenSaved(s, id).ProofState);

            // 증명이 던전에 안 맞음
            s.TryWrite(StorageKind.Saved, id, dungeonJson, ClearProofJson.Write(new ClearProof { Moves = "R" }));
            Assert.AreEqual(ProofState.Invalid, DungeonDrafts.OpenSaved(s, id).ProofState);

            // 증명 파일을 읽을 수 없음
            s.TryWrite(StorageKind.Saved, id, dungeonJson, "{ nope");
            Assert.AreEqual(ProofState.Invalid, DungeonDrafts.OpenSaved(s, id).ProofState);

            Assert.AreEqual(DraftError.NotFound, DungeonDrafts.OpenSaved(s, "missing").Error);
            s.TryWrite(StorageKind.Saved, "broken", "{ not json", good);
            Assert.AreEqual(DraftError.Unreadable, DungeonDrafts.OpenSaved(s, "broken").Error);
        }

        [Test]
        public void OpenSaved_MissingProofState_IsReportedForAnEntryWithoutProofFile()
        {
            // 저장소가 증명 없는 Saved 항목을 돌려주는 경우(예: 파일 하나가 지워짐)를 흉내 낸다.
            var s = new NoProofStorage();
            DungeonEditor e = EditUtil.New();
            string id = e.Snapshot().Id;
            s.Json = DungeonWriter.Write(e.Snapshot());
            OpenSavedResult r = DungeonDrafts.OpenSaved(s, id);
            Assert.AreEqual(DraftError.None, r.Error);
            Assert.AreEqual(ProofState.Missing, r.ProofState);
            Assert.IsNull(r.Proof);
        }

        private sealed class NoProofStorage : IDungeonStorage
        {
            public string Json;

            public bool TryWrite(StorageKind kind, string key, string dungeonJson, string proofJson)
            {
                return false;
            }

            public bool TryRead(StorageKind kind, string key, out string dungeonJson, out string proofJson)
            {
                dungeonJson = Json;
                proofJson = null;
                return kind == StorageKind.Saved && Json != null;
            }

            public IReadOnlyList<string> List(StorageKind kind)
            {
                return new List<string>();
            }

            public bool Delete(StorageKind kind, string key)
            {
                return false;
            }
        }

    }
}
