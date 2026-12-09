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
        /// <summary>건물 종류 수(BuildingType 값 개수).</summary>
        public const int BuildingCount = 2;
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

        private static long[] ProductionTable(BuildingType type)
        {
            return type == BuildingType.LumberYard
                ? EconomyTable.LumberYardProductionPerHour
                : EconomyTable.QuarryProductionPerHour;
        }

        private static long[] CostTable(BuildingType type)
        {
            return type == BuildingType.LumberYard
                ? EconomyTable.LumberYardLevelCostWood
                : EconomyTable.QuarryLevelCostWood;
        }

        /// <summary>시간당 생산(레벨 표 조회). 레벨 0은 0. 표 밖의 레벨은 ArgumentOutOfRangeException.</summary>
        public static long ProductionPerHour(BuildingType type, int level)
        {
            if (level == 0) return 0;
            long[] table = ProductionTable(type);
            if (level < 0 || level > table.Length) throw new ArgumentOutOfRangeException(nameof(level));
            return table[level - 1];
        }

        /// <summary>레벨 targetLevel(1 이상)로 만드는 Wood 비용(레벨 표 조회).</summary>
        public static Resources LevelCost(BuildingType type, int targetLevel)
        {
            long[] table = CostTable(type);
            if (targetLevel < 1 || targetLevel > table.Length) throw new ArgumentOutOfRangeException(nameof(targetLevel));
            return new Resources(table[targetLevel - 1], 0, 0);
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
            var carry = new long[BuildingCount];
            DateTime nextLastCollect;
            Resources produced = Compute(_clock.UtcNow, carry, out nextLastCollect);
            if (nextLastCollect == _lastCollect) return Resources.Zero;

            _lastCollect = nextLastCollect;
            Array.Copy(carry, _carry, BuildingCount);
            _ledger.Credit(produced, Reasons.VillageCollect);
            return produced;
        }

        /// <summary>지금 Collect하면 들어올 양. 상태와 원장을 바꾸지 않는다(docs/specs/_archive/village-economy.md §4.1).</summary>
        public Resources PendingProduction()
        {
            DateTime ignored;
            return Compute(_clock.UtcNow, new long[BuildingCount], out ignored);
        }

        /// <summary>
        /// Collect와 PendingProduction이 공유하는 계산. 상태를 바꾸지 않고 결과(생산량, 새 carry, 새 마지막 정산 시각)만 돌려준다.
        /// 정산할 것이 없으면 nextLastCollect는 지금의 마지막 정산 시각이고 carry는 지금 값 그대로다.
        /// </summary>
        private Resources Compute(DateTime now, long[] carry, out DateTime nextLastCollect)
        {
            Array.Copy(_carry, carry, BuildingCount);
            nextLastCollect = _lastCollect;
            if (now <= _lastCollect) return Resources.Zero;

            long seconds = (now - _lastCollect).Ticks / TimeSpan.TicksPerSecond;
            long cap = EconomyTable.OfflineCapHours * EconomyTable.SecondsPerHour;
            if (seconds > cap)
            {
                seconds = cap;
                nextLastCollect = now;
            }
            else
            {
                nextLastCollect = _lastCollect.AddTicks(seconds * TimeSpan.TicksPerSecond);
            }

            if (seconds == 0) return Resources.Zero;

            Resources produced = Resources.Zero;
            for (int i = 0; i < BuildingCount; i++)
            {
                BuildingType type = (BuildingType)i;
                long rate = ProductionPerHour(type, _levels[i]);
                if (rate == 0) continue;
                long total = checked(carry[i] + rate * seconds);
                long amount = total / EconomyTable.SecondsPerHour;
                carry[i] = total % EconomyTable.SecondsPerHour;
                produced = produced + Resources.Of(Output(type), amount);
            }

            return produced;
        }

        /// <summary>저장용 상태(레벨, carry, 마지막 정산 시각). 원장 잔액은 담지 않는다.</summary>
        public VillageSnapshot Snapshot()
        {
            return new VillageSnapshot(_levels, _carry, _lastCollect);
        }

        /// <summary>스냅샷으로 마을을 만든다. 값이 범위 밖이면 ArgumentException(VillageSnapshot.IsValid).</summary>
        public static VillageModel Restore(ILedger ledger, IClock clock, VillageSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!snapshot.IsValid()) throw new ArgumentException("snapshot out of range", nameof(snapshot));
            var model = new VillageModel(ledger, clock);
            for (int i = 0; i < BuildingCount; i++)
            {
                model._levels[i] = snapshot.Level((BuildingType)i);
                model._carry[i] = snapshot.Carry((BuildingType)i);
            }

            model._lastCollect = snapshot.LastCollectUtc;
            return model;
        }

        /// <summary>
        /// 지금 TryLevelUp이 성공하는지(docs/specs/_archive/village-economy.md §4.5). TryLevelUp은 먼저 Collect하므로 잔액 + 미수령으로 판정한다.
        /// 최대 레벨이면 false. 상태와 원장을 바꾸지 않는다.
        /// </summary>
        public bool CanLevelUp(BuildingType type)
        {
            if (IsMaxLevel(type)) return false;
            return (_ledger.Balances + PendingProduction()).Covers(NextLevelCost(type));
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
