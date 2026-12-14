using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon.Solver;
using DBV.Core.Economy;

namespace DBV.Core.Dungeon.Edit
{
    public enum SaveError
    {
        None = 0,
        InvalidId,
        InvalidDungeon,
        NotSolvable,
        NotCleared,
        InsufficientFunds,
        StorageFailed,

        /// <summary>새 던전인데 이미 EconomyTable.MaxDungeons개를 저장했다.</summary>
        TooManyDungeons
    }

    public sealed class SaveResult
    {
        public SaveError Error;
        public BudgetQuote Quote;
        public ProofResult Proof;
        public List<ValidationError> ValidationErrors = new List<ValidationError>();

        public bool Ok
        {
            get { return Error == SaveError.None; }
        }
    }

    /// <summary>
    /// 클리어 후 저장 게이트 (docs/specs/_archive/m5-editor.md §4.4). 아래 순서대로 검사하고 첫 실패에서 부수 효과 없이 돌아온다.
    /// 1 키 형식, 2 구조 검증, 3 솔버(Unsolvable만 거부), 4 증명 재생, 5 던전 개수 한도(새 던전만), 6 잔액 차감,
    /// 7 쓰기(실패하면 환불).
    /// 어느 경로에서도 자원이 새거나 복제되지 않는다(원장 거래 합계 = 잔액 변화).
    /// </summary>
    public static class DungeonSaver
    {
        public static SaveResult SaveCleared(DungeonData draft, ClearProof proof, ILedger ledger, IDungeonStorage storage, IClock clock)
        {
            if (ledger == null)
            {
                throw new ArgumentNullException("ledger");
            }

            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            if (clock == null)
            {
                throw new ArgumentNullException("clock");
            }

            var result = new SaveResult();
            if (draft == null)
            {
                result.Error = SaveError.InvalidDungeon;
                return result;
            }

            if (!StorageKey.IsValid(draft.Id))
            {
                result.Error = SaveError.InvalidId;
                return result;
            }

            result.ValidationErrors = DungeonValidator.Validate(draft);
            if (result.ValidationErrors.Count > 0)
            {
                result.Error = SaveError.InvalidDungeon;
                return result;
            }

            SolveResult solved = DungeonSolver.Solve(draft, new SolverOptions(), clock);
            if (solved.Status == SolveStatus.Unsolvable)
            {
                result.Error = SaveError.NotSolvable;
                return result;
            }

            result.Proof = ClearProofVerifier.Verify(draft, proof);
            if (!result.Proof.Valid)
            {
                result.Error = SaveError.NotCleared;
                return result;
            }

            if (IsOverLimit(storage, draft.Id))
            {
                result.Error = SaveError.TooManyDungeons;
                return result;
            }

            DungeonData baseline = null;
            string savedJson;
            string savedProof;
            if (storage.TryRead(StorageKind.Saved, draft.Id, out savedJson, out savedProof))
            {
                DungeonLoadResult loaded = DungeonLoader.Load(savedJson);
                if (loaded.Success)
                {
                    baseline = loaded.Data;
                }
            }

            result.Quote = DungeonBudget.Quote(draft, baseline);
            bool charged = !result.Quote.Charge.IsZero;
            if (charged && !ledger.TryDebit(result.Quote.Charge, "dungeon-build:" + draft.Id))
            {
                result.Error = SaveError.InsufficientFunds;
                return result;
            }

            bool written = storage.TryWrite(StorageKind.Saved, draft.Id, DungeonWriter.Write(draft), ClearProofJson.Write(proof));
            if (!written)
            {
                if (charged)
                {
                    ledger.Credit(result.Quote.Charge, "refund-save-failed:" + draft.Id);
                }

                result.Error = SaveError.StorageFailed;
                return result;
            }

            storage.Delete(StorageKind.Draft, draft.Id);
            return result;
        }

        /// <summary>이미 저장한 던전을 다시 저장하는 것은 막지 않는다.</summary>
        private static bool IsOverLimit(IDungeonStorage storage, string id)
        {
            IReadOnlyList<string> saved = storage.List(StorageKind.Saved);
            if (saved.Count < EconomyTable.MaxDungeons)
            {
                return false;
            }

            foreach (string key in saved)
            {
                if (string.Equals(key, id, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
