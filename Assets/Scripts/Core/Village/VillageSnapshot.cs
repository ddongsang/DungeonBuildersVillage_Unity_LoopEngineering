using System;
using DBV.Core.Economy;

namespace DBV.Core.Village
{
    /// <summary>
    /// 마을 저장용 상태(docs/specs/_archive/village-economy.md §4.1): 건물별 레벨과 carry(시간당 생산을 초 단위로 나눈 나머지), 마지막 정산 시각.
    /// 원장 잔액은 담지 않는다(VillageSave가 따로 다룬다). 만들 때 배열을 복사하므로 바깥에서 바꿀 수 없다.
    /// </summary>
    public sealed class VillageSnapshot
    {
        private readonly int[] _levels;
        private readonly long[] _carry;

        public DateTime LastCollectUtc { get; }

        public VillageSnapshot(int[] levels, long[] carry, DateTime lastCollectUtc)
        {
            if (levels == null) throw new ArgumentNullException(nameof(levels));
            if (carry == null) throw new ArgumentNullException(nameof(carry));
            if (levels.Length != VillageModel.BuildingCount) throw new ArgumentException("levels length", nameof(levels));
            if (carry.Length != VillageModel.BuildingCount) throw new ArgumentException("carry length", nameof(carry));
            _levels = (int[])levels.Clone();
            _carry = (long[])carry.Clone();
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

        /// <summary>레벨이 0~최대 레벨, carry가 0~(초/시간 - 1)이면 true.</summary>
        public bool IsValid()
        {
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                if (_levels[i] < 0 || _levels[i] > EconomyTable.MaxBuildingLevel) return false;
                if (_carry[i] < 0 || _carry[i] >= EconomyTable.SecondsPerHour) return false;
            }

            return true;
        }
    }
}
