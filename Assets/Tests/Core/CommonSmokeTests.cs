using System;
using NUnit.Framework;
using DBV.Core.Common;

namespace DBV.Core.Tests
{
    /// <summary>
    /// 하네스(dotnet test + Unity Test Runner)가 동작하는지 확인하는 스모크 테스트.
    /// 순수 NUnit만 사용한다(UnityTest, UnityEngine 금지) — dotnet과 Unity 양쪽에서 같은 코드가 돈다.
    /// </summary>
    public class CommonSmokeTests
    {
        [Test]
        public void ManualClock_Advance_MovesTime()
        {
            var clock = new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            clock.Advance(TimeSpan.FromHours(8));

            Assert.AreEqual(new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc), clock.UtcNow);
        }

        [Test]
        public void ManualClock_NegativeAdvance_Throws()
        {
            var clock = new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(TimeSpan.FromSeconds(-1)));
        }

        [Test]
        public void SplitMixRandom_SameSeed_SameSequence()
        {
            var a = new SplitMixRandom(42UL);
            var b = new SplitMixRandom(42UL);

            for (int i = 0; i < 100; i++)
            {
                Assert.AreEqual(a.NextInt(0, 1000), b.NextInt(0, 1000));
            }
        }

        [Test]
        public void SplitMixRandom_Seed42_MatchesGoldenValues()
        {
            // 골든 값: SplitMix64(seed=42), NextInt(0, 1000)의 앞 5개.
            // 런타임이 달라도 수열이 같아야 한다(결정성 보장).
            var rng = new SplitMixRandom(42UL);
            int[] expected = { 413, 291, 858, 764, 250 };

            for (int i = 0; i < expected.Length; i++)
            {
                Assert.AreEqual(expected[i], rng.NextInt(0, 1000), "index " + i);
            }
        }

        [Test]
        public void SplitMixRandom_NextInt_StaysInRange()
        {
            var rng = new SplitMixRandom(7UL);

            for (int i = 0; i < 1000; i++)
            {
                int v = rng.NextInt(-5, 5);
                Assert.That(v, Is.GreaterThanOrEqualTo(-5).And.LessThan(5));
            }
        }

        [Test]
        public void SplitMixRandom_NextInt_InvalidRange_Throws()
        {
            var rng = new SplitMixRandom(1UL);

            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(3, 3));
        }

        [Test]
        public void SplitMixRandom_NextDouble_InUnitInterval()
        {
            var rng = new SplitMixRandom(99UL);

            for (int i = 0; i < 1000; i++)
            {
                double d = rng.NextDouble();
                Assert.That(d, Is.GreaterThanOrEqualTo(0.0).And.LessThan(1.0));
            }
        }
    }
}
