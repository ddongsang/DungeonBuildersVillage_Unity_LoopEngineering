using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 방 그래프. 노드는 방(rooms 순서), 간선은 links(기본 양방향, oneWay면 from→to만).
    /// 방이 인접할 필요는 없다. 문/열쇠는 무시하고 연결만 본다. 결과 순서는 항상 rooms 순서(결정적).
    /// 존재하지 않는 방 id나 깨진 데이터는 조용히 무시하지 않고 ArgumentException을 던진다(검증된 데이터를 전제).
    /// </summary>
    public sealed class RoomGraph
    {
        private readonly List<string> _ids;
        private readonly Dictionary<string, int> _index;
        private readonly bool[,] _edge; // _edge[from, to]

        private RoomGraph(List<string> ids, Dictionary<string, int> index, bool[,] edge)
        {
            _ids = ids;
            _index = index;
            _edge = edge;
        }

        public IReadOnlyList<string> RoomIds
        {
            get { return _ids; }
        }

        public static RoomGraph Build(DungeonData dungeon)
        {
            if (dungeon == null)
            {
                throw new ArgumentNullException("dungeon");
            }

            if (dungeon.Rooms == null)
            {
                throw new ArgumentException("rooms is null", "dungeon");
            }

            var ids = new List<string>();
            var index = new Dictionary<string, int>();
            foreach (RoomData room in dungeon.Rooms)
            {
                if (room == null || string.IsNullOrEmpty(room.Id))
                {
                    throw new ArgumentException("room is null or has an empty id", "dungeon");
                }

                if (index.ContainsKey(room.Id))
                {
                    throw new ArgumentException("duplicate room id '" + room.Id + "'", "dungeon");
                }

                index[room.Id] = ids.Count;
                ids.Add(room.Id);
            }

            var edge = new bool[ids.Count, ids.Count];
            if (dungeon.Links != null)
            {
                foreach (LinkData link in dungeon.Links)
                {
                    if (link == null || link.From == null || link.To == null)
                    {
                        throw new ArgumentException("link or its endpoint is null", "dungeon");
                    }

                    int from = Lookup(index, link.From.Room);
                    int to = Lookup(index, link.To.Room);
                    edge[from, to] = true;
                    if (!link.OneWay)
                    {
                        edge[to, from] = true;
                    }
                }
            }

            return new RoomGraph(ids, index, edge);
        }

        /// <summary>roomId에서 한 번에 갈 수 있는 방(rooms 순서, 방향을 따름, 자기 자신 제외).</summary>
        public IReadOnlyList<string> Neighbors(string roomId)
        {
            int i = Lookup(_index, roomId);
            var result = new List<string>();
            for (int j = 0; j < _ids.Count; j++)
            {
                if (j != i && _edge[i, j])
                {
                    result.Add(_ids[j]);
                }
            }

            return result;
        }

        public bool IsReachable(string from, string to)
        {
            int target = Lookup(_index, to);
            return Reach(Lookup(_index, from))[target];
        }

        /// <summary>startRoomId에서 도달할 수 없는 방(rooms 순서). 시작 방 자신은 포함하지 않는다.</summary>
        public IReadOnlyList<string> UnreachableRooms(string startRoomId)
        {
            bool[] seen = Reach(Lookup(_index, startRoomId));
            var result = new List<string>();
            for (int i = 0; i < _ids.Count; i++)
            {
                if (!seen[i])
                {
                    result.Add(_ids[i]);
                }
            }

            return result;
        }

        private bool[] Reach(int start)
        {
            var seen = new bool[_ids.Count];
            var queue = new Queue<int>();
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                for (int j = 0; j < _ids.Count; j++)
                {
                    if (_edge[cur, j] && !seen[j])
                    {
                        seen[j] = true;
                        queue.Enqueue(j);
                    }
                }
            }

            return seen;
        }

        private static int Lookup(Dictionary<string, int> index, string roomId)
        {
            int i;
            if (roomId == null || !index.TryGetValue(roomId, out i))
            {
                throw new ArgumentException("unknown room id '" + roomId + "'");
            }

            return i;
        }
    }
}
