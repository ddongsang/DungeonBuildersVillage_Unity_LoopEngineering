using System;
using System.Collections.Generic;
using System.Text;
using DBV.Core.Dungeon;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 편집 중인 던전의 모든 방을 배치 좌표(슬롯)대로 프리미티브로 그린다 (docs/specs/_archive/m5-1-editor-ux.md §4.4, §4.6).
    /// 방 단위로 뷰를 만들고, 내용이 바뀐 방만 다시 만들며, 카메라 밖의 방은 만들지 않는다(보이게 되면 만든다) [임시].
    /// 활성 방은 밝게, 다른 방은 어둡게 칠한다. 스위치/도어 번호와 링크 라벨은 방 루트 아래 월드 라벨로 그린다.
    /// 커서와 대기 표시는 별도 오버레이 오브젝트 두 개를 옮겨 쓴다.
    /// </summary>
    public sealed class EditGridView
    {
        /// <summary>[임시] 활성이 아닌 방의 밝기 배율(활성 방은 1).</summary>
        public const float InactiveTint = 0.6f;

        /// <summary>[임시] 짝 없는 연결 라벨의 경고색(주황).</summary>
        public static readonly Color WarnColor = WorldLabels.WarnColor;

        private sealed class RoomNode
        {
            public GameObject Root;
            public Transform Cells;
            public Transform Labels;
            public string Key;
            public float Tint = 1f;
            public readonly List<PickBox> Picks = new List<PickBox>();
        }

        /// <summary>바닥 위로 솟은 것 하나의 선택 상자(월드 좌표)와 그 칸.</summary>
        private struct PickBox
        {
            public Bounds Box;
            public int X;
            public int Y;
        }

        /// <summary>윗면이 이보다 낮으면 바닥으로 보고 선택 상자를 만들지 않는다(바닥 칸은 지면 교차로 고른다) [임시].</summary>
        private const float PickMinTop = 0.1f;

        /// <summary>
        /// 시선에 가장 먼저 닿는 벽이나 엔티티의 칸. 모델은 바닥 칸보다 화면 위쪽에 보이므로 지면보다 먼저 본다.
        /// </summary>
        public bool TryPickModel(Ray ray, out string roomId, out int x, out int y)
        {
            roomId = null;
            x = -1;
            y = -1;
            float best = float.MaxValue;
            foreach (KeyValuePair<string, RoomNode> kv in _nodes)
            {
                List<PickBox> picks = kv.Value.Picks;
                for (int i = 0; i < picks.Count; i++)
                {
                    float distance;
                    if (picks[i].Box.IntersectRay(ray, out distance) && distance < best)
                    {
                        best = distance;
                        roomId = kv.Key;
                        x = picks[i].X;
                        y = picks[i].Y;
                    }
                }
            }

            return roomId != null;
        }

        /// <summary>모델의 실제 크기를 칸 너비로 자른 상자를 더한다(옆 칸으로 삐져나온 부분은 옆 칸을 가로채지 않는다).</summary>
        private static void AddPick(RoomNode node, GameObject go, int x, int y)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }

            if (b.max.y <= PickMinTop)
            {
                return;
            }

            Vector3 cell = node.Root.transform.TransformPoint(RoomLayout.CellToWorld(x, y));
            var min = new Vector3(Mathf.Max(b.min.x, cell.x - 0.5f), Mathf.Max(b.min.y, 0f), Mathf.Max(b.min.z, cell.z - 0.5f));
            var max = new Vector3(Mathf.Min(b.max.x, cell.x + 0.5f), b.max.y, Mathf.Min(b.max.z, cell.z + 0.5f));
            if (min.x >= max.x || min.z >= max.z)
            {
                return;
            }

            var box = new Bounds();
            box.SetMinMax(min, max);
            node.Picks.Add(new PickBox { Box = box, X = x, Y = y });
        }

        private readonly Transform _root;
        private readonly Transform _overlay;
        private readonly Dictionary<string, RoomNode> _nodes = new Dictionary<string, RoomNode>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _keys = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, RoomPlacement> _placements = new Dictionary<string, RoomPlacement>(StringComparer.Ordinal);
        private int _keyRevision = int.MinValue;
        private GameObject _cursor;
        private GameObject _pending;
        private GameObject _selected;
        private GameObject _preview;
        private string _previewKey;
        private Vector3 _previewCell;

        public EditGridView(Transform parent)
        {
            var go = new GameObject("EditGridView");
            _root = go.transform;
            _root.SetParent(parent, false);
            var overlay = new GameObject("EditOverlay");
            _overlay = overlay.transform;
            _overlay.SetParent(parent, false);
        }

        /// <summary>활성 방 id(마지막으로 Sync에 넘긴 값).</summary>
        public string RoomId { get; private set; }

        /// <summary>활성 방의 내용 오브젝트 수(타일 + 엔티티 + 시작/목표/링크 끝점). 라벨과 오버레이는 세지 않는다.</summary>
        public int ObjectCount
        {
            get
            {
                RoomNode node;
                return RoomId != null && _nodes.TryGetValue(RoomId, out node) ? node.Cells.childCount : 0;
            }
        }

        /// <summary>지금 만들어져 있는 방 수(카메라 밖의 방은 만들지 않는다).</summary>
        public int BuiltRoomCount
        {
            get { return _nodes.Count; }
        }

        /// <summary>활성 방의 월드 라벨 수.</summary>
        public int LabelCount
        {
            get
            {
                RoomNode node;
                return RoomId != null && _nodes.TryGetValue(RoomId, out node) ? node.Labels.childCount : 0;
            }
        }

        public bool CursorVisible
        {
            get { return _cursor != null && _cursor.activeSelf; }
        }

        public bool PendingVisible
        {
            get { return _pending != null && _pending.activeSelf; }
        }

        public bool IsRoomBuilt(string roomId)
        {
            return roomId != null && _nodes.ContainsKey(roomId);
        }

        /// <summary>방의 밝기 배율(만들어져 있지 않으면 0).</summary>
        public float TintOf(string roomId)
        {
            RoomNode node;
            return roomId != null && _nodes.TryGetValue(roomId, out node) ? node.Tint : 0f;
        }

        public List<string> LabelTexts(string roomId)
        {
            var list = new List<string>();
            RoomNode node;
            if (roomId != null && _nodes.TryGetValue(roomId, out node))
            {
                for (int i = 0; i < node.Labels.childCount; i++)
                {
                    TextMesh tm = node.Labels.GetChild(i).GetComponent<TextMesh>();
                    if (tm != null)
                    {
                        list.Add(tm.text);
                    }
                }
            }

            return list;
        }

        public void SetActive(bool active)
        {
            _root.gameObject.SetActive(active);
            _overlay.gameObject.SetActive(active);
        }

        /// <summary>같은 규칙으로 계산한 기대 오브젝트 수(테스트용).</summary>
        public static int ExpectedObjectCount(DungeonData d, RoomData room)
        {
            int count = room.Size.W * room.Size.H + room.Entities.Count;
            if (d.Start.Room == room.Id)
            {
                count++;
            }

            if (d.Goal.Room == room.Id)
            {
                count++;
            }

            foreach (LinkData l in d.Links)
            {
                if (l.From.Room == room.Id)
                {
                    count++;
                }

                if (l.To.Room == room.Id)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 던전과 화면 상태에 맞춰 방 뷰를 맞춘다. revision이 바뀐 때만 방별 내용 키를 다시 계산하고, 키가 같은 방은 그대로 둔다.
        /// 활성 방과 visible이 참인 방은 만들어 두고, 나머지는 없앤다.
        /// </summary>
        public void Sync(DungeonData d, int revision, string activeRoomId, ConnectionLabelSet labels,
            IList<RoomPlacement> placements, Func<RoomPlacement, bool> visible)
        {
            RoomId = activeRoomId;
            _placements.Clear();
            foreach (RoomPlacement p in placements)
            {
                _placements[p.Id] = p;
            }

            if (revision != _keyRevision)
            {
                _keyRevision = revision;
                _keys.Clear();
                foreach (RoomData room in d.Rooms)
                {
                    _keys[room.Id] = RoomKey(d, room, _placements[room.Id], labels);
                }
            }

            // 사라진 방을 없앤다.
            var gone = new List<string>();
            foreach (KeyValuePair<string, RoomNode> kv in _nodes)
            {
                if (!_keys.ContainsKey(kv.Key))
                {
                    gone.Add(kv.Key);
                }
            }

            foreach (string id in gone)
            {
                DisposeNode(id);
            }

            foreach (RoomData room in d.Rooms)
            {
                RoomPlacement place = _placements[room.Id];
                bool want = room.Id == activeRoomId || (visible == null || visible(place));
                RoomNode node;
                bool has = _nodes.TryGetValue(room.Id, out node);
                if (!want)
                {
                    if (has)
                    {
                        DisposeNode(room.Id);
                    }

                    continue;
                }

                if (has && node.Key != _keys[room.Id])
                {
                    DisposeNode(room.Id);
                    has = false;
                }

                if (!has)
                {
                    node = BuildRoom(d, room, place, labels, _keys[room.Id]);
                    _nodes[room.Id] = node;
                }

                float tint = room.Id == activeRoomId ? 1f : InactiveTint;
                if (!Mathf.Approximately(node.Tint, tint))
                {
                    ScaleCells(node, tint / node.Tint);
                    node.Tint = tint;
                }
            }
        }

        /// <summary>다음 Sync에서 모든 방의 내용 키를 다시 계산한다(다른 편집기로 바꿨을 때 Revision이 우연히 같아도 낡은 키를 쓰지 않게).</summary>
        public void Invalidate()
        {
            _keyRevision = int.MinValue;
        }

        /// <summary>방 안 칸의 월드 위치. 방을 모르면 false.</summary>
        public bool TryCellWorld(string roomId, int x, int y, out Vector3 world)
        {
            world = Vector3.zero;
            RoomPlacement p;
            if (roomId == null || !_placements.TryGetValue(roomId, out p))
            {
                return false;
            }

            world = EditWorld.CellToWorld(p, x, y);
            return true;
        }

        public void SetCursor(bool visible, string roomId, int x, int y)
        {
            Place(ref _cursor, ArtManifest.MarkerCursor, "cursor", visible, roomId, x, y);
        }

        public void SetPending(bool visible, string roomId, int x, int y)
        {
            Place(ref _pending, ArtManifest.MarkerPending, "pending", visible, roomId, x, y);
        }

        /// <summary>선택된 엔티티 칸의 표식(docs/specs/_archive/entity-facing.md §4.5). 에디터 뷰에만 있다.</summary>
        public void SetSelected(bool visible, string roomId, int x, int y)
        {
            Place(ref _selected, ArtManifest.MarkerSelection, "selected", visible, roomId, x, y);
        }

        public bool SelectedVisible
        {
            get { return _selected != null && _selected.activeSelf; }
        }

        /// <summary>놓을 수 없는 칸의 미리보기에 곱하는 색(빨간 틴트, docs/specs/_archive/entity-placement.md §4.7).</summary>
        public static readonly Color BlockedPreviewTint = UiTheme.PreviewBlocked;

        /// <summary>
        /// 커서 칸에 놓일 엔티티의 미리보기(점 무늬 반투명, 디더 재질이 없으면 불투명). 칸/종류/방향/틴트가 같으면 위치만 옮기고, 종류/방향/틴트가 바뀔 때만 다시 만든다.
        /// visible이 거짓이거나 칸을 알 수 없으면 숨긴다.
        /// </summary>
        public void SetPreview(bool visible, string roomId, int x, int y, EntityType type, int? facing, bool blocked)
        {
            Vector3 cell;
            if (!visible || !TryCellWorld(roomId, x, y, out cell))
            {
                if (_preview != null)
                {
                    _preview.SetActive(false);
                }

                return;
            }

            string artId = ArtManifest.IdForEntity(type);
            string key = type + "|" + (facing.HasValue ? facing.Value.ToString() : "-") + "|" + blocked;
            if (_preview == null || key != _previewKey)
            {
                if (_preview != null)
                {
                    ViewObjects.Dispose(_preview);
                }

                _preview = ArtManifest.Create(artId, "preview", _overlay, new Vector3(cell.x, 0f, cell.z));
                if (facing.HasValue && ArtManifest.IsPanel(artId))
                {
                    ArtManifest.AddYaw(_preview, facing.Value);
                }

                ArtManifest.ApplyPreviewLook(_preview); // 점 무늬 반투명(docs/specs/_archive/preview-dither.md §4.5). 틴트보다 먼저.
                if (blocked)
                {
                    ArtManifest.MultiplyColor(_preview, BlockedPreviewTint);
                }

                _previewKey = key;
                _previewCell = cell;
            }
            else if (cell != _previewCell)
            {
                // 모델 위치 보정(Offset)이 이미 들어 있으므로 칸 사이의 이동량만 더한다.
                Vector3 delta = cell - _previewCell;
                Vector3 p = _preview.transform.localPosition;
                _preview.transform.localPosition = new Vector3(p.x + delta.x, p.y, p.z + delta.z);
                _previewCell = cell;
            }

            _preview.SetActive(true);
        }

        public bool PreviewVisible
        {
            get { return _preview != null && _preview.activeSelf; }
        }

        /// <summary>보이는 미리보기의 틴트 여부(테스트용).</summary>
        public bool PreviewBlocked
        {
            get { return _preview != null && _previewKey != null && _previewKey.EndsWith("|True", StringComparison.Ordinal); }
        }

        /// <summary>지금 미리보기 오브젝트(없으면 null, 테스트용).</summary>
        public GameObject PreviewObject
        {
            get { return _preview; }
        }

        public string PreviewKey
        {
            get { return _preview != null && _preview.activeSelf ? _previewKey : null; }
        }

        // ---- 내부 ----

        private RoomNode BuildRoom(DungeonData d, RoomData room, RoomPlacement place, ConnectionLabelSet labels, string key)
        {
            var node = new RoomNode { Key = key };
            node.Root = new GameObject("Room " + room.Id);
            node.Root.transform.SetParent(_root, false);
            node.Root.transform.localPosition = EditWorld.RoomOrigin(place.SlotX, place.SlotY, place.W, place.H);
            node.Cells = new GameObject("Cells").transform;
            node.Cells.SetParent(node.Root.transform, false);
            node.Labels = new GameObject("Labels").transform;
            node.Labels.SetParent(node.Root.transform, false);

            Transform cells = node.Cells;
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

                    float height = c == TileLegend.Wall ? RoomLayout.NormalWallHeight : -1f;
                    GameObject tile = ArtManifest.Create(id, "tile", cells, RoomLayout.CellToWorld(x, y), height);
                    if (c == TileLegend.Wall)
                    {
                        AddPick(node, tile, x, y);
                    }
                }
            }

            foreach (EntityData e in room.Entities)
            {
                string entityArtId = ArtManifest.IdForEntity(e.Type);
                GameObject entityGo = ArtManifest.Create(entityArtId, e.Id, cells, RoomLayout.CellToWorld(e.Pos.X, e.Pos.Y));
                if (ArtManifest.IsPanel(entityArtId))
                {
                    ArtManifest.AddYaw(entityGo, EntityFacing.Resolve(room, e));
                }

                AddPick(node, entityGo, e.Pos.X, e.Pos.Y);

                LabelInfo info;
                if (labels != null && labels.Entities.TryGetValue(e.Id, out info))
                {
                    MakeLabel(node.Labels, info.Text, info.Warn, e.Pos.X, e.Pos.Y);
                }
            }

            if (d.Start.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerStart, "start", cells, RoomLayout.CellToWorld(d.Start.Pos.X, d.Start.Pos.Y));
            }

            if (d.Goal.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerGoal, "goal", cells, RoomLayout.CellToWorld(d.Goal.Pos.X, d.Goal.Pos.Y));
            }

            foreach (LinkData l in d.Links)
            {
                string id = l.OneWay ? ArtManifest.MarkerLinkOneWay : ArtManifest.MarkerLink;
                if (l.From.Room == room.Id)
                {
                    ArtManifest.Create(id, "link", cells, RoomLayout.CellToWorld(l.From.Pos.X, l.From.Pos.Y));
                }

                if (l.To.Room == room.Id)
                {
                    ArtManifest.Create(id, "link", cells, RoomLayout.CellToWorld(l.To.Pos.X, l.To.Pos.Y));
                }
            }

            if (labels != null)
            {
                foreach (EndpointLabel el in labels.Links)
                {
                    if (el.RoomId == room.Id)
                    {
                        MakeLabel(node.Labels, el.Text, false, el.X, el.Y);
                    }
                }
            }

            return node;
        }

        private static void MakeLabel(Transform parent, string text, bool warn, int x, int y)
        {
            WorldLabels.Make(parent, text, warn, RoomLayout.CellToWorld(x, y));
        }

        /// <summary>방 안 칸 오브젝트의 색을 factor배로 곱한다(활성/비활성 구분). 라벨은 그대로 둔다.</summary>
        private static void ScaleCells(RoomNode node, float factor)
        {
            for (int i = 0; i < node.Cells.childCount; i++)
            {
                ArtManifest.ScaleColor(node.Cells.GetChild(i).gameObject, factor);
            }
        }

        private void DisposeNode(string roomId)
        {
            RoomNode node;
            if (_nodes.TryGetValue(roomId, out node))
            {
                node.Root.transform.SetParent(null); // Destroy는 프레임 끝에 일어나므로 먼저 떼어 낸다
                ViewObjects.Dispose(node.Root);
                _nodes.Remove(roomId);
            }
        }

        /// <summary>방 뷰를 다시 만들어야 하는지 가르는 키: 배치, 크기, 타일, 엔티티, 이 방의 끝점, 이 방의 라벨.</summary>
        private static string RoomKey(DungeonData d, RoomData room, RoomPlacement place, ConnectionLabelSet labels)
        {
            var sb = new StringBuilder();
            sb.Append(place.SlotX).Append(',').Append(place.SlotY).Append('|').Append(room.Size.W).Append('x').Append(room.Size.H);
            sb.Append('|').Append(RoomTheme.Resolve(room.Theme)); // 컨셉이 바뀌면 방 뷰를 다시 만든다
            sb.Append("|v").Append(ViewSetting.Version); // 시점이 바뀌면 라벨 방향이 달라지므로 다시 만든다
            foreach (string row in room.Tiles)
            {
                sb.Append('|').Append(row);
            }

            foreach (EntityData e in room.Entities)
            {
                sb.Append(";e").Append(e.Id).Append(':').Append((int)e.Type).Append('@').Append(e.Pos.X).Append(',').Append(e.Pos.Y);
                if (e.Facing.HasValue)
                {
                    sb.Append('^').Append(e.Facing.Value); // 방향이 바뀌면 방 뷰를 다시 만든다
                }

                LabelInfo info;
                if (labels != null && labels.Entities.TryGetValue(e.Id, out info))
                {
                    sb.Append('#').Append(info.Text);
                }
            }

            if (d.Start.Room == room.Id)
            {
                sb.Append(";s").Append(d.Start.Pos.X).Append(',').Append(d.Start.Pos.Y);
            }

            if (d.Goal.Room == room.Id)
            {
                sb.Append(";g").Append(d.Goal.Pos.X).Append(',').Append(d.Goal.Pos.Y);
            }

            foreach (LinkData l in d.Links)
            {
                if (l.From.Room == room.Id)
                {
                    sb.Append(";lf").Append(l.From.Pos.X).Append(',').Append(l.From.Pos.Y).Append(l.OneWay ? 'o' : 't');
                }

                if (l.To.Room == room.Id)
                {
                    sb.Append(";lt").Append(l.To.Pos.X).Append(',').Append(l.To.Pos.Y).Append(l.OneWay ? 'o' : 't');
                }
            }

            if (labels != null)
            {
                foreach (EndpointLabel el in labels.Links)
                {
                    if (el.RoomId == room.Id)
                    {
                        sb.Append(";L").Append(el.X).Append(',').Append(el.Y).Append(el.Text);
                    }
                }
            }

            return sb.ToString();
        }

        private void Place(ref GameObject marker, string artId, string objectName, bool visible, string roomId, int x, int y)
        {
            Vector3 cell;
            if (!visible || !TryCellWorld(roomId, x, y, out cell))
            {
                if (marker != null)
                {
                    marker.SetActive(false);
                }

                return;
            }

            if (marker == null)
            {
                marker = ArtManifest.Create(artId, objectName, _overlay, Vector3.zero);
            }

            // ArtManifest.Create가 정한 높이(localPosition.y)는 유지하고 칸 위치만 옮긴다.
            Vector3 p = marker.transform.localPosition;
            marker.transform.localPosition = new Vector3(cell.x, p.y, cell.z);
            marker.SetActive(true);
        }

        /// <summary>뷰를 완전히 없앤다(씬 정리용).</summary>
        public void Dispose()
        {
            var ids = new List<string>(_nodes.Keys);
            foreach (string id in ids)
            {
                DisposeNode(id);
            }

            ViewObjects.Dispose(_root.gameObject);
            ViewObjects.Dispose(_overlay.gameObject);
        }
    }
}
