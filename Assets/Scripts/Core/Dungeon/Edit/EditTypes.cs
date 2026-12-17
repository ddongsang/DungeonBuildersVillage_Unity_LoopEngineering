using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>편집 명령이 거부된 이유. docs/specs/_archive/m5-editor.md §4.1.</summary>
    public enum EditError
    {
        None = 0,
        UnknownRoom,
        UnknownEntity,
        OutOfRange,
        TooManyRooms,
        TooManyEntities,
        InvalidTile,
        Occupied,
        ReservedCell,
        NotFloor,
        UnsupportedType,
        InvalidParam,
        RoomHasStartOrGoal,
        InvalidName,
        NothingToUndo,
        NothingToRedo,
        NothingToErase,
        InvalidDungeon,
        InvalidLayout,
        LimitReached,
        /// <summary>block_reset은 밀기 블록의 초기 칸과 상하좌우로 인접할 수 없다(반대로 블록을 기둥 옆에 놓는 것도).</summary>
        AdjacentBlockAndReset,

        /// <summary>프리셋 id가 없다(null 포함). docs/specs/_archive/m5-3-room-preset.md §4.8.</summary>
        UnknownPreset,

        /// <summary>프리셋이 RoomPresetValidator를 통과하지 못했다.</summary>
        InvalidPreset,

        /// <summary>덮어쓸 방의 칸이 링크 끝점으로 쓰인다.</summary>
        RoomHasLinks,

        /// <summary>덮어쓸 방의 스위치가 다른 방 엔티티를 가리키거나, 다른 방의 스위치가 이 방 엔티티를 가리킨다.</summary>
        RoomHasExternalTargets,

        /// <summary>방 컨셉 값이 stone/forest/water가 아니다(docs/specs/_archive/combat-and-look.md §4.4).</summary>
        InvalidTheme
    }

    /// <summary>편집 명령 결과. 실패하면 상태는 바뀌지 않는다. NewId는 AddRoom/PlaceEntity가 만든 id, AutoLinkedId는 PlaceEntity가 자동으로 짝지은 상대 id(없으면 null).</summary>
    public sealed class EditResult
    {
        public bool Ok { get; private set; }
        public EditError Error { get; private set; }
        public string NewId { get; private set; }
        public string AutoLinkedId { get; private set; }

        public static EditResult Success(string newId = null, string autoLinkedId = null)
        {
            return new EditResult { Ok = true, Error = EditError.None, NewId = newId, AutoLinkedId = autoLinkedId };
        }

        public static EditResult Fail(EditError error)
        {
            return new EditResult { Ok = false, Error = error };
        }

        public override string ToString()
        {
            return Ok ? "Ok" : Error.ToString();
        }
    }

    /// <summary>에디터가 놓을 수 있는 엔티티 종류. 솔버가 지원하는 것만(Unknown과 HookPoint 제외).</summary>
    public static class EditorPalette
    {
        public static readonly IReadOnlyList<EntityType> Allowed = new List<EntityType>
        {
            EntityType.KeySmall,
            EntityType.KeyBoss,
            EntityType.DoorLocked,
            EntityType.Switch,
            EntityType.DoorSwitch,
            EntityType.PushBlock,
            EntityType.BombWall,
            EntityType.ItemBomb,
            EntityType.EnemyBasic,
            EntityType.Boss,
            EntityType.BlockReset
        }.AsReadOnly();

        public static bool IsAllowed(EntityType type)
        {
            foreach (EntityType t in Allowed)
            {
                if (t == type)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>DungeonData 깊은 복사.</summary>
    internal static class DungeonClone
    {
        public static DungeonData Copy(DungeonData d)
        {
            if (d == null)
            {
                return null;
            }

            var c = new DungeonData
            {
                SchemaVersion = d.SchemaVersion,
                Id = d.Id,
                Name = d.Name,
                Author = d.Author == null ? null : new AuthorData { Id = d.Author.Id, Name = d.Author.Name },
                Start = CopyEndpoint(d.Start),
                Goal = d.Goal == null ? null : new GoalData { Room = d.Goal.Room, Pos = d.Goal.Pos, Type = d.Goal.Type }
            };

            if (d.Rooms != null)
            {
                c.Rooms = new List<RoomData>();
                foreach (RoomData r in d.Rooms)
                {
                    c.Rooms.Add(CopyRoom(r));
                }
            }

            if (d.Links != null)
            {
                c.Links = new List<LinkData>();
                foreach (LinkData l in d.Links)
                {
                    c.Links.Add(l == null ? null : new LinkData { From = CopyEndpoint(l.From), To = CopyEndpoint(l.To), OneWay = l.OneWay });
                }
            }

            return c;
        }

        private static EndpointData CopyEndpoint(EndpointData e)
        {
            return e == null ? null : new EndpointData { Room = e.Room, Pos = e.Pos };
        }

        internal static RoomData CopyRoom(RoomData r)
        {
            if (r == null)
            {
                return null;
            }

            var c = new RoomData
            {
                Id = r.Id,
                Size = r.Size,
                Layout = r.Layout == null ? null : new LayoutData(r.Layout.X, r.Layout.Y),
                Theme = r.Theme
            };
            if (r.Tiles != null)
            {
                c.Tiles = new List<string>(r.Tiles);
            }

            if (r.Entities != null)
            {
                c.Entities = new List<EntityData>();
                foreach (EntityData e in r.Entities)
                {
                    c.Entities.Add(CopyEntity(e));
                }
            }

            return c;
        }

        private static EntityData CopyEntity(EntityData e)
        {
            if (e == null)
            {
                return null;
            }

            EntityParams p = null;
            if (e.Params != null)
            {
                p = new EntityParams
                {
                    Lock = e.Params.Lock,
                    Targets = e.Params.Targets == null ? null : new List<string>(e.Params.Targets)
                };
            }

            return new EntityData { Id = e.Id, Type = e.Type, Pos = e.Pos, Facing = e.Facing, Params = p };
        }
    }
}
