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
        private Resources _upkeepPerHour;
        private Resources _incomePerHour;
        private DateTime _lastSettle;
        private DateTime _dormantSince;
        private TimeSpan _dormantAccumulated = TimeSpan.Zero;

        // 진행 중인 정산 구간: 경과한 완전한 시간 중 상한(24시간) 이내만 처리 대기 중이다.
        private DateTime _windowStart;
        private long _windowHours;
        private long _windowDone;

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

        /// <summary>저장한 상태에서 다시 만든다. 요율은 부르는 쪽이 던전 데이터에서 계산해 넘긴다.</summary>
        public static DungeonOperation Restore(ILedger ledger, IClock clock, Resources upkeepPerHour, Resources incomePerHour,
            OperationSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!snapshot.IsValid()) throw new ArgumentException("invalid operation snapshot", nameof(snapshot));

            var op = new DungeonOperation(ledger, clock, upkeepPerHour, incomePerHour);
            op._lastSettle = snapshot.LastSettleUtc;
            op._dormantAccumulated = TimeSpan.FromTicks(snapshot.DormantSeconds * TimeSpan.TicksPerSecond);
            if (snapshot.Dormant)
            {
                op.State = OperationState.Dormant;
                op._dormantSince = snapshot.DormantSinceUtc.Value;
            }

            return op;
        }

        /// <summary>지금 상태. 정산 중인 시간이 남아 있으면(그 시간이 사라지므로) InvalidOperationException.</summary>
        public OperationSnapshot Snapshot()
        {
            if (HasPendingWindow) throw new InvalidOperationException("settle pending hours before taking a snapshot");
            bool dormant = State == OperationState.Dormant;
            return new OperationSnapshot(dormant, _lastSettle, dormant ? _dormantSince : (DateTime?)null,
                _dormantAccumulated.Ticks / TimeSpan.TicksPerSecond);
        }

        /// <summary>경과한 시간을 모두 정산한다(상한 24시간, 초과분은 버림). 처리 결과는 TrySettleHour를 반복한 것과 같다.</summary>
        public void Settle()
        {
            while (TrySettleHour())
            {
            }
        }

        /// <summary>
        /// 정산할 완전한 1시간이 남아 있으면 그 1시간을 정산하고 true. 없으면 false(휴면 포함).
        /// 구간을 처음 열 때 마지막 정산 시각을 경과한 전체 시간만큼 앞으로 보낸다(상한을 넘는 시간은 버려진다).
        /// 못 내면 그 시간부터 휴면에 들고 남은 시간은 처리하지 않는다.
        /// </summary>
        public bool TrySettleHour()
        {
            DateTime hourStart;
            if (!TryPeekHour(out hourStart)) return false;

            if (_ledger.TryDebit(_upkeepPerHour, Reasons.DungeonUpkeep))
            {
                _ledger.Credit(_incomePerHour, Reasons.DungeonIncome);
                _windowDone++;
            }
            else
            {
                State = OperationState.Dormant;
                _dormantSince = hourStart;
                _windowHours = 0;
                _windowDone = 0;
            }

            return true;
        }

        /// <summary>다음에 처리할 1시간의 시작 시각을 돌려준다(정산하지 않는다). 필요하면 정산 구간을 연다.</summary>
        internal bool TryPeekHour(out DateTime hourStart)
        {
            hourStart = default(DateTime);
            if (State == OperationState.Dormant) return false;

            if (_windowDone >= _windowHours)
            {
                _windowHours = 0;
                _windowDone = 0;

                DateTime now = _clock.UtcNow;
                if (now <= _lastSettle) return false;

                long elapsedHours = (now - _lastSettle).Ticks / TimeSpan.TicksPerHour;
                if (elapsedHours <= 0) return false;

                _windowStart = _lastSettle;
                _windowHours = Math.Min(elapsedHours, EconomyTable.OfflineCapHours);
                _lastSettle = _lastSettle.AddTicks(elapsedHours * TimeSpan.TicksPerHour);
            }

            hourStart = _windowStart.AddTicks(_windowDone * TimeSpan.TicksPerHour);
            return true;
        }

        /// <summary>처리 중인 정산 구간이 남아 있는가(요율 변경 금지 조건).</summary>
        internal bool HasPendingWindow
        {
            get { return State == OperationState.Active && _windowDone < _windowHours; }
        }

        /// <summary>요율을 바꾼다. 정산이 끝난 직후에만 부를 수 있다(지난 시간을 새 요율로 소급하지 않기 위해).</summary>
        internal void SetRates(Resources upkeepPerHour, Resources incomePerHour)
        {
            if (upkeepPerHour.HasNegative || incomePerHour.HasNegative) throw new ArgumentException("rates must not be negative");
            if (HasPendingWindow) throw new InvalidOperationException("settle pending hours before changing rates");
            _upkeepPerHour = upkeepPerHour;
            _incomePerHour = incomePerHour;
        }

        /// <summary>휴면 상태에서 1시간분 유지비를 내면 재개한다. 이미 Active이면 true.</summary>
        public bool Resume()
        {
            if (State == OperationState.Active) return true;
            if (!_ledger.TryDebit(_upkeepPerHour, Reasons.DungeonResume)) return false;

            DateTime now = _clock.UtcNow;
            _dormantAccumulated = DormantTotal(now);
            State = OperationState.Active;
            // 시계가 거꾸로 가도 이미 정산한 시각보다 뒤로 가지 않는다(다시 정산하지 않는다).
            if (now > _lastSettle) _lastSettle = now;
            return true;
        }

        /// <summary>지금까지의 누적 휴면 시간(현재 휴면 중이면 진행 중인 구간 포함).</summary>
        public TimeSpan DormantDuration()
        {
            return State == OperationState.Active ? _dormantAccumulated : DormantTotal(_clock.UtcNow);
        }

        /// <summary>지난 누적에 진행 중인 휴면 구간을 더한다. TimeSpan 범위를 넘으면 최댓값에서 멈춘다.</summary>
        private TimeSpan DormantTotal(DateTime now)
        {
            if (now <= _dormantSince) return _dormantAccumulated;
            TimeSpan current = now - _dormantSince;
            return current > TimeSpan.MaxValue - _dormantAccumulated ? TimeSpan.MaxValue : _dormantAccumulated + current;
        }
    }
}
