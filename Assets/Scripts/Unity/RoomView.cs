using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Play;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 뷰가 "이미 화면에 반영한" 세션 상태. 세션은 이동을 시작할 때 상태를 확정하지만 시각 변화는 도착 때 반영하므로
    /// (docs/specs/_archive/m4-unity-view.md §4.2) 뷰는 자기 쪽 기록을 따로 들고 있다.
    /// </summary>
    public sealed class ViewState
    {
        public readonly HashSet<string> Gone = new HashSet<string>();
        public readonly Dictionary<string, CellRef> Blocks = new Dictionary<string, CellRef>();

        /// <summary>세션의 현재 상태로 기록을 맞춘다(시작과 재시작 때).</summary>
        public void ResetFrom(DungeonSession session)
        {
            Gone.Clear();
            Blocks.Clear();
            foreach (RoomData room in session.Dungeon.Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e.Type == EntityType.PushBlock)
                    {
                        Blocks[e.Id] = session.BlockPosition(e.Id);
                    }
                    else if (session.IsEntityGone(e.Id))
                    {
                        Gone.Add(e.Id);
                    }
                }
            }
        }
    }

    /// <summary>현재 방 하나를 프리미티브로 만들고 갱신한다. 방이 바뀌면 이전 오브젝트를 없애고 새로 만든다(방은 최대 16x12).</summary>
    public sealed class RoomView
    {
        private readonly Transform _root;
        private readonly Dictionary<string, GameObject> _entities = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, EntityType> _types = new Dictionary<string, EntityType>();

        public RoomView(Transform parent)
        {
            var go = new GameObject("RoomView");
            _root = go.transform;
            _root.SetParent(parent, false);
        }

        public string RoomId { get; private set; }

        /// <summary>현재 방에 보이는 오브젝트 수(타일 + 남아 있는 엔티티 + 마커). 사라진 엔티티는 비활성이라 세지 않는다.</summary>
        public int ObjectCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _root.childCount; i++)
                {
                    if (_root.GetChild(i).gameObject.activeSelf)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>같은 규칙으로 계산한 기대 오브젝트 수(테스트용).</summary>
        public static int ExpectedObjectCount(DungeonData d, RoomData room, ViewState state)
        {
            int count = room.Size.W * room.Size.H;
            foreach (EntityData e in room.Entities)
            {
                if (e.Type == EntityType.PushBlock)
                {
                    count += state.Blocks[e.Id].RoomId == room.Id ? 1 : 0;
                }
                else if (!state.Gone.Contains(e.Id) || e.Type == EntityType.Switch)
                {
                    count++;
                }
            }

            foreach (RoomData other in d.Rooms)
            {
                if (other.Id == room.Id)
                {
                    continue;
                }

                foreach (EntityData e in other.Entities)
                {
                    if (e.Type == EntityType.PushBlock && state.Blocks[e.Id].RoomId == room.Id)
                    {
                        count++;
                    }
                }
            }

            if (d.Start.Room == room.Id)
            {
                count++;
            }

            if (d.Goal.Room == room.Id)
            {
                count++;
            }

            return count;
        }

        public void Build(DungeonData d, RoomData room, ViewState state)
        {
            Clear();
            RoomId = room.Id;
            for (int y = 0; y < room.Size.H; y++)
            {
                for (int x = 0; x < room.Size.W; x++)
                {
                    char c = room.Tiles[y][x];
                    string id = ArtManifest.IdForTile(c);
                    if (id == null)
                    {
                        continue;
                    }

                    float height = c == TileLegend.Wall ? RoomLayout.WallHeight(x, y, room.Size.W, room.Size.H) : -1f;
                    ArtManifest.Create(id, "tile", _root, RoomLayout.CellToWorld(x, y), height);
                }
            }

            foreach (EntityData e in room.Entities)
            {
                if (e.Type == EntityType.PushBlock)
                {
                    continue; // 블록은 아래에서 모든 방을 훑어 현재 위치 기준으로 만든다
                }

                bool gone = state.Gone.Contains(e.Id);
                if (gone && e.Type != EntityType.Switch)
                {
                    continue;
                }

                string artId = ArtManifest.IdForEntity(e.Type);
                GameObject go = ArtManifest.Create(artId, e.Id, _root, RoomLayout.CellToWorld(e.Pos.X, e.Pos.Y));
                _entities[e.Id] = go;
                _types[e.Id] = e.Type;
                if (gone)
                {
                    Flatten(go);
                }
            }

            foreach (RoomData r in d.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    CellRef cell;
                    if (e.Type == EntityType.PushBlock && state.Blocks.TryGetValue(e.Id, out cell) && cell.RoomId == room.Id)
                    {
                        GameObject go = ArtManifest.Create(ArtManifest.IdForEntity(e.Type), e.Id, _root, RoomLayout.CellToWorld(cell.X, cell.Y));
                        _entities[e.Id] = go;
                        _types[e.Id] = e.Type;
                    }
                }
            }

            if (d.Start.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerStart, "start", _root, RoomLayout.CellToWorld(d.Start.Pos.X, d.Start.Pos.Y));
            }

            if (d.Goal.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerGoal, "goal", _root, RoomLayout.CellToWorld(d.Goal.Pos.X, d.Goal.Pos.Y));
            }
        }

        /// <summary>엔티티가 사라졌다(줍기, 문 열림, 벽 부서짐, 처치). 스위치는 눌린 모양으로 납작해진다.</summary>
        public void OnEntityGone(string id)
        {
            GameObject go;
            if (!_entities.TryGetValue(id, out go))
            {
                return;
            }

            if (_types[id] == EntityType.Switch)
            {
                Flatten(go);
            }
            else
            {
                go.SetActive(false);
            }
        }

        public void MoveBlock(string id, CellRef to)
        {
            GameObject go;
            if (_entities.TryGetValue(id, out go) && to.RoomId == RoomId)
            {
                Vector3 p = go.transform.localPosition;
                Vector3 b = RoomLayout.CellToWorld(to.X, to.Y);
                go.transform.localPosition = new Vector3(b.x, p.y, b.z);
            }
        }

        private static void Flatten(GameObject go)
        {
            Vector3 s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x, 0.02f, s.z);
            Vector3 p = go.transform.localPosition;
            go.transform.localPosition = new Vector3(p.x, 0.01f, p.z);
        }

        private void Clear()
        {
            for (int i = _root.childCount - 1; i >= 0; i--)
            {
                Transform child = _root.GetChild(i);
                child.SetParent(null); // Destroy는 프레임 끝에 일어나므로 먼저 떼어 내 ObjectCount가 바로 맞게 한다
                ViewObjects.Dispose(child.gameObject);
            }

            _entities.Clear();
            _types.Clear();
            RoomId = null;
        }
    }
}
