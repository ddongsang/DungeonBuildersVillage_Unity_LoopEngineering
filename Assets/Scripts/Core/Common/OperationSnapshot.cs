using System;

namespace DBV.Core.Common
{
    /// <summary>
    /// 던전 하나의 운영 상태를 저장하기 위한 값(docs/specs/_archive/dungeon-operation.md §4.5~4.6). 요율은 던전 데이터에서 다시 계산하므로 담지 않는다.
    /// 휴면 누적은 초 단위로 버림한다(표시용이라 정산 결과에는 영향이 없다).
    /// </summary>
    public sealed class OperationSnapshot
    {
        public bool Dormant { get; }
        public DateTime LastSettleUtc { get; }

        /// <summary>휴면에 든 시각. Active이면 null.</summary>
        public DateTime? DormantSinceUtc { get; }

        /// <summary>지난 휴면 구간의 누적(초). 진행 중인 구간은 포함하지 않는다.</summary>
        public long DormantSeconds { get; }

        public OperationSnapshot(bool dormant, DateTime lastSettleUtc, DateTime? dormantSinceUtc, long dormantSeconds)
        {
            Dormant = dormant;
            LastSettleUtc = lastSettleUtc;
            DormantSinceUtc = dormant ? dormantSinceUtc : null;
            DormantSeconds = dormantSeconds;
        }

        /// <summary>시각이 UTC이고, 휴면이면 휴면 시각이 있고, 누적이 0 이상 TimeSpan 범위 안이면 true.</summary>
        public bool IsValid()
        {
            if (LastSettleUtc.Kind != DateTimeKind.Utc) return false;
            if (Dormant && (!DormantSinceUtc.HasValue || DormantSinceUtc.Value.Kind != DateTimeKind.Utc)) return false;
            return DormantSeconds >= 0 && DormantSeconds <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerSecond;
        }
    }
}
