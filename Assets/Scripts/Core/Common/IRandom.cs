using System;

namespace DBV.Core.Common
{
    /// <summary>
    /// 난수는 항상 이 인터페이스로 주입한다(System.Random / UnityEngine.Random 직접 사용 금지).
    /// 런타임(.NET / Mono / IL2CPP)이 달라도 같은 시드는 같은 수열이어야 하므로 자체 알고리즘을 쓴다.
    /// </summary>
    public interface IRandom
    {
        /// <summary>[minInclusive, maxExclusive) 범위의 정수.</summary>
        int NextInt(int minInclusive, int maxExclusive);

        /// <summary>[0, 1) 범위의 실수.</summary>
        double NextDouble();
    }

    /// <summary>SplitMix64 기반 결정적 난수 생성기.</summary>
    public sealed class SplitMixRandom : IRandom
    {
        private ulong _state;

        public SplitMixRandom(ulong seed)
        {
            _state = seed;
        }

        private ulong NextULong()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive");
            }

            ulong range = (ulong)((long)maxExclusive - minInclusive);
            return (int)(minInclusive + (long)(NextULong() % range));
        }

        public double NextDouble()
        {
            return (NextULong() >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
