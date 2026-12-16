using System;
using DBV.Core.Economy;

namespace DBV.Core.Village
{
    /// <summary>
    /// 레벨별 건설 시간(초) 표(docs/specs/_archive/village-build-time.md §4.1). 기본값은 <see cref="EconomyTable.BuildSeconds"/>.
    /// <see cref="Instant"/>(모두 0)는 시험 전용이다. 게임 코드가 쓰는 곳은 명세 §4.5의 임시 다리 하나뿐이다.
    /// </summary>
    public sealed class BuildTimeTable
    {
        private readonly long[] _seconds;

        public BuildTimeTable(long[] seconds)
        {
            if (seconds == null) throw new ArgumentNullException(nameof(seconds));
            if (seconds.Length != EconomyTable.MaxBuildingLevel) throw new ArgumentException("length must equal MaxBuildingLevel", nameof(seconds));
            for (int i = 0; i < seconds.Length; i++)
            {
                if (seconds[i] < 0) throw new ArgumentException("negative build time", nameof(seconds));
            }

            _seconds = (long[])seconds.Clone();
        }

        /// <summary>게임이 쓰는 표(<see cref="EconomyTable.BuildSeconds"/>).</summary>
        public static BuildTimeTable Default
        {
            get { return new BuildTimeTable(EconomyTable.BuildSeconds); }
        }

        /// <summary>모든 레벨이 0초(시작하면 바로 완료 대기). 시험과 임시 다리 전용.</summary>
        public static BuildTimeTable Instant
        {
            get { return new BuildTimeTable(new long[EconomyTable.MaxBuildingLevel]); }
        }

        /// <summary>레벨 targetLevel(1 이상)로 올리는 데 걸리는 초. 범위 밖이면 ArgumentOutOfRangeException.</summary>
        public long Seconds(int targetLevel)
        {
            if (targetLevel < 1 || targetLevel > _seconds.Length) throw new ArgumentOutOfRangeException(nameof(targetLevel));
            return _seconds[targetLevel - 1];
        }
    }
}
