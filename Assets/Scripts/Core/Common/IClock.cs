using System;

namespace DBV.Core.Common
{
    /// <summary>
    /// 시간 의존 로직은 항상 이 인터페이스를 통해 시간을 얻는다.
    /// Core에서 DateTime.Now / DateTime.UtcNow 직접 호출 금지.
    /// </summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
    }

    /// <summary>테스트와 시뮬레이션용. 시간을 원하는 만큼 즉시 흘려보낸다.</summary>
    public sealed class ManualClock : IClock
    {
        public DateTime UtcNow { get; private set; }

        public ManualClock(DateTime startUtc)
        {
            UtcNow = startUtc;
        }

        public void Advance(TimeSpan delta)
        {
            if (delta < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(delta), "delta must not be negative");
            }

            UtcNow += delta;
        }
    }
}
