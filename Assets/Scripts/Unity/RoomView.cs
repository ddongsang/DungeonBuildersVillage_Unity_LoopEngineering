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
        /// <summary>컷어웨이로 높이가 바뀌는 벽 한 칸.</summary>
        private sealed class WallCell
        {
            public GameObject Go;
            public int X;
            public int Y;
            public float Current;
            public float Target;
        }

        private readonly Transform _root;
        private readonly Transform _decor; // 라벨, 포털 링/기둥. ObjectCount에 세지 않는다.
        private readonly Transform _scenery; // 방 컨셉 장식(docs/specs/_archive/combat-and-look.md §4.4). ObjectCount와 DecorCount에 세지 않는다.
        private readonly Dictionary<string, GameObject> _entities = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, EntityType> _types = new Dictionary<string, EntityType>();
        private readonly Dictionary<string, GameObject> _entityLabels = new Dictionary<string, GameObject>();
        private readonly List<WallCell> _walls = new List<WallCell>();
        private int _roomW;
        private int _roomH;
        private int _playerX = int.MinValue;
        private int _playerY = int.MinValue;

        public RoomView(Transform parent)
        {
            var go = new GameObject("RoomView");
            _root = go.transform;
            _root.SetParent(parent, false);
            _decor = new GameObject("Decor").transform;
            _decor.SetParent(_root, false);
            _scenery = new GameObject("Scenery").transform;
            _scenery.SetParent(_root, false);
        }

        /// <summary>방 컨셉 장식 수(시험용).</summary>
        public int SceneryCount { get { return _scenery.childCount; } }

        /// <summary>지금 그린 방의 컨셉(null은 석조로 푼 값).</summary>
        public string Theme { get; private set; }

        /// <summary>꾸밈 오브젝트(라벨, 포털 링/기둥) 수(테스트용). 사라진 문의 라벨처럼 비활성인 것은 세지 않는다.</summary>
        public int DecorCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _decor.childCount; i++)
                {
                    if (_decor.GetChild(i).gameObject.activeSelf)
                    {
                        count++;
                    }
                }

                return count;
            }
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
                    Transform child = _root.GetChild(i);
                    if (child != _decor && child != _scenery && child.gameObject.activeSelf)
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
            Theme = RoomTheme.Resolve(room.Theme);
            _roomW = room.Size.W;
            _roomH = room.Size.H;
            for (int y = 0; y < room.Size.H; y++)
            {
                for (int x = 0; x < room.Size.W; x++)
                {
                    char c = room.Tiles[y][x];
                    string id = ArtManifest.IdForTile(c, room.Theme, x, y);
                    if (id == null)
                    {
                        continue;
                    }

                    float height = c == TileLegend.Wall ? RoomLayout.WallHeight(x, y, room.Size.W, room.Size.H) : -1f;
                    GameObject tile = ArtManifest.Create(id, "tile", _root, RoomLayout.CellToWorld(x, y), height);
                    if (c == TileLegend.Wall)
                    {
                        _walls.Add(new WallCell { Go = tile, X = x, Y = y, Current = height, Target = height });
                    }
                }
            }

            ConnectionLabelSet labels = ConnectionLabels.Compute(d);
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
                if (ArtManifest.IsPanel(artId))
                {
                    ArtManifest.AddYaw(go, EntityFacing.Resolve(room, e));
                }

                if (gone)
                {
                    Flatten(go);
                }

                // 스위치/스위치 문 번호(S1, D1): 사라진 문은 라벨도 없다. 스위치는 눌려도 라벨이 남는다.
                LabelInfo info;
                if (labels.Entities.TryGetValue(e.Id, out info) && !(gone && e.Type != EntityType.Switch))
                {
                    _entityLabels[e.Id] = WorldLabels.Make(_decor, info.Text, info.Warn, RoomLayout.CellToWorld(e.Pos.X, e.Pos.Y));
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

            BuildPortals(d, room, labels);
            BuildScenery(d, room);
        }

        /// <summary>컨셉 장식(방 바깥의 키 큰 것, 바닥의 낮은 것). 자리는 RoomDecor가 좌표에서 결정적으로 정한다.</summary>
        private void BuildScenery(DungeonData d, RoomData room)
        {
            foreach (RoomDecor.Spot spot in RoomDecor.Plan(d, room))
            {
                GameObject go = ArtManifest.Create(spot.Id, "scenery", _scenery, spot.Position);
                ArtManifest.AddYaw(go, spot.Yaw);
            }
        }

        /// <summary>
        /// 방 이동 지점(링크 끝점)을 눈에 띄게 그린다(docs/specs/_archive/m4-1-play-ux.md §4.4): 큰 링 + 벽보다 높은 기둥 + 도착 방 라벨.
        /// 라벨 문구는 에디터와 같은 ConnectionLabels 결과(다른 방 "→R2", 같은 방 "→(x,y)")다.
        /// </summary>
        private void BuildPortals(DungeonData d, RoomData room, ConnectionLabelSet labels)
        {
            foreach (LinkData l in d.Links)
            {
                string ring = l.OneWay ? ArtManifest.MarkerLinkOneWay : ArtManifest.MarkerLink;
                string beam = l.OneWay ? ArtManifest.MarkerLinkBeamOneWay : ArtManifest.MarkerLinkBeam;
                if (l.From.Room == room.Id)
                {
                    AddPortal(ring, beam, l.From.Pos.X, l.From.Pos.Y);
                }

                if (l.To.Room == room.Id)
                {
                    AddPortal(ring, beam, l.To.Pos.X, l.To.Pos.Y);
                }
            }

            foreach (EndpointLabel el in labels.Links)
            {
                if (el.RoomId == room.Id)
                {
                    WorldLabels.Make(_decor, el.Text, false, RoomLayout.CellToWorld(el.X, el.Y), PortalLabelHeight);
                }
            }
        }

        /// <summary>[임시] 포털 라벨 높이(기둥 위).</summary>
        public const float PortalLabelHeight = 2.2f;

        private void AddPortal(string ringId, string beamId, int x, int y)
        {
            Vector3 cell = RoomLayout.CellToWorld(x, y);
            ArtManifest.Create(ringId, "portal ring", _decor, cell);
            ArtManifest.Create(beamId, "portal beam", _decor, cell);
        }

        // --- 벽 컷어웨이 (docs/specs/_archive/m4-1-play-ux.md §4.1) ---

        /// <summary>
        /// 플레이어 칸이 바뀌면 벽의 목표 높이를 다시 계산한다(칸이 같으면 아무것도 하지 않는다). snap이면 보간 없이 바로 맞춘다(방을 새로 만들었을 때).
        /// </summary>
        public void SetPlayerCell(int x, int y, bool snap)
        {
            if (!snap && x == _playerX && y == _playerY)
            {
                return;
            }

            _playerX = x;
            _playerY = y;
            foreach (WallCell w in _walls)
            {
                w.Target = RoomLayout.WallHeight(w.X, w.Y, _roomW, _roomH, x, y);
                if (snap && w.Current != w.Target)
                {
                    w.Current = w.Target;
                    ArtManifest.SetHeight(w.Go, w.Current);
                }
            }
        }

        /// <summary>시점이 바뀌었을 때: 같은 플레이어 칸으로 벽 목표를 다시 계산하고 바로 맞춘다.</summary>
        public void RefreshWalls()
        {
            SetPlayerCell(_playerX, _playerY, true);
        }

        /// <summary>목표 높이를 향해 벽 높이를 dt초만큼 옮긴다. 바뀐 벽만 만진다.</summary>
        public void AnimateWalls(float dt)
        {
            foreach (WallCell w in _walls)
            {
                if (w.Current != w.Target)
                {
                    w.Current = RoomLayout.StepWallHeight(w.Current, w.Target, dt);
                    ArtManifest.SetHeight(w.Go, w.Current);
                }
            }
        }

        /// <summary>엔티티 id의 오브젝트(테스트용). 이 방에 없으면 null.</summary>
        public GameObject EntityObject(string id)
        {
            GameObject go;
            return _entities.TryGetValue(id, out go) ? go : null;
        }

        /// <summary>벽 (x, y)의 지금 높이. 벽이 아니면 -1(테스트용).</summary>
        public float WallHeightNow(int x, int y)
        {
            foreach (WallCell w in _walls)
            {
                if (w.X == x && w.Y == y)
                {
                    return w.Current;
                }
            }

            return -1f;
        }

        /// <summary>벽 (x, y)의 목표 높이. 벽이 아니면 -1(테스트용).</summary>
        public float WallHeightTarget(int x, int y)
        {
            foreach (WallCell w in _walls)
            {
                if (w.X == x && w.Y == y)
                {
                    return w.Target;
                }
            }

            return -1f;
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
                GameObject label;
                if (_entityLabels.TryGetValue(id, out label))
                {
                    label.SetActive(false);
                }
            }
        }

        /// <summary>미끄러지는 중인 블록 하나(화면만. 규칙상 블록은 이미 도착 칸에 있다).</summary>
        private sealed class BlockSlide
        {
            public GameObject Go;
            public Vector3 From;
            public Vector3 To;
            public int Elapsed;
        }

        /// <summary>
        /// 밀린 블록이 한 칸을 미끄러지는 틱 수. 플레이어가 블록을 따라 들어가는 속도와 같게 해서
        /// 플레이어가 블록 뒤에 붙어 미는 것처럼 보이게 한다.
        /// </summary>
        public static readonly int BlockSlideTicks = (PlayTuning.CellUnits + PlayTuning.PlayerSpeed - 1) / PlayTuning.PlayerSpeed;

        private readonly List<BlockSlide> _slides = new List<BlockSlide>();

        /// <summary>미끄러지는 중인 블록 수(시험용).</summary>
        public int SlidingBlockCount { get { return _slides.Count; } }

        /// <summary>블록을 도착 칸에 바로 놓는다(리셋, 방 다시 그리기).</summary>
        public void MoveBlock(string id, CellRef to)
        {
            MoveBlock(id, to, false);
        }

        /// <summary>블록을 도착 칸으로 옮긴다. slide면 BlockSlideTicks 동안 미끄러진다(StepSlides가 틱마다 진행).</summary>
        public void MoveBlock(string id, CellRef to, bool slide)
        {
            GameObject go;
            if (!_entities.TryGetValue(id, out go) || to.RoomId != RoomId)
            {
                return;
            }

            RemoveSlide(go);
            Vector3 p = go.transform.localPosition;
            Vector3 b = RoomLayout.CellToWorld(to.X, to.Y);
            Vector3 target = new Vector3(b.x, p.y, b.z);
            if (slide && BlockSlideTicks > 1)
            {
                _slides.Add(new BlockSlide { Go = go, From = p, To = target, Elapsed = 0 });
                return;
            }

            go.transform.localPosition = target;
        }

        /// <summary>미끄러지는 블록을 한 틱 진행한다(시뮬레이션 틱마다 한 번).</summary>
        public void StepSlides()
        {
            for (int i = _slides.Count - 1; i >= 0; i--)
            {
                BlockSlide s = _slides[i];
                if (s.Go == null)
                {
                    _slides.RemoveAt(i);
                    continue;
                }

                s.Elapsed++;
                if (s.Elapsed >= BlockSlideTicks)
                {
                    s.Go.transform.localPosition = s.To;
                    _slides.RemoveAt(i);
                    continue;
                }

                s.Go.transform.localPosition = Vector3.Lerp(s.From, s.To, (float)s.Elapsed / BlockSlideTicks);
            }
        }

        private void RemoveSlide(GameObject go)
        {
            for (int i = _slides.Count - 1; i >= 0; i--)
            {
                if (_slides[i].Go == go)
                {
                    _slides.RemoveAt(i);
                }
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
            _slides.Clear();
            for (int i = _root.childCount - 1; i >= 0; i--)
            {
                Transform child = _root.GetChild(i);
                if (child == _decor || child == _scenery)
                {
                    continue;
                }

                child.SetParent(null); // Destroy는 프레임 끝에 일어나므로 먼저 떼어 내 ObjectCount가 바로 맞게 한다
                ViewObjects.Dispose(child.gameObject);
            }

            for (int i = _decor.childCount - 1; i >= 0; i--)
            {
                Transform child = _decor.GetChild(i);
                child.SetParent(null);
                ViewObjects.Dispose(child.gameObject);
            }

            for (int i = _scenery.childCount - 1; i >= 0; i--)
            {
                Transform child = _scenery.GetChild(i);
                child.SetParent(null);
                ViewObjects.Dispose(child.gameObject);
            }

            _entities.Clear();
            _types.Clear();
            _entityLabels.Clear();
            _walls.Clear();
            _playerX = int.MinValue;
            _playerY = int.MinValue;
            RoomId = null;
        }
    }
}
