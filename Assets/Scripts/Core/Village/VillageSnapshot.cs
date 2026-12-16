using System;
using DBV.Core.Economy;

namespace DBV.Core.Village
{
    /// <summary>
    /// 마을 저장용 상태(docs/specs/_archive/village-economy.md §4.1): 건물별 레벨과 carry(시간당 생산을 초 단위로 나눈 나머지), 마지막 정산 시각,
    /// 건물별 건설 종료 시각(docs/specs/_archive/village-build-time.md §4.3, 건설 중이 아니면 null).
    /// 원장 잔액은 담지 않는다(VillageSave가 따로 다룬다). 만들 때 배열을 복사하므로 바깥에서 바꿀 수 없다.
    /// </summary>
    public sealed class VillageSnapshot
    {
        private readonly int[] _levels;
        private readonly long[] _carry;
        private readonly DateTime?[] _buildEnds;

        public DateTime LastCollectUtc { get; }

        /// <summary>건설 중인 건물이 없는 상태.</summary>
        public VillageSnapshot(int[] levels, long[] carry, DateTime lastCollectUtc)
            : this(levels, carry, lastCollectUtc, new DateTime?[VillageModel.BuildingCount])
        {
        }

        public VillageSnapshot(int[] levels, long[] carry, DateTime lastCollectUtc, DateTime?[] buildEnds)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            if (carry == null) throw new ArgumentNullException(nameof(carry));
            if (buildEnds == null) throw new ArgumentNullException(nameof(buildEnds));
            if (levels.Length != VillageModel.BuildingCount) throw new ArgumentException("levels length", nameof(levels));
            if (carry.Length != VillageModel.BuildingCount) throw new ArgumentException("carry length", nameof(carry));
            if (buildEnds.Length != VillageModel.BuildingCount) throw new ArgumentException("buildEnds length", nameof(buildEnds));
            _levels = (int[])levels.Clone();
            _carry = (long[])carry.Clone();
            _buildEnds = (DateTime?[])buildEnds.Clone();
            LastCollectUtc = lastCollectUtc;
        }

        public int Level(BuildingType type)
        {
            return _levels[(int)type];
        }

        public long Carry(BuildingType type)
        {
            return _carry[(int)type];
        }

        /// <summary>건설 종료 시각. 건설 중(또는 완료 대기)이 아니면 null.</summary>
        public DateTime? BuildEndUtc(BuildingType type)
        {
            return _buildEnds[(int)type];
        }

        /// <summary>
        /// 레벨이 0~최대 레벨, carry가 0~(초/시간 - 1), 건설 종료 시각이 있는 건물은 최대 레벨 미만이고
        /// 그런 건물 수가 동시 건설 한도 이하이면 true.
        /// </summary>
        public bool IsValid()
        {
            int building = 0;
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                if (_levels[i] < 0 || _levels[i] > EconomyTable.MaxBuildingLevel) return false;
                if (_carry[i] < 0 || _carry[i] >= EconomyTable.SecondsPerHour) return false;
                if (_buildEnds[i].HasValue)
                {
                    if (_levels[i] >= EconomyTable.MaxBuildingLevel) return false;
                    building++;
                }
            }

            return building <= EconomyTable.MaxConcurrentBuilds;
        }
    }
}
