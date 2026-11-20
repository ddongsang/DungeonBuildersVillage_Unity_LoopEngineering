using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Play
{
    /// <summary>방 id와 칸. 뷰가 방/칸을 가리킬 때 쓴다.</summary>
    public struct CellRef : IEquatable<CellRef>
    {
        public string RoomId;
        public int X;
        public int Y;

        public CellRef(string roomId, int x, int y)
        {
            RoomId = roomId;
            X = x;
            Y = y;
        }

        public bool Equals(CellRef other)
        {
            return RoomId == other.RoomId && X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is CellRef && Equals((CellRef)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = RoomId != null ? RoomId.GetHashCode() : 0;
                return (h * 31 + X) * 31 + Y;
            }
        }

        public override string ToString()
        {
            return RoomId + "(" + X + "," + Y + ")";
        }
    }

    public enum SessionError
    {
        None = 0,
        InvalidInput,
        UnsupportedEntity
    }

    public sealed class SessionCreateResult
    {
        public DungeonSession Session;
        public SessionError Error;
    }

    public enum SessionEventType
    {
        /// <summary>열쇠/폭탄 줍기, 잠긴 문 열림, 폭탄벽 부서짐, 적/보스 처치.</summary>
        EntityGone,
        SwitchPressed,
        /// <summary>스위치로 열린 문.</summary>
        DoorOpened,
        BlockPushed,
        Teleported,
        Cleared
    }

    public sealed class SessionEvent
    {
        public SessionEventType Type;
        /// <summary>관련 엔티티 id (Teleported, Cleared는 null).</summary>
        public string EntityId;
        /// <summary>BlockPushed의 이전 칸, Teleported의 들어간 칸.</summary>
        public CellRef From;
        /// <summary>BlockPushed의 이후 칸, Teleported의 도착 칸.</summary>
        public CellRef To;
    }

    public sealed class MoveResult
    {
        public bool Moved;
        /// <summary>이동으로 들어간 칸(링크 끝점이면 링크 발동 전 칸).</summary>
        public CellRef Entered;
        /// <summary>최종 칸(링크가 발동했으면 반대편, 아니면 Entered와 같다).</summary>
        public CellRef Arrived;
        public List<SessionEvent> Events = new List<SessionEvent>();
    }
}
