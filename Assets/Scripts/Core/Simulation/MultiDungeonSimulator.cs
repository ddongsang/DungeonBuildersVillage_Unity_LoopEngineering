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
    public enum MultiBotKind
    {
        /// <summary>매 분 행동하며 던전을 차례로 완성한다.</summary>
        Optimal,

        /// <summary>하루 한 번 접속한다.</summary>
        Idle
    }

    public sealed class MultiBotRun
    {
        public MultiBotKind Kind;
        public int Target;                                    // 지으려던 던전 수 N
        public int Built;                                     // 실제로 지은 수
        public List<int> CompletedMinutes = new List<int>();  // k번째 던전의 완성 시각(분)
        public List<double> DormantRatios = new List<double>(); // 던전별 휴면 비율(완성 시각 ~ 종료)
        public double DormantRatio;                           // 휴면 시간 합 / 운영 시간 합(운영 시간이 없으면 0)
        public double ConsumptionRatio;                       // Wood+Stone 지출 / 총 생산
        public int EndMinute;
        public long FinalGold;
        public bool Conserved;
        public bool DeadlockFree;
    }

    /// <summary>
    /// 다중 던전 경제 측정(docs/specs/multi-dungeon-economy.md §4.2~4.3). 모든 던전은 첫 던전과 같은 구성이고 우선순위는 지은 순서다.
    /// 구매 규칙은 기존 봇과 같은 것을 목표 비용만 바꿔 쓴다. 같은 입력이면 항상 같은 결과.
    /// </summary>
    public sealed class MultiDungeonSimulator
    {
        /// <summary>리포트가 훑는 던전 수의 범위(측정용 [임시]).</summary>
        public const int MeasureMaxDungeons = 5;

        private readonly DungeonCostResult _costs;

        public MultiDungeonSimulator()
        {
            _costs = DungeonCosts.Calculate(FirstDungeonFactory.Create());
        }

        public MultiBotRun Run(MultiBotKind kind, int n)
        {
            if (n < 1) throw new ArgumentOutOfRangeException(nameof(n));

            var clock = new ManualClock(EconomyTable.SimulationStartUtc);
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var village = new VillageModel(ledger, clock);
            var ops = new DungeonOperations(ledger, clock);
            var run = new MultiBotRun { Kind = kind, Target = n, DeadlockFree = true };

            int horizon = EconomyTable.MultiSimulationHorizonHours * 60;
            int step = EconomyTable.SimulationStepMinutes;
            int lastMinute = 0;

            for (int minute = 0; minute <= horizon; minute += step)
            {
                if (minute > 0) clock.Advance(TimeSpan.FromMinutes(step));
                lastMinute = minute;

                if (ShouldAct(kind, minute))
                {
                    village.Collect();
                    EconomySimulator.CompleteReady(village);
                    ops.SettleAll();
                    ResumeAll(ops);

                    if (run.Built < n)
                    {
                        // 한 번의 접속/행동에서 살 수 있는 만큼 연달아 짓는다.
                        while (run.Built < n && EconomySimulator.TryOptimalPurchases(village, ledger, _costs.Build))
                        {
                            run.Built++;
                            run.CompletedMinutes.Add(minute);
                            ops.Add("d" + run.Built.ToString(CultureInfo.InvariantCulture), _costs.UpkeepPerHour, _costs.IncomePerHour);
                        }
                    }
                    else if (kind == MultiBotKind.Idle)
                    {
                        EconomySimulator.BuyEverything(village);
                    }
                }

                bool anyBuilding = village.Level(BuildingType.LumberYard) > 0 || village.Level(BuildingType.Quarry) > 0;
                if (anyBuilding && !village.CanEventuallyAfford()) run.DeadlockFree = false;

                if (kind == MultiBotKind.Optimal && run.Built == n) break;
            }

            run.EndMinute = lastMinute;
            run.FinalGold = ledger.Balance(ResourceType.Gold);
            Summarize(run, ledger, ops);
            run.Conserved = ledger.VerifyConservation();
            return run;
        }

        private static bool ShouldAct(MultiBotKind kind, int minute)
        {
            return kind == MultiBotKind.Optimal || minute % (EconomyTable.IdleBotVisitIntervalHours * 60) == 0;
        }

        /// <summary>휴면 던전을 우선순위 순서로 재개해 본다(앞 던전이 먼저 자원을 받는다).</summary>
        private static void ResumeAll(DungeonOperations ops)
        {
            for (int i = 0; i < ops.Order.Count; i++)
            {
                DungeonOperation op = ops.Get(ops.Order[i]);
                if (op.State == OperationState.Dormant) op.Resume();
            }
        }

        private static void Summarize(MultiBotRun run, Ledger ledger, DungeonOperations ops)
        {
            long produced = 0;
            long spent = 0;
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
                }
            }

            run.ConsumptionRatio = produced == 0 ? 0.0 : (double)spent / produced;

            long dormantTicks = 0;
            long windowTicks = 0;
            for (int i = 0; i < run.CompletedMinutes.Count; i++)
            {
                double window = (run.EndMinute - run.CompletedMinutes[i]) * (double)TimeSpan.TicksPerMinute;
                DungeonOperation op = ops.Get(ops.Order[i]);
                long dormant = op.DormantDuration().Ticks;
                run.DormantRatios.Add(window > 0 ? dormant / window : 0.0);
                if (window > 0)
                {
                    dormantTicks += dormant;
                    windowTicks += (long)window;
                }
            }

            run.DormantRatio = windowTicks > 0 ? (double)dormantTicks / windowTicks : 0.0;
        }

        /// <summary>개수 한도(MaxDungeons)로 두 봇을 돌린다.</summary>
        public List<MultiBotRun> RunAtLimit()
        {
            return new List<MultiBotRun>
            {
                Run(MultiBotKind.Optimal, EconomyTable.MaxDungeons),
                Run(MultiBotKind.Idle, EconomyTable.MaxDungeons)
            };
        }

        /// <summary>
        /// ECONOMY.md 5절 다중 던전 허용 범위 판정. 수치를 고치지 않고 측정값을 그대로 판정한다.
        /// 소비 비율은 값만 남기고 판정에서 제외한다(확장 싱크 도입 전까지).
        /// </summary>
        public static List<RangeCheck> Judge(IList<MultiBotRun> runs)
        {
            var checks = new List<RangeCheck>();
            foreach (MultiBotRun run in runs)
            {
                if (run.Kind == MultiBotKind.Optimal)
                {
                    bool all = run.Built == run.Target;
                    double hours = all ? run.CompletedMinutes[run.Target - 1] / 60.0 : 0.0;
                    bool ok = all
                        && hours >= EconomyTable.MultiOptimalHoursPerDungeonMin * run.Target
                        && hours <= EconomyTable.MultiOptimalHoursPerDungeonMax * run.Target;
                    checks.Add(new RangeCheck
                    {
                        Name = "multi.optimal.last_dungeon_hours",
                        Passed = ok,
                        Detail = all ? Fmt(hours) + "h (n=" + run.Target + ")" : "built " + run.Built + " of " + run.Target
                    });
                }
                else
                {
                    bool all = run.Built == run.Target;
                    checks.Add(new RangeCheck
                    {
                        Name = "multi.idle.dormant_ratio",
                        Passed = all && run.DormantRatio < EconomyTable.MultiIdleDormantRatioMax,
                        Detail = all ? Fmt(run.DormantRatio) + " (n=" + run.Target + ")" : "built " + run.Built + " of " + run.Target
                    });
                }

                checks.Add(new RangeCheck
                {
                    Name = "multi." + run.Kind.ToString().ToLowerInvariant() + ".consumption_ratio",
                    Passed = run.ConsumptionRatio >= EconomyTable.ConsumptionRatioMin,
                    Judged = false,
                    Detail = Fmt(run.ConsumptionRatio)
                });
            }

            return checks;
        }

        /// <summary>N = 1..MeasureMaxDungeons × 두 봇의 측정 리포트와, 개수 한도에서의 범위 판정.</summary>
        public string BuildReport()
        {
            var sb = new StringBuilder();
            sb.Append("# multi-dungeon measurements (INFO) horizon_hours=")
              .Append(EconomyTable.MultiSimulationHorizonHours.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("bot,n,built,end_hours,completed_hours_each,dormant_ratio,dormant_ratio_each,consumption_ratio,final_gold,conserved,deadlock_free\n");
            for (int n = 1; n <= MeasureMaxDungeons; n++)
            {
                foreach (MultiBotKind kind in new[] { MultiBotKind.Optimal, MultiBotKind.Idle })
                {
                    MultiBotRun r = Run(kind, n);
                    sb.Append(kind).Append(',')
                      .Append(n).Append(',')
                      .Append(r.Built).Append(',')
                      .Append(Fmt(r.EndMinute / 60.0)).Append(',')
                      .Append(JoinHours(r.CompletedMinutes)).Append(',')
                      .Append(Fmt(r.DormantRatio)).Append(',')
                      .Append(JoinRatios(r.DormantRatios)).Append(',')
                      .Append(Fmt(r.ConsumptionRatio)).Append(',')
                      .Append(r.FinalGold).Append(',')
                      .Append(r.Conserved ? "yes" : "NO").Append(',')
                      .Append(r.DeadlockFree ? "yes" : "NO").Append('\n');
                }
            }

            sb.Append("# range checks at MaxDungeons=").Append(EconomyTable.MaxDungeons).Append('\n');
            sb.Append("check,result,value\n");
            foreach (RangeCheck c in Judge(RunAtLimit()))
            {
                string result = !c.Judged ? "INFO" : (c.Passed ? "PASS" : "FAIL");
                sb.Append(c.Name).Append(',').Append(result).Append(',').Append(c.Detail).Append('\n');
            }

            return sb.ToString();
        }

        private static string JoinHours(List<int> minutes)
        {
            if (minutes.Count == 0) return "-";
            var parts = new List<string>();
            foreach (int m in minutes) parts.Add(Fmt(m / 60.0));
            return string.Join(";", parts);
        }

        private static string JoinRatios(List<double> ratios)
        {
            if (ratios.Count == 0) return "-";
            var parts = new List<string>();
            foreach (double v in ratios) parts.Add(Fmt(v));
            return string.Join(";", parts);
        }

        private static string Fmt(double v)
        {
            return v.ToString("F4", CultureInfo.InvariantCulture);
        }
    }
}
