using System.Collections.Generic;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 던전 데이터 모델 (docs/specs/DUNGEON_SCHEMA.md §1). 단순 데이터 컨테이너이고 규칙은 DungeonValidator가 가진다.
    /// cost/upkeep은 파일에 저장하지 않으므로 모델에도 두지 않는다.
    /// 외부에서 온 값은 신뢰하지 않는다: 컬렉션/참조 필드는 null일 수 있다.
    /// </summary>
    public sealed class DungeonData
    {
        public int SchemaVersion;
        public string Id;
        public string Name;
        public AuthorData Author;
        public List<RoomData> Rooms;
        public List<LinkData> Links;
        public EndpointData Start;
        public GoalData Goal;
    }

    public sealed class AuthorData
    {
        public string Id;
        public string Name;
    }

    public struct GridPos
    {
        public int X;
        public int Y;

        public GridPos(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    public struct GridSize
    {
        public int W;
        public int H;

        public GridSize(int w, int h)
        {
            W = w;
            H = h;
        }
    }

    public sealed class RoomData
    {
        public string Id;
        public GridSize Size;
        public List<string> Tiles;
        public List<EntityData> Entities;
    }

    /// <summary>엔티티 종류의 닫힌 목록. Unknown(0)은 "모르는 type"을 뜻하며 항상 거부된다.</summary>
    public enum EntityType
    {
        Unknown = 0,
        KeySmall,
        KeyBoss,
        DoorLocked,
        Switch,
        DoorSwitch,
        PushBlock,
        BombWall,
        HookPoint,
        EnemyBasic,
        Boss,
        ItemBomb
    }

    public sealed class EntityData
    {
        public string Id;
        public EntityType Type;
        public GridPos Pos;
        public EntityParams Params;
    }

    /// <summary>door_locked의 lock 값(열쇠 종류 이름). docs/specs/DUNGEON_SCHEMA.md §2.3.</summary>
    public static class LockNames
    {
        public const string KeySmall = "key_small";
        public const string KeyBoss = "key_boss";

        public static bool IsKnown(string value)
        {
            return value == KeySmall || value == KeyBoss;
        }
    }

    /// <summary>엔티티 부가 값. Lock은 열쇠 종류 이름, Targets는 연동 대상 엔티티 id 목록.</summary>
    public sealed class EntityParams
    {
        public string Lock;
        public List<string> Targets;
    }

    /// <summary>방 안의 한 지점. 시작점과 연결 끝점에 쓴다.</summary>
    public sealed class EndpointData
    {
        public string Room;
        public GridPos Pos;
    }

    public sealed class LinkData
    {
        public EndpointData From;
        public EndpointData To;

        /// <summary>true이면 From에서 To로만 갈 수 있다(낙하, 일방통행 문). 기본 false = 양방향.</summary>
        public bool OneWay;
    }

    public enum GoalType
    {
        Exit,
        Boss
    }

    public sealed class GoalData
    {
        public string Room;
        public GridPos Pos;
        public GoalType Type;
    }
}
