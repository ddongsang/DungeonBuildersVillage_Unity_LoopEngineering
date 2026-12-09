using System;
using DBV.Core.Common;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 바깥 시계에 오프셋을 더한 시계(docs/specs/_archive/village-economy.md §4.7, 개발용 시간 건너뛰기).
    /// 오프셋은 앞으로만 늘어난다(시계가 거꾸로 가면 마을 생산이 멈추므로 되돌리지 않는다).
    /// </summary>
    public sealed class OffsetClock : IClock
    {
        private readonly IClock _inner;

        /// <summary>오프셋이 바뀐 뒤 불린다(저장용). 없으면 아무 일도 없다.</summary>
        public Action<TimeSpan> Changed;

        public OffsetClock(IClock inner, TimeSpan offset)
        {
            if (inner == null)
            {
                throw new ArgumentNullException("inner");
            }

            if (offset < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException("offset", "offset must not be negative");
            }

            _inner = inner;
            Offset = offset;
        }

        public TimeSpan Offset { get; private set; }

        public DateTime UtcNow
        {
            get { return _inner.UtcNow + Offset; }
        }

        /// <summary>시간을 앞으로 건너뛴다. 0 이하는 받지 않는다.</summary>
        public void Skip(TimeSpan delta)
        {
            if (delta <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException("delta", "delta must be positive");
            }

            Offset += delta;
            if (Changed != null)
            {
                Changed(Offset);
            }
        }
    }

    /// <summary>
    /// 실행 경로의 시계를 만든다. Unity Editor에서는 PlayerPrefs에 둔 오프셋을 더한 OffsetClock(씬과 재시작을 넘어 같은 값),
    /// 빌드(플레이어)에서는 오프셋이 없는 UnityClock이다(§4.7: 빌드에는 버튼도 오프셋도 없다).
    /// </summary>
    public static class DebugClock
    {
        public const string OffsetKey = "dbv.debug.clockOffsetMinutes";

        public static IClock Create()
        {
#if UNITY_EDITOR
            int minutes = Math.Max(0, PlayerPrefs.GetInt(OffsetKey, 0));
            var clock = new OffsetClock(new UnityClock(), TimeSpan.FromMinutes(minutes));
            clock.Changed = SaveOffset;
            return clock;
#else
            return new UnityClock();
#endif
        }

        private static void SaveOffset(TimeSpan offset)
        {
            PlayerPrefs.SetInt(OffsetKey, (int)Math.Min(int.MaxValue, Math.Floor(offset.TotalMinutes)));
            PlayerPrefs.Save();
        }
    }
}
