using System.Collections.Generic;
using DBV.Core.Dungeon;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 방 컨셉 장식의 자리 (docs/specs/_archive/combat-and-look.md §4.4). 칸 규칙에 영향이 없는 자리에만 놓는다:
    /// 키 큰 장식은 방 바깥의 먼 두 변(카메라 반대쪽, 위 줄 y = -1과 오른쪽 열 x = w), 낮은 장식은 엔티티/시작/목표/링크가 없는 바닥 칸.
    /// 모두 칸 좌표의 해시로 결정적으로 정한다(같은 방이면 늘 같은 장식).
    /// </summary>
    public static class RoomDecor
    {
        public struct Spot
        {
            public string Id;
            public Vector3 Position;
            public float Yaw;
            /// <summary>방 바깥 자리인가(키 큰 장식).</summary>
            public bool Outside;
            public int CellX;
            public int CellY;
        }

        /// <summary>[임시] 바닥 칸 중 낮은 장식을 놓는 비율(백분율).</summary>
        public const int LowDecorPercent = 12;

        /// <summary>[임시] 방 바깥 자리 중 키 큰 장식을 놓는 비율(3칸에 1칸).</summary>
        public const int TallDecorEvery = 3;

        /// <summary>좌표와 소금값의 결정적 해시(0 이상).</summary>
        public static int Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (int)(h & 0x7fffffff);
            }
        }

        public static List<Spot> Plan(DungeonData d, RoomData room)
        {
            var spots = new List<Spot>();
            ArtManifest.ThemeLook look = ArtManifest.LookFor(room.Theme);
            var busy = BusyCells(d, room);
            int w = room.Size.W, h = room.Size.H;

            if (look.LowDecor.Length > 0)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (room.Tiles[y][x] != TileLegend.Floor || busy.Contains(y * w + x))
                        {
                            continue;
                        }

                        int hash = Hash(x, y, 1);
                        if (hash % 100 >= LowDecorPercent)
                        {
                            continue;
                        }

                        float jx = ((hash >> 8) % 41 - 20) / 100f;
                        float jz = ((hash >> 14) % 41 - 20) / 100f;
                        spots.Add(new Spot
                        {
                            Id = look.LowDecor[(hash >> 20) % look.LowDecor.Length],
                            Position = RoomLayout.CellToWorld(x, y) + new Vector3(jx, 0f, jz),
                            Yaw = (hash >> 4) % 360,
                            Outside = false,
                            CellX = x,
                            CellY = y
                        });
                    }
                }
            }

            // 먼 두 변의 바깥: 위 줄(y = -1)과 오른쪽 열(x = w). 카메라 쪽(x = -1, y = h)은 시야를 가리므로 쓰지 않는다.
            for (int x = 0; x <= w; x++)
            {
                AddTall(spots, look, x, -1);
            }

            for (int y = 0; y < h; y++)
            {
                AddTall(spots, look, w, y);
            }

            return spots;
        }

        private static void AddTall(List<Spot> spots, ArtManifest.ThemeLook look, int x, int y)
        {
            int hash = Hash(x, y, 2);
            if (look.TallDecor.Length == 0 || hash % TallDecorEvery != 0)
            {
                return;
            }

            spots.Add(new Spot
            {
                Id = look.TallDecor[(hash >> 8) % look.TallDecor.Length],
                Position = RoomLayout.CellToWorld(x, y),
                Yaw = (hash >> 4) % 360,
                Outside = true,
                CellX = x,
                CellY = y
            });
        }

        /// <summary>장식을 놓지 않는 칸: 엔티티(블록의 처음 칸 포함), 시작, 목표, 링크 끝점.</summary>
        private static HashSet<int> BusyCells(DungeonData d, RoomData room)
        {
            int w = room.Size.W;
            var busy = new HashSet<int>();
            foreach (EntityData e in room.Entities)
            {
                busy.Add(e.Pos.Y * w + e.Pos.X);
            }

            if (d.Start.Room == room.Id)
            {
                busy.Add(d.Start.Pos.Y * w + d.Start.Pos.X);
            }

            if (d.Goal.Room == room.Id)
            {
                busy.Add(d.Goal.Pos.Y * w + d.Goal.Pos.X);
            }

            foreach (LinkData l in d.Links)
            {
                if (l.From.Room == room.Id)
                {
                    busy.Add(l.From.Pos.Y * w + l.From.Pos.X);
                }

                if (l.To.Room == room.Id)
                {
                    busy.Add(l.To.Pos.Y * w + l.To.Pos.X);
                }
            }

            return busy;
        }
    }
}
