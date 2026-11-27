using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>
    /// 내장 방 프리셋 (docs/specs/_archive/m5-3-room-preset.md §4.6). 크기와 배치는 모두 [임시]이고 내용은 사람 소유다.
    /// 새 항목은 RoomPresetValidator를 통과해야 한다(테스트가 전부 검사한다). 기존 항목 수치는 바꾸지 않는다.
    /// </summary>
    public static class RoomPresets
    {
        public const string EmptyId = "empty";
        public const string KeyDoorId = "key_door";
        public const string SwitchDoorId = "switch_door";
        public const string PushBlockId = "push_block";
        public const string GuardId = "guard";

        private static readonly IReadOnlyList<RoomPreset> Items = new List<RoomPreset>
        {
            Make(EmptyId, 9, 7),
            Make(KeyDoorId, 9, 7,
                Entity("e1", EntityType.KeySmall, 2, 3),
                new EntityData { Id = "e2", Type = EntityType.DoorLocked, Pos = new GridPos(6, 3), Params = new EntityParams { Lock = LockNames.KeySmall } }),
            Make(SwitchDoorId, 9, 7,
                new EntityData { Id = "e1", Type = EntityType.Switch, Pos = new GridPos(2, 3), Params = new EntityParams { Targets = new List<string> { "e2" } } },
                Entity("e2", EntityType.DoorSwitch, 6, 3)),
            Make(PushBlockId, 9, 7,
                Entity("e1", EntityType.PushBlock, 3, 3),
                Entity("e2", EntityType.BlockReset, 6, 1)),
            Make(GuardId, 9, 7,
                Entity("e1", EntityType.EnemyBasic, 3, 2),
                Entity("e2", EntityType.EnemyBasic, 5, 4))
        }.AsReadOnly();

        /// <summary>내장 프리셋(순서 고정). 목록 앞쪽이 기본 선택이다.</summary>
        public static IReadOnlyList<RoomPreset> BuiltIn
        {
            get { return Items; }
        }

        public static bool TryGet(string id, out RoomPreset preset)
        {
            if (id != null)
            {
                foreach (RoomPreset p in Items)
                {
                    if (string.Equals(p.Id, id, StringComparison.Ordinal))
                    {
                        preset = p;
                        return true;
                    }
                }
            }

            preset = null;
            return false;
        }

        private static EntityData Entity(string id, EntityType type, int x, int y)
        {
            return new EntityData { Id = id, Type = type, Pos = new GridPos(x, y) };
        }

        private static RoomPreset Make(string id, int w, int h, params EntityData[] entities)
        {
            var tiles = new List<string>();
            string wall = new string(TileLegend.Wall, w);
            string mid = TileLegend.Wall + new string(TileLegend.Floor, w - 2) + TileLegend.Wall;
            for (int y = 0; y < h; y++)
            {
                tiles.Add(y == 0 || y == h - 1 ? wall : mid);
            }

            return new RoomPreset
            {
                Id = id,
                IsBuiltIn = true,
                Room = new RoomData
                {
                    Id = id,
                    Size = new GridSize(w, h),
                    Tiles = tiles,
                    Entities = new List<EntityData>(entities)
                }
            };
        }
    }
}
