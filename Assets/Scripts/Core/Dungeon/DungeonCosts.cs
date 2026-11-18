using System;
using DBV.Core.Economy;

namespace DBV.Core.Dungeon
{
    public readonly struct DungeonCostResult
    {
        public readonly Resources Build;
        public readonly Resources UpkeepPerHour;
        public readonly Resources IncomePerHour;

        public DungeonCostResult(Resources build, Resources upkeepPerHour, Resources incomePerHour)
        {
            Build = build;
            UpkeepPerHour = upkeepPerHour;
            IncomePerHour = incomePerHour;
        }
    }

    /// <summary>던전 데이터에서 비용/유지비/수입을 계산한다. 파일에 적힌 값은 쓰지 않으며 요소 순서에 무관하다.</summary>
    public static class DungeonCosts
    {
        public static DungeonCostResult Calculate(DungeonData dungeon)
        {
            if (dungeon == null) throw new ArgumentNullException(nameof(dungeon));

            Resources build = Resources.Zero;
            Resources upkeep = Resources.Zero;
            int rooms = 0;

            if (dungeon.Rooms != null)
            {
                foreach (RoomData room in dungeon.Rooms)
                {
                    if (room == null) throw new ArgumentException("room must not be null");
                    rooms++;
                    Add(EconomyTable.RoomKey, ref build, ref upkeep);

                    if (room.Entities == null) continue;
                    foreach (EntityData entity in room.Entities)
                    {
                        if (entity == null) throw new ArgumentException("entity must not be null");
                        string name = EntityTypeNames.ToName(entity.Type);
                        if (name == null) throw new ArgumentException("unknown entity type: " + entity.Type);
                        Add(name, ref build, ref upkeep);
                    }
                }
            }

            Resources income = EconomyTable.DungeonIncomePerRoomPerHour * rooms;
            return new DungeonCostResult(build, upkeep, income);
        }

        private static void Add(string key, ref Resources build, ref Resources upkeep)
        {
            ElementEconomy e;
            if (!EconomyTable.TryGetElement(key, out e))
            {
                throw new ArgumentException("no cost defined for element: " + key);
            }

            build = build + e.Build;
            upkeep = upkeep + e.UpkeepPerHour;
        }
    }
}
