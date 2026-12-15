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
        public const long SecondsPerHour = 3600;

        // ---- 시작 자원 ----
        public static readonly Resources StartBalances = new Resources(50, 0, 0); // [임시] 시작 Wood 50

        // ---- 마을 ----
        // 레벨 표(ECONOMY.md 2절, [임시]). 인덱스 = 레벨 - 1. 비용은 그 레벨로 올리는 Wood 비용.
        // 처음에는 "생산 x1.5, 비용 x1.8"로 뽑았고 이후에는 이 표가 기준이다. 최대 레벨 = 표 길이.
        public static readonly long[] LumberYardProductionPerHour = { 75, 112, 168, 253, 379, 569, 854, 1281, 1922, 2883 }; // Wood
        public static readonly long[] LumberYardLevelCostWood = { 20, 36, 65, 117, 210, 378, 681, 1225, 2204, 3968 };
        public static readonly long[] QuarryProductionPerHour = { 50, 75, 112, 168, 253, 379, 569, 854, 1281, 1922 };      // Stone
        public static readonly long[] QuarryLevelCostWood = { 30, 54, 97, 175, 315, 567, 1021, 1837, 3306, 5951 };

        /// <summary>건물 최대 레벨 = 레벨 표 길이. 표 길이가 두 건물에서 같아야 한다(테스트가 확인).</summary>
        public static int MaxBuildingLevel => LumberYardProductionPerHour.Length;

        // 건설 시간(ECONOMY.md 2절 "건설 시간", [임시]). 인덱스 = 올리는 레벨 - 1, 단위 초. 두 건물이 같은 표를 쓴다.
        public static readonly long[] BuildSeconds = { 60, 300, 900, 1800, 3600, 7200, 14400, 28800, 43200, 86400 };

        /// <summary>동시에 건설(건설 중 또는 완료 대기)할 수 있는 건물 수 [임시].</summary>
        public const int MaxConcurrentBuilds = 2;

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
            { "hook_point", new ElementEconomy(new Resources(0, 5, 0), Resources.Zero) },
            // block_reset: 플레이어의 실수를 풀어 주는 안전장치라 배치 비용도 유지비도 0 (사람이 확정, docs/specs/_archive/m4-1-play-ux.md §4.2).
            { "block_reset", new ElementEconomy(Resources.Zero, Resources.Zero) }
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
        public const int MultiSimulationHorizonHours = 168; // [임시] 다중 던전 봇의 시뮬레이션 길이(docs/specs/multi-dungeon-economy.md Q4)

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

        // ---- 다중 던전(ECONOMY.md 3절, 5절 [임시]) ----
        public const int MaxDungeons = 3;                              // 저장해 운영할 수 있는 던전 수
        public const double MultiOptimalHoursPerDungeonMin = 2.0;      // N번째 던전 완성: N x 이 값 이상
        public const double MultiOptimalHoursPerDungeonMax = 6.0;      // N번째 던전 완성: N x 이 값 이하
        public const double MultiIdleDormantRatioMax = 0.20;           // 미만
    }
}
