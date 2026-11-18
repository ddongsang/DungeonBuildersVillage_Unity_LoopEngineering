using System;
using System.Collections.Generic;

namespace DBV.Core.Economy
{
    public enum TransactionKind
    {
        Credit,
        Debit
    }

    /// <summary>거래 기록 한 건. Amount는 항상 0 이상이고 방향은 Kind가 정한다.</summary>
    public sealed class LedgerTransaction
    {
        public int Number { get; }
        public DateTime Time { get; }
        public TransactionKind Kind { get; }
        public Resources Amount { get; }
        public string Reason { get; }

        public LedgerTransaction(int number, DateTime time, TransactionKind kind, Resources amount, string reason)
        {
            Number = number;
            Time = time;
            Kind = kind;
            Amount = amount;
            Reason = reason;
        }

        /// <summary>잔액에 미친 부호 있는 증감.</summary>
        public Resources SignedDelta => Kind == TransactionKind.Credit ? Amount : Resources.Zero - Amount;
    }

    /// <summary>마을과 던전이 자원을 주고받는 유일한 통로.</summary>
    public interface ILedger
    {
        Resources Balances { get; }
        Resources InitialBalances { get; }
        long Balance(ResourceType type);

        /// <summary>전부 낼 수 있으면 차감하고 true, 하나라도 부족하면 아무것도 바꾸지 않고 false. 음수 입력은 ArgumentException.</summary>
        bool TryDebit(Resources cost, string reason);

        /// <summary>입금. 음수 입력은 ArgumentException.</summary>
        void Credit(Resources amount, string reason);

        IReadOnlyList<LedgerTransaction> Transactions { get; }
    }
}
