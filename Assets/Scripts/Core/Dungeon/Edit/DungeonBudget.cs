using System;
using DBV.Core.Economy;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>저장할 때 청구할 비용의 견적. Charge가 실제로 차감되는 값이다.</summary>
    public sealed class BudgetQuote
    {
        /// <summary>현재 던전의 건설 비용 총액(데이터에서 계산).</summary>
        public Resources Total;

        /// <summary>이미 지불한 것으로 보는 비용(저장본의 총액, 없으면 0).</summary>
        public Resources Paid;

        /// <summary>이번에 차감할 비용 = 자원 종류별 max(0, Total - Paid). 환불은 없다 [임시].</summary>
        public Resources Charge;

        public Resources UpkeepPerHour;
        public Resources IncomePerHour;

        public bool Covers(ILedger ledger)
        {
            if (ledger == null)
            {
                throw new ArgumentNullException("ledger");
            }

            return ledger.Balances.Covers(Charge);
        }
    }

    /// <summary>예산 계산 (docs/specs/_archive/m5-editor.md §4.4). 비용은 항상 데이터에서 계산한다(DungeonCosts).</summary>
    public static class DungeonBudget
    {
        public static BudgetQuote Quote(DungeonData draft, DungeonData savedOrNull)
        {
            if (draft == null)
            {
                throw new ArgumentNullException("draft");
            }

            DungeonCostResult cost = DungeonCosts.Calculate(draft);
            Resources paid = savedOrNull == null ? Resources.Zero : DungeonCosts.Calculate(savedOrNull).Build;
            Resources total = cost.Build;
            var charge = new Resources(
                Math.Max(0, total.Wood - paid.Wood),
                Math.Max(0, total.Stone - paid.Stone),
                Math.Max(0, total.Gold - paid.Gold));

            return new BudgetQuote
            {
                Total = total,
                Paid = paid,
                Charge = charge,
                UpkeepPerHour = cost.UpkeepPerHour,
                IncomePerHour = cost.IncomePerHour
            };
        }
    }
}
