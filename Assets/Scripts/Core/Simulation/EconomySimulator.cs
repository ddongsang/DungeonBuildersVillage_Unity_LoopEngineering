using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Simulation
{
    public enum BotKind
    {
        Optimal,
        Idle,
        Wasteful
    }

    public readonly struct CurvePoint
    {
        public readonly int Minute;
        public readonly Resources Balances;

        public CurvePoint(int minute, Resources balances)
        {
            Minute = minute;
            Balances = balances;
        }
    }

    public sealed class BotRun
    {
        public BotKind Kind;
        public bool DungeonCompleted;
        public int CompletedAtMinute;
        public double DormantRatio;          // 던전이 없거나 완성 직후면 0
        public double ConsumptionRatio;      // Wood+Stone 지출 / Wood+Stone 총 생산
        public long WoodStoneProduced;
        public long WoodStoneSpent;
        public int EndMinute;
        public int LumberYardLevel;
        public int QuarryLevel;
        public int BuildsStarted;            // 시작한 건설/업그레이드 수(원장의 건설/업그레이드 차감 횟수). 완료 수는 두 레벨의 합
        public bool Conserved;              // Ledger 보존 법칙 점검 결과
        public bool DeadlockFree;            // 건물이 하나라도 있는 모든 행동 시점에서 교착이 없었는가
        public List<CurvePoint> Curve = new List<CurvePoint>();
    }

    public sealed class RangeCheck
    {
        public string Name;
        public bool Passed;
        public bool Judged = true;           // false이면 값만 리포트하고 통과/실패 판정에서 제외
        public string Detail;
    }

    /// <summary>ManualClock으로 빨리감기하는 경제 시뮬레이터. 같은 입력이면 항상 같은 결과.</summary>
    public sealed class EconomySimulator
    {
        private readonly DungeonData _dungeon;
        private readonly DungeonCostResult _costs;

        public EconomySimulator()
        {
            _dungeon = FirstDungeonFactory.Create();
            _costs = DungeonCosts.Calculate(_dungeon);
        }

        public DungeonCostResult FirstDungeonCosts => _costs;

        public BotRun Run(BotKind kind)
        {
            var clock = new ManualClock(EconomyTable.SimulationStartUtc);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var village = new VillageModel(ledger, clock);
            DungeonOperation operation = null;
            var run = new BotRun { Kind = kind, DeadlockFree = true };

            int horizon = EconomyTable.SimulationHorizonHours * 60;
            int step = EconomyTable.SimulationStepMinutes;
            int lastMinute = 0;

            for (int minute = 0; minute <= horizon; minute += step)
            {
                if (minute > 0) clock.Advance(TimeSpan.FromMinutes(step));
                lastMinute = minute;

                if (ShouldAct(kind, minute))
                {
                    village.Collect();
                    CompleteReady(village);
                    if (operation != null)
                    {
                        operation.Settle();
                        if (operation.State == OperationState.Dormant) operation.Resume();
                    }

                    if (kind == BotKind.Wasteful)
                    {
                        BuyEverything(village);
                    }
                    else if (run.DungeonCompleted && kind == BotKind.Idle)
                    {
                        // 방치 봇도 완성 후 접속 때 구매 가능한 업그레이드를 모두 산다(명세 4절).
                        BuyEverything(village);
                    }
                    else if (!run.DungeonCompleted)
                    {
                        if (TryOptimalPurchases(village, ledger, _costs.Build))
                        {
                            run.DungeonCompleted = true;
                            run.CompletedAtMinute = minute;
                            operation = new DungeonOperation(ledger, clock, _costs.UpkeepPerHour, _costs.IncomePerHour);
                        }
                    }
                }

                bool anyBuilding = village.Level(BuildingType.LumberYard) > 0 || village.Level(BuildingType.Quarry) > 0;
                if (anyBuilding && !village.CanEventuallyAfford()) run.DeadlockFree = false;

                if (minute % 60 == 0) run.Curve.Add(new CurvePoint(minute, ledger.Balances));
                if (kind == BotKind.Optimal && run.DungeonCompleted) break;
            }

            if (run.Curve.Count == 0 || run.Curve[run.Curve.Count - 1].Minute != lastMinute)
            {
                run.Curve.Add(new CurvePoint(lastMinute, ledger.Balances));
            }

            run.EndMinute = lastMinute;
            run.LumberYardLevel = village.Level(BuildingType.LumberYard);
            run.QuarryLevel = village.Level(BuildingType.Quarry);
            Summarize(run, ledger, operation);
            run.Conserved = ledger.VerifyConservation();
            return run;
        }

        private static bool ShouldAct(BotKind kind, int minute)
        {
            switch (kind)
            {
                case BotKind.Optimal: return true;
                case BotKind.Idle: return minute % (EconomyTable.IdleBotVisitIntervalHours * 60) == 0;
                case BotKind.Wasteful: return minute % (EconomyTable.WastefulBotVisitIntervalHours * 60) == 0;
                default: return false;
            }
        }

        /// <summary>봇이 행동할 때 완료 대기(Ready)인 건물을 모두 완료한다(수령 포함, docs/specs/_archive/village-build-time.md §4.4).</summary>
        internal static void CompleteReady(VillageModel village)
        {
            for (int i = 0; i < VillageModel.BuildingCount; i++)
            {
                Resources ignored;
                village.TryCompleteBuild((BuildingType)i, out ignored);
            }
        }

        /// <summary>
        /// 최적 봇 규칙 1~4(목표 던전의 건설 비용 기준). 던전을 완성하면 true. 다중 던전 봇도 같이 쓴다.
        /// 건설 슬롯이 하나라 한 번의 행동에 마을 건설은 최대 하나만 시작한다.
        /// </summary>
        internal static bool TryOptimalPurchases(VillageModel village, ILedger ledger, Resources buildCost)
        {
            if (village.Level(BuildingType.LumberYard) == 0) village.TryStartBuild(BuildingType.LumberYard);
            if (village.Level(BuildingType.Quarry) == 0) village.TryStartBuild(BuildingType.Quarry);

            if (ledger.TryDebit(buildCost, Reasons.DungeonBuild)) return true;

            TryUpgradeTowardDungeon(village, ledger, buildCost);
            return false;
        }

        /// <summary>규칙 4: 부족 시간이 더 긴 자원의 건물을, 투자 회수 시간이 그 부족 시간보다 짧을 때만 업그레이드.</summary>
        private static bool TryUpgradeTowardDungeon(VillageModel village, ILedger ledger, Resources buildCost)
        {
            Resources balance = ledger.Balances;
            long deficitW = Math.Max(0, buildCost.Wood - balance.Wood);
            long deficitS = Math.Max(0, buildCost.Stone - balance.Stone);
            long rateW = village.CurrentProductionPerHour(BuildingType.LumberYard);
            long rateS = village.CurrentProductionPerHour(BuildingType.Quarry);
            if (rateW == 0 || rateS == 0) return false;
            if (deficitW == 0 && deficitS == 0) return false;

            // 부족 시간 = 부족분 / 생산. 교차 곱으로 정수 비교(같으면 Wood).
            bool woodLonger = deficitW * rateS >= deficitS * rateW;
            BuildingType target = woodLonger ? BuildingType.LumberYard : BuildingType.Quarry;
            if (village.IsMaxLevel(target)) return false;

            Resources cost = village.NextLevelCost(target);
            if (!ledger.Balances.Covers(cost)) return false;

            int level = village.Level(target);
            long delta = VillageModel.ProductionPerHour(target, level + 1) - VillageModel.ProductionPerHour(target, level);
            long deficit = woodLonger ? deficitW : deficitS;
            long rate = woodLonger ? rateW : rateS;
            long costScalar = cost.Wood + cost.Stone;

            // 비용 / 생산 증가분 < 부족분 / 생산
            if (costScalar * rate >= deficit * delta) return false;
            return village.TryStartBuild(target);
        }

        /// <summary>
        /// 살 수 있는 마을 건설을 시작한다. 슬롯이 하나라 한 번에 하나다: 레벨이 낮은 건물을 먼저 시도한다(같으면 벌목장).
        /// 늘 벌목장만 올리면 석재가 굶는 봇이 되어 버리므로 순서를 정한다(docs/specs/_archive/village-build-time.md §4.4).
        /// </summary>
        internal static void BuyEverything(VillageModel village)
        {
            bool lumberFirst = village.Level(BuildingType.LumberYard) <= village.Level(BuildingType.Quarry);
            BuildingType first = lumberFirst ? BuildingType.LumberYard : BuildingType.Quarry;
            BuildingType second = lumberFirst ? BuildingType.Quarry : BuildingType.LumberYard;
            if (!village.TryStartBuild(first)) village.TryStartBuild(second);
        }

        private static void Summarize(BotRun run, Ledger ledger, DungeonOperation operation)
        {
            long produced = 0;
            long spent = 0;
            int started = 0;
            IReadOnlyList<LedgerTransaction> tx = ledger.Transactions;
            for (int i = 0; i < tx.Count; i++)
            {
                LedgerTransaction t = tx[i];
                if (t.Kind == TransactionKind.Credit && t.Reason == Reasons.VillageCollect)
                {
                    produced += t.Amount.Wood + t.Amount.Stone;
                }
                else if (t.Kind == TransactionKind.Debit)
                {
                    spent += t.Amount.Wood + t.Amount.Stone;
                    if (t.Reason == Reasons.VillageBuild || t.Reason == Reasons.VillageUpgrade) started++;
                }
            }

            run.BuildsStarted = started;
            run.WoodStoneProduced = produced;
            run.WoodStoneSpent = spent;
            run.ConsumptionRatio = produced == 0 ? 0.0 : (double)spent / produced;

            run.DormantRatio = 0.0;
            if (operation != null && run.EndMinute > run.CompletedAtMinute)
            {
                double window = (run.EndMinute - run.CompletedAtMinute) * (double)TimeSpan.TicksPerMinute;
                run.DormantRatio = operation.DormantDuration().Ticks / window;
            }
        }

        public List<BotRun> RunAll()
        {
            return new List<BotRun>
            {
                Run(BotKind.Optimal),
                Run(BotKind.Idle),
                Run(BotKind.Wasteful)
            };
        }

        /// <summary>ECONOMY.md 5절 허용 범위 판정. 수치를 고치지 않고 측정값을 그대로 판정한다.</summary>
        public static List<RangeCheck> Judge(IList<BotRun> runs)
        {
            var checks = new List<RangeCheck>();
            foreach (BotRun run in runs)
            {
                if (run.Kind == BotKind.Optimal)
                {
                    double hours = run.CompletedAtMinute / 60.0;
                    bool ok = run.DungeonCompleted
                        && hours >= EconomyTable.OptimalCompletionMinHours
                        && hours <= EconomyTable.OptimalCompletionMaxHours;
                    checks.Add(new RangeCheck
                    {
                        Name = "optimal.first_dungeon_hours",
                        Passed = ok,
                        Detail = run.DungeonCompleted ? Fmt(hours) + "h" : "not completed"
                    });
                }

                if (run.Kind == BotKind.Idle)
                {
                    bool ok = run.DungeonCompleted && run.DormantRatio < EconomyTable.IdleDormantRatioMax;
                    checks.Add(new RangeCheck
                    {
                        Name = "idle.dormant_ratio",
                        Passed = ok,
                        Detail = run.DungeonCompleted ? Fmt(run.DormantRatio) : "not completed"
                    });
                }

                // 최적 봇만 판정한다. 낭비 봇은 던전 확장 싱크 도입 전까지, 방치 봇은 건설 시간 아래에서 접속당 건물당 하나만 올릴 수 있어서(P-V-2, 2026-12-15 결정) 값만 남긴다.
                checks.Add(new RangeCheck
                {
                    Name = run.Kind.ToString().ToLowerInvariant() + ".consumption_ratio",
                    Passed = run.ConsumptionRatio >= EconomyTable.ConsumptionRatioMin,
                    Judged = run.Kind == BotKind.Optimal,
                    Detail = Fmt(run.ConsumptionRatio)
                });
            }

            return checks;
        }

        /// <summary>판정 대상(Judged) 항목이 모두 통과했는가.</summary>
        public static bool AllJudgedPassed(IList<RangeCheck> checks)
        {
            foreach (RangeCheck c in checks)
            {
                if (c.Judged && !c.Passed) return false;
            }

            return true;
        }

        private static string Fmt(double v)
        {
            return v.ToString("F4", CultureInfo.InvariantCulture);
        }

        /// <summary>CSV 문자열 리포트: 시간대별 자원 곡선, 요약, 허용 범위 판정.</summary>
        public string BuildReport(IList<BotRun> runs)
        {
            var sb = new StringBuilder();
            sb.Append("# curve (bank balances at the hour mark)\n");
            sb.Append("bot,hour,wood,stone,gold\n");
            foreach (BotRun run in runs)
            {
                foreach (CurvePoint p in run.Curve)
                {
                    sb.Append(run.Kind).Append(',')
                      .Append(Fmt(p.Minute / 60.0)).Append(',')
                      .Append(p.Balances.Wood).Append(',')
                      .Append(p.Balances.Stone).Append(',')
                      .Append(p.Balances.Gold).Append('\n');
                }
            }

            sb.Append("# summary\n");
            sb.Append("bot,completed,completed_minute,dormant_ratio,consumption_ratio,produced_ws,spent_ws,lumber_level,quarry_level,builds_started\n");
            foreach (BotRun run in runs)
            {
                sb.Append(run.Kind).Append(',')
                  .Append(run.DungeonCompleted ? "yes" : "no").Append(',')
                  .Append(run.DungeonCompleted ? run.CompletedAtMinute.ToString(CultureInfo.InvariantCulture) : "-").Append(',')
                  .Append(Fmt(run.DormantRatio)).Append(',')
                  .Append(Fmt(run.ConsumptionRatio)).Append(',')
                  .Append(run.WoodStoneProduced).Append(',')
                  .Append(run.WoodStoneSpent).Append(',')
                  .Append(run.LumberYardLevel).Append(',')
                  .Append(run.QuarryLevel).Append(',')
                  .Append(run.BuildsStarted).Append('\n');
            }

            sb.Append("# range checks\n");
            sb.Append("check,result,value\n");
            foreach (RangeCheck c in Judge(runs))
            {
                string result = !c.Judged ? "INFO" : (c.Passed ? "PASS" : "FAIL");
                sb.Append(c.Name).Append(',').Append(result).Append(',').Append(c.Detail).Append('\n');
            }

            return sb.ToString();
        }
    }
}
