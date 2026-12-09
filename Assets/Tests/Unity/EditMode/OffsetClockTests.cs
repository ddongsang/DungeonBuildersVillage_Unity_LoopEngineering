using System;
using DBV.Core.Common;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/village-economy.md §4.7: 개발용 시계 오프셋은 바깥 시계에 더해지고 앞으로만 간다.</summary>
    public class OffsetClockTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Test]
        public void UtcNow_IsInnerPlusOffset_AndFollowsTheInnerClock()
        {
            var inner = new ManualClock(T0);
            var clock = new OffsetClock(inner, TimeSpan.FromHours(2));
            Assert.AreEqual(T0.AddHours(2), clock.UtcNow);
            inner.Advance(TimeSpan.FromMinutes(5));
            Assert.AreEqual(T0.AddHours(2).AddMinutes(5), clock.UtcNow);
        }

        [Test]
        public void Skip_MovesForward_AndReportsTheNewOffset()
        {
            var clock = new OffsetClock(new ManualClock(T0), TimeSpan.Zero);
            TimeSpan reported = TimeSpan.Zero;
            int calls = 0;
            clock.Changed = o => { reported = o; calls++; };

            clock.Skip(TimeSpan.FromHours(1));
            clock.Skip(TimeSpan.FromHours(8));

            Assert.AreEqual(TimeSpan.FromHours(9), clock.Offset);
            Assert.AreEqual(T0.AddHours(9), clock.UtcNow);
            Assert.AreEqual(2, calls);
            Assert.AreEqual(TimeSpan.FromHours(9), reported);
        }

        [Test]
        public void Skip_RejectsZeroOrNegative_AndKeepsTheOffset()
        {
            var clock = new OffsetClock(new ManualClock(T0), TimeSpan.FromHours(1));
            int calls = 0;
            clock.Changed = o => calls++;
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Skip(TimeSpan.Zero));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Skip(TimeSpan.FromMinutes(-1)));
            Assert.AreEqual(TimeSpan.FromHours(1), clock.Offset);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void Constructor_RejectsNegativeOffset_AndNullInner()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new OffsetClock(new ManualClock(T0), TimeSpan.FromMinutes(-1)));
            Assert.Throws<ArgumentNullException>(() => new OffsetClock(null, TimeSpan.Zero));
        }

        [Test]
        public void DebugClock_InTheEditor_IsAnOffsetClock()
        {
            // 시험은 Unity Editor에서 돈다. 빌드에서는 UnityClock이다(#if UNITY_EDITOR).
            Assert.IsInstanceOf<OffsetClock>(DebugClock.Create());
        }
    }
}
