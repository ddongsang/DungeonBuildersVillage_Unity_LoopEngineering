using System;
using DBV.Core.Common;
using DBV.Core.Economy;

namespace DBV.Core.Village
{
    public enum BuildingType
    {
        LumberYard = 0,
        Quarry = 1
    }

    /// <summary>최소 마을: 건물 종류당 1개, 레벨 0(미건설)~최대. 생산은 Collect 때 IClock 경과 시간으로 정산한다.</summary>
    public sealed class VillageModel
    {
        private const int BuildingCount = 2;
        private readonly ILedger _ledger;
        private readonly IClock _clock;
        private readonly int[] _levels = new int[BuildingCount];
        private readonly long[] _carry = new long[BuildingCount];
        private DateTime _lastCollect;

        public VillageModel(ILedger ledger, IClock clock)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            _ledger = ledger;
            _clock = clock;
            _lastCollect = clock.UtcNow;
        }

        public int Level(BuildingType type)
        {
            return _levels[(int)type];
        }

        public static ResourceType Output(BuildingType type)
        {
            return type == BuildingType.LumberYard ? ResourceType.Wood : ResourceType.Stone;
        }

        private static long BaseProduction(BuildingType type)
        {
            return type == BuildingType.LumberYard
                ? EconomyTable.LumberYardBaseProductionPerHour
                : EconomyTable.QuarryBaseProductionPerHour;
        }

        private static Resources BaseCost(BuildingType type)
        {
            return type == BuildingType.LumberYard ? EconomyTable.LumberYardBaseCost : EconomyTable.QuarryBaseCost;
        }

        private static long Pow(long b, int e)
        {
            long r = 1;
            for (int i = 0; i < e; i++) r = checked(r * b);
            return r;
        }

        /// <summary>시간당 생산 = floor(기본 x 3^(L-1) / 2^(L-1)). 레벨 0은 0.</summary>
        public static long ProductionPerHour(BuildingType type, int level)
        {
            if (level <= 0) return 0;
            long num = checked(BaseProduction(type) * Pow(EconomyTable.ProductionGrowthNumerator, level - 1));
            return num / Pow(EconomyTable.ProductionGrowthDenominator, level - 1);
        }

        /// <summary>레벨 targetLevel(1 이상)로 만드는 비용 = ceil(기본 x 18^(L-1) / 10^(L-1)).</summary>
        public static Resources LevelCost(BuildingType type, int targetLevel)
        {
            if (targetLevel < 1) throw new ArgumentOutOfRangeException(nameof(targetLevel));
            long num = Pow(EconomyTable.CostGrowthNumerator, targetLevel - 1);
            long den = Pow(EconomyTable.CostGrowthDenominator, targetLevel - 1);
            Resources b = BaseCost(type);
            return new Resources(CeilScale(b.Wood, num, den), CeilScale(b.Stone, num, den), CeilScale(b.Gold, num, den));
        }

        private static long CeilScale(long value, long num, long den)
        {
            long n = checked(value * num);
            return (n + den - 1) / den;
        }

        public bool IsMaxLevel(BuildingType type)
        {
            return Level(type) >= EconomyTable.MaxBuildingLevel;
        }

        /// <summary>다음 레벨의 비용. 최대 레벨이면 InvalidOperationException.</summary>
        public Resources NextLevelCost(BuildingType type)
        {
            if (IsMaxLevel(type)) throw new InvalidOperationException("already at max level");
            return LevelCost(type, Level(type) + 1);
        }

        public long CurrentProductionPerHour(BuildingType type)
        {
            return ProductionPerHour(type, Level(type));
        }

        /// <summary>
        /// 경과 시간(오프라인 상한 적용)만큼 생산을 정산해 Ledger에 입금한다. 시계가 거꾸로 가면 0.
        /// 분할 정산해도 총량이 같도록 나머지(carry)를 이월한다.
        /// </summary>
        public Resources Collect()
        {
            DateTime now = _clock.UtcNow;
            if (now <= _lastCollect) return Resources.Zero;

            long seconds = (now - _lastCollect).Ticks / TimeSpan.TicksPerSecond;
            long cap = EconomyTable.OfflineCapHours * EconomyTable.SecondsPerHour;
            if (seconds > cap)
            {
                seconds = cap;
                _lastCollect = now;
            }
            else
            {
                _lastCollect = _lastCollect.AddTicks(seconds * TimeSpan.TicksPerSecond);
            }

            if (seconds == 0) return Resources.Zero;

            Resources produced = Resources.Zero;
            for (int i = 0; i < BuildingCount; i++)
            {
                BuildingType type = (BuildingType)i;
                long rate = ProductionPerHour(type, _levels[i]);
                if (rate == 0) continue;
                long total = checked(_carry[i] + rate * seconds);
                long amount = total / EconomyTable.SecondsPerHour;
                _carry[i] = total % EconomyTable.SecondsPerHour;
                produced = produced + Resources.Of(Output(type), amount);
            }

            _ledger.Credit(produced, Reasons.VillageCollect);
            return produced;
        }

        /// <summary>건설(레벨 0 에서 1) 또는 업그레이드. 먼저 Collect한 뒤 비용을 낸다. 부족하거나 최대 레벨이면 false.</summary>
        public bool TryLevelUp(BuildingType type)
        {
            if (IsMaxLevel(type)) return false;
            Collect();
            bool isBuild = Level(type) == 0;
            Resources cost = NextLevelCost(type);
            if (!_ledger.TryDebit(cost, isBuild ? Reasons.VillageBuild : Reasons.VillageUpgrade)) return false;
            _levels[(int)type]++;
            return true;
        }

        /// <summary>
        /// 교착 점검: 최대 레벨이 아닌 건물 중 부족한 자원을 현재 생산으로 언젠가 채울 수 있는 것이 있거나,
        /// 살 수 있는 건물이 남아 있지 않으면 true. 비용에 쓰이는데 생산이 0인 자원이 부족하면 그 건물은 제외한다.
        /// </summary>
        public bool CanEventuallyAfford()
        {
            bool anyCandidate = false;
            Resources balance = _ledger.Balances;
            for (int i = 0; i < BuildingCount; i++)
            {
                BuildingType type = (BuildingType)i;
                if (IsMaxLevel(type)) continue;
                anyCandidate = true;
                Resources cost = NextLevelCost(type);
                if (CanCover(balance, cost)) return true;
            }

            return !anyCandidate;
        }

        private bool CanCover(Resources balance, Resources cost)
        {
            for (int r = 0; r < 3; r++)
            {
                ResourceType rt = (ResourceType)r;
                if (balance.Get(rt) >= cost.Get(rt)) continue;
                if (!HasProducer(rt)) return false;
            }

            return true;
        }

        private bool HasProducer(ResourceType rt)
        {
            for (int i = 0; i < BuildingCount; i++)
            {
                BuildingType type = (BuildingType)i;
                if (Output(type) == rt && _levels[i] > 0) return true;
            }

            return false;
        }
    }
}
