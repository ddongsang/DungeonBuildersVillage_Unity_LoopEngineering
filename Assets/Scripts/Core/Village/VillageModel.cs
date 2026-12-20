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

    /// <summary>건설 상태(docs/specs/_archive/village-build-time.md §4.2). Ready는 시간이 끝나 눌러서 완료하기를 기다리는 상태.</summary>
    public enum BuildPhase
    {
        None = 0,
        Building = 1,
        Ready = 2
    }

    /// <summary>
    /// 최소 마을: 건물 종류당 1개, 레벨 0(미건설)~최대. 생산은 Collect 때 IClock 경과 시간으로 정산한다.
    /// 건설/업그레이드는 시간이 걸린다: TryStartBuild(비용 선결제) → 시간 경과 → TryCompleteBuild(수령 후 레벨 +1).
    /// 레벨은 완료 때만 바뀌므로 건설 중에는 이전 레벨(새 건물은 0)로 생산한다.
    /// </summary>
    public sealed class VillageModel
    {
        /// <summary>건물 종류 수(BuildingType 값 개수).</summary>
        public const int BuildingCount = 2;
        private readonly ILedger _ledger;
        private readonly IClock _clock;
        private readonly BuildTimeTable _buildTimes;
        private readonly int[] _levels = new int[BuildingCount];
        private readonly long[] _carry = new long[BuildingCount];
        private readonly DateTime?[] _buildEnd = new DateTime?[BuildingCount];
        private DateTime _lastCollect;

        /// <param name="buildTimes">건설 시간 표. 생략하면 EconomyTable 표. 즉시 표(Instant)는 시험 전용.</param>
        public VillageModel(ILedger ledger, IClock clock, BuildTimeTable buildTimes = null)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            _ledger = ledger;
            _clock = clock;
            _buildTimes = buildTimes ?? BuildTimeTable.Default;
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

            // 입금이 실패하면 상태를 그대로 둬서 생산분을 잃지 않는다.
            _ledger.Credit(produced, Reasons.VillageCollect);
            _lastCollect = nextLastCollect;
            Array.Copy(carry, _carry, BuildingCount);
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
            return new VillageSnapshot(_levels, _carry, _lastCollect, _buildEnd);
        }

        /// <summary>스냅샷으로 마을을 만든다. 값이 범위 밖이면 ArgumentException(VillageSnapshot.IsValid).</summary>
        public static VillageModel Restore(ILedger ledger, IClock clock, VillageSnapshot snapshot, BuildTimeTable buildTimes = null)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (!snapshot.IsValid()) throw new ArgumentException("snapshot out of range", nameof(snapshot));
            var model = new VillageModel(ledger, clock, buildTimes);
            for (int i = 0; i < BuildingCount; i++)
            {
                model._levels[i] = snapshot.Level((BuildingType)i);
                model._carry[i] = snapshot.Carry((BuildingType)i);
                model._buildEnd[i] = snapshot.BuildEndUtc((BuildingType)i);
            }

            model._lastCollect = snapshot.LastCollectUtc;
            return model;
        }

        // ---- 건설 (docs/specs/_archive/village-build-time.md §4.2) ----

        /// <summary>레벨 targetLevel(1 이상)로 올리는 기본 건설 시간(초, EconomyTable 표). 범위 밖이면 ArgumentOutOfRangeException.</summary>
        public static long BuildSeconds(BuildingType type, int targetLevel)
        {
            long[] table = EconomyTable.BuildSeconds;
            if (targetLevel < 1 || targetLevel > table.Length) throw new ArgumentOutOfRangeException(nameof(targetLevel));
            return table[targetLevel - 1];
        }

        public BuildPhase Phase(BuildingType type)
        {
            DateTime? end = _buildEnd[(int)type];
            if (!end.HasValue) return BuildPhase.None;
            return _clock.UtcNow < end.Value ? BuildPhase.Building : BuildPhase.Ready;
        }

        /// <summary>건설 종료 시각. 건설 중(또는 완료 대기)이 아니면 null.</summary>
        public DateTime? BuildEndUtc(BuildingType type)
        {
            return _buildEnd[(int)type];
        }

        /// <summary>Building이면 종료까지 남은 시간, 아니면 0.</summary>
        public TimeSpan BuildRemaining(BuildingType type)
        {
            DateTime? end = _buildEnd[(int)type];
            if (!end.HasValue) return TimeSpan.Zero;
            TimeSpan left = end.Value - _clock.UtcNow;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        /// <summary>건설 진행률 0~1. 건설 중이 아니면 0, Ready면 1. 시계가 시작보다 거꾸로 가도 0 아래로 내려가지 않는다.</summary>
        public double BuildProgress(BuildingType type)
        {
            DateTime? end = _buildEnd[(int)type];
            if (!end.HasValue) return 0.0;
            long total = _buildTimes.Seconds(Level(type) + 1) * TimeSpan.TicksPerSecond;
            if (_clock.UtcNow >= end.Value || total <= 0) return 1.0;
            long elapsed = total - (end.Value - _clock.UtcNow).Ticks;
            if (elapsed <= 0) return 0.0;
            return elapsed >= total ? 1.0 : (double)elapsed / total;
        }

        /// <summary>건설 중이거나 완료 대기인 건물 수가 동시 건설 한도 이상이면 true.</summary>
        public bool IsBuildSlotBusy
        {
            get
            {
                int count = 0;
                for (int i = 0; i < BuildingCount; i++)
                {
                    if (_buildEnd[i].HasValue) count++;
                }

                return count >= EconomyTable.MaxConcurrentBuilds;
            }
        }

        /// <summary>
        /// 지금 TryStartBuild가 성공하는지. TryStartBuild는 먼저 Collect하므로 잔액 + 미수령으로 판정한다.
        /// 최대 레벨이거나 슬롯이 차 있으면 false. 상태와 원장을 바꾸지 않는다.
        /// </summary>
        public bool CanStartBuild(BuildingType type)
        {
            if (IsMaxLevel(type) || IsBuildSlotBusy) return false;
            if (_buildEnd[(int)type].HasValue) return false; // 한 건물은 동시에 하나만(동시 건설 수가 2 이상이어도)
            return (_ledger.Balances + PendingProduction()).Covers(NextLevelCost(type));
        }

        /// <summary>
        /// 건설(레벨 0 에서 1) 또는 업그레이드를 시작한다. 조건(CanStartBuild)을 못 채우면 false이고 아무것도 바꾸지 않는다.
        /// 채우면 먼저 Collect한 뒤 비용을 내고 종료 시각을 정한다. 레벨은 그대로다.
        /// </summary>
        public bool TryStartBuild(BuildingType type)
        {
            if (!CanStartBuild(type)) return false;
            Collect();
            bool isBuild = Level(type) == 0;
            Resources cost = NextLevelCost(type);
            if (!_ledger.TryDebit(cost, isBuild ? Reasons.VillageBuild : Reasons.VillageUpgrade)) return false;
            long seconds = _buildTimes.Seconds(Level(type) + 1);
            _buildEnd[(int)type] = _clock.UtcNow.AddTicks(checked(seconds * TimeSpan.TicksPerSecond));
            return true;
        }

        public bool CanCompleteBuild(BuildingType type)
        {
            return Phase(type) == BuildPhase.Ready;
        }

        /// <summary>
        /// 완료 대기(Ready)인 건물을 완료한다: 먼저 이전 레벨 기준으로 Collect, 그다음 레벨 +1과 슬롯 해제.
        /// Ready가 아니면 false이고 아무것도 바꾸지 않는다. collected는 이때 수령한 양.
        /// </summary>
        public bool TryCompleteBuild(BuildingType type, out Resources collected)
        {
            collected = Resources.Zero;
            if (!CanCompleteBuild(type)) return false;
            collected = Collect();
            _levels[(int)type]++;
            _buildEnd[(int)type] = null;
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
