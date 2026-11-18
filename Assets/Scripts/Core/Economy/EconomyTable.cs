using System;
using System.Collections.Generic;

namespace DBV.Core.Economy
{
    /// <summary>한 요소(방, 엔티티)의 건설 비용과 시간당 유지비.</summary>
    public readonly struct ElementEconomy
    {
        public readonly Resources Build;
        public readonly Resources UpkeepPerHour;

        public ElementEconomy(Resources build, Resources upkeepPerHour)
        {
            Build = build;
            UpkeepPerHour = upkeepPerHour;
        }
    }

    /// <summary>거래 사유 문자열. 시뮬레이터가 생산/지출을 구분하는 데 쓴다.</summary>
    public static class Reasons
    {
        public const string VillageCollect = "village:collect";
        public const string VillageBuild = "village:build";
        public const string VillageUpgrade = "village:upgrade";
        public const string DungeonBuild = "dungeon:build";
        public const string DungeonUpkeep = "dungeon:upkeep";
        public const string DungeonIncome = "dungeon:income";
        public const string DungeonResume = "dungeon:resume";
    }

    /// <summary>
    /// 모든 경제 수치의 단일 정의(docs/design/ECONOMY.md). 전부 [임시]. 다른 코드에 숫자를 쓰지 않는다.
    /// </summary>
    public static class EconomyTable
    {
        // ---- 시간 ----
        public const int OfflineCapHours = 24;           // [임시] 생산과 정산 양쪽의 오프라인 상한
        public const int MaxBuildingLevel = 10;          // [임시]
        public const long SecondsPerHour = 3600;

        // ---- 시작 자원 ----
        public static readonly Resources StartBalances = new Resources(50, 0, 0); // [임시] 시작 Wood 50

        // ---- 마을 ----
        public const long LumberYardBaseProductionPerHour = 75;  // Wood, Lv1
        public const long QuarryBaseProductionPerHour = 50;      // Stone, Lv1
        public const long ProductionGrowthNumerator = 3;         // 레벨당 x1.5 = 3/2
        public const long ProductionGrowthDenominator = 2;
        public static readonly Resources LumberYardBaseCost = new Resources(20, 0, 0);
        public static readonly Resources QuarryBaseCost = new Resources(30, 0, 0);
        public const long CostGrowthNumerator = 18;              // 레벨당 x1.8 = 18/10
        public const long CostGrowthDenominator = 10;

        // ---- 던전 ----
        public const string RoomKey = "room";
        public static readonly Resources DungeonIncomePerRoomPerHour = new Resources(0, 0, 2); // [임시]

        private static readonly Dictionary<string, ElementEconomy> Elements = new Dictionary<string, ElementEconomy>
        {
            { RoomKey, new ElementEconomy(new Resources(50, 30, 0), new Resources(0, 2, 0)) },
            { "door_locked", new ElementEconomy(new Resources(0, 5, 0), Resources.Zero) },
            { "key_small", new ElementEconomy(new Resources(5, 0, 0), Resources.Zero) },
            { "switch", new ElementEconomy(new Resources(0, 8, 0), Resources.Zero) },
            { "enemy_basic", new ElementEconomy(new Resources(10, 0, 0), new Resources(1, 0, 0)) },
            { "boss", new ElementEconomy(new Resources(0, 100, 0), new Resources(0, 5, 0)) },
            { "door_switch", new ElementEconomy(new Resources(0, 5, 0), Resources.Zero) },
            { "key_boss", new ElementEconomy(new Resources(15, 0, 0), Resources.Zero) },
            { "push_block", new ElementEconomy(new Resources(0, 3, 0), Resources.Zero) },
            { "bomb_wall", new ElementEconomy(new Resources(0, 5, 0), Resources.Zero) },
            { "item_bomb", new ElementEconomy(new Resources(20, 0, 0), Resources.Zero) },
            { "hook_point", new ElementEconomy(new Resources(0, 5, 0), Resources.Zero) }
        };

        /// <summary>요소 이름(방은 RoomKey, 엔티티는 snake_case type)의 비용. 표에 없으면 false.</summary>
        public static bool TryGetElement(string key, out ElementEconomy element)
        {
            return Elements.TryGetValue(key, out element);
        }

        // ---- 시뮬레이터 ----
        public static readonly DateTime SimulationStartUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public const int SimulationStepMinutes = 1;
        public const int SimulationHorizonHours = 72;
        public const int IdleBotVisitIntervalHours = 24;
        public const int WastefulBotVisitIntervalHours = 1;

        /// <summary>첫 던전 구성(ECONOMY.md 3절): (요소 이름, 개수). 방 5개는 RoomKey.</summary>
        public static readonly KeyValuePair<string, int>[] FirstDungeon =
        {
            new KeyValuePair<string, int>(RoomKey, 5),
            new KeyValuePair<string, int>("door_locked", 2),
            new KeyValuePair<string, int>("key_small", 2),
            new KeyValuePair<string, int>("switch", 1),
            new KeyValuePair<string, int>("door_switch", 1),
            new KeyValuePair<string, int>("enemy_basic", 2),
            new KeyValuePair<string, int>("boss", 1)
        };

        // ---- 허용 범위(ECONOMY.md 5절). 에이전트는 바꾸지 않는다 ----
        public const double OptimalCompletionMinHours = 2.0;
        public const double OptimalCompletionMaxHours = 6.0;
        public const double IdleDormantRatioMax = 0.20;      // 미만
        public const double ConsumptionRatioMin = 0.30;      // 이상
    }
}
