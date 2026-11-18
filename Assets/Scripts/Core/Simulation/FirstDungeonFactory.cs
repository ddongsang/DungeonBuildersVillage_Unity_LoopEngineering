using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Economy;

namespace DBV.Core.Simulation
{
    /// <summary>ECONOMY.md의 첫 던전 구성(EconomyTable.FirstDungeon)으로 비용 계산용 던전 데이터를 만든다. 퍼즐로서 풀리는지는 보장하지 않는다.</summary>
    public static class FirstDungeonFactory
    {
        public static DungeonData Create()
        {
            var rooms = new List<RoomData>();
            int roomCount = 0;
            foreach (KeyValuePair<string, int> e in EconomyTable.FirstDungeon)
            {
                if (e.Key == EconomyTable.RoomKey) roomCount = e.Value;
            }

            for (int i = 0; i < roomCount; i++)
            {
                rooms.Add(new RoomData
                {
                    Id = "r" + (i + 1),
                    Size = new GridSize(5, 5),
                    Tiles = new List<string> { ".....", ".....", ".....", ".....", "....." },
                    Entities = new List<EntityData>()
                });
            }

            int next = 0;
            foreach (KeyValuePair<string, int> e in EconomyTable.FirstDungeon)
            {
                if (e.Key == EconomyTable.RoomKey) continue;
                EntityType type;
                if (!EntityTypeNames.TryParse(e.Key, out type)) continue;
                for (int n = 0; n < e.Value; n++)
                {
                    RoomData room = rooms[next % rooms.Count];
                    room.Entities.Add(new EntityData
                    {
                        Id = "e" + (next + 1),
                        Type = type,
                        Pos = new GridPos(next % 5, 0)
                    });
                    next++;
                }
            }

            return new DungeonData
            {
                SchemaVersion = 1,
                Id = "first-dungeon",
                Name = "First Dungeon",
                Author = new AuthorData { Id = "sim", Name = "sim" },
                Rooms = rooms,
                Links = new List<LinkData>(),
                Start = new EndpointData { Room = "r1", Pos = new GridPos(0, 0) },
                Goal = new GoalData { Room = "r1", Pos = new GridPos(1, 0) }
            };
        }
    }
}
