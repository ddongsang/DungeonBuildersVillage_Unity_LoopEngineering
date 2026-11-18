using System;
using System.Collections.Generic;
using DBV.Core.Common;

namespace DBV.Core.Economy
{
    public sealed class Ledger : ILedger
    {
        private readonly IClock _clock;
        private readonly List<LedgerTransaction> _transactions = new List<LedgerTransaction>();
        private Resources _balances;

        public Ledger(IClock clock, Resources initial)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (initial.HasNegative) throw new ArgumentException("initial balance must not be negative", nameof(initial));
            _clock = clock;
            _balances = initial;
            InitialBalances = initial;
        }

        public Resources Balances => _balances;
        public Resources InitialBalances { get; }
        public IReadOnlyList<LedgerTransaction> Transactions => _transactions;

        public long Balance(ResourceType type)
        {
            return _balances.Get(type);
        }

        public bool TryDebit(Resources cost, string reason)
        {
            if (cost.HasNegative) throw new ArgumentException("cost must not be negative", nameof(cost));
            if (!_balances.Covers(cost)) return false;
            if (cost.IsZero) return true;

            _balances = _balances - cost;
            _transactions.Add(new LedgerTransaction(_transactions.Count + 1, _clock.UtcNow, TransactionKind.Debit, cost, reason ?? string.Empty));
            return true;
        }

        public void Credit(Resources amount, string reason)
        {
            if (amount.HasNegative) throw new ArgumentException("amount must not be negative", nameof(amount));
            if (amount.IsZero) return;

            _balances = _balances + amount;
            _transactions.Add(new LedgerTransaction(_transactions.Count + 1, _clock.UtcNow, TransactionKind.Credit, amount, reason ?? string.Empty));
        }

        /// <summary>보존 점검: 거래의 부호 있는 합 == 잔액 − 초기 잔액.</summary>
        public bool VerifyConservation()
        {
            Resources sum = Resources.Zero;
            for (int i = 0; i < _transactions.Count; i++)
            {
                sum = sum + _transactions[i].SignedDelta;
            }

            return sum == _balances - InitialBalances;
        }
    }
}
