using System;
using DBV.Core.Common;
using DBV.Core.Economy;

namespace DBV.Core.Dungeon
{
    public enum OperationState
    {
        Active,
        Dormant
    }

    /// <summary>
    /// 던전 운영: 1시간 단위 유지비 자동 인출, 수입 입금, 못 내면 휴면. 휴면 중에는 아무것도 쌓이지 않는다.
    /// 한 번의 Settle은 최대 오프라인 상한(24시간)분만 처리하고 초과분은 버린다.
    /// </summary>
    public sealed class DungeonOperation
    {
        private readonly ILedger _ledger;
        private readonly IClock _clock;
        private readonly Resources _upkeepPerHour;
        private readonly Resources _incomePerHour;
        private DateTime _lastSettle;
        private DateTime _dormantSince;
        private TimeSpan _dormantAccumulated = TimeSpan.Zero;

        public OperationState State { get; private set; }
        public DateTime LastSettle => _lastSettle;

        public DungeonOperation(ILedger ledger, IClock clock, Resources upkeepPerHour, Resources incomePerHour)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (upkeepPerHour.HasNegative || incomePerHour.HasNegative) throw new ArgumentException("rates must not be negative");
            _ledger = ledger;
            _clock = clock;
            _upkeepPerHour = upkeepPerHour;
            _incomePerHour = incomePerHour;
            _lastSettle = clock.UtcNow;
            State = OperationState.Active;
        }

        public void Settle()
        {
            if (State == OperationState.Dormant) return;

            DateTime now = _clock.UtcNow;
            if (now <= _lastSettle) return;

            long elapsedHours = (now - _lastSettle).Ticks / TimeSpan.TicksPerHour;
            if (elapsedHours <= 0) return;

            long hours = Math.Min(elapsedHours, EconomyTable.OfflineCapHours);
            DateTime windowStart = _lastSettle;
            _lastSettle = _lastSettle.AddTicks(elapsedHours * TimeSpan.TicksPerHour);

            for (long i = 0; i < hours; i++)
            {
                if (_ledger.TryDebit(_upkeepPerHour, Reasons.DungeonUpkeep))
                {
                    _ledger.Credit(_incomePerHour, Reasons.DungeonIncome);
                }
                else
                {
                    State = OperationState.Dormant;
                    _dormantSince = windowStart.AddTicks(i * TimeSpan.TicksPerHour);
                    return;
                }
            }
        }

        /// <summary>휴면 상태에서 1시간분 유지비를 내면 재개한다. 이미 Active이면 true.</summary>
        public bool Resume()
        {
            if (State == OperationState.Active) return true;
            if (!_ledger.TryDebit(_upkeepPerHour, Reasons.DungeonResume)) return false;

            DateTime now = _clock.UtcNow;
            if (now > _dormantSince) _dormantAccumulated += now - _dormantSince;
            State = OperationState.Active;
            _lastSettle = now;
            return true;
        }

        /// <summary>지금까지의 누적 휴면 시간(현재 휴면 중이면 진행 중인 구간 포함).</summary>
        public TimeSpan DormantDuration()
        {
            if (State == OperationState.Active) return _dormantAccumulated;
            DateTime now = _clock.UtcNow;
            return now > _dormantSince ? _dormantAccumulated + (now - _dormantSince) : _dormantAccumulated;
        }
    }
}
