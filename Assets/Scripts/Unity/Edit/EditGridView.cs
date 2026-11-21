using DBV.Core.Dungeon;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 편집 중인 방 하나를 프리미티브로 그린다 (docs/specs/m5-editor.md §4.5). 방 내용(타일, 엔티티, 시작/목표/링크 끝점)은 Build가
    /// 통째로 다시 만들고(방은 최대 16x12), 커서와 대기 표시는 별도 오버레이 오브젝트 두 개를 옮겨 쓴다.
    /// </summary>
    public sealed class EditGridView
    {
        private readonly Transform _root;
        private readonly Transform _overlay;
        private GameObject _cursor;
        private GameObject _pending;

        public EditGridView(Transform parent)
        {
            var go = new GameObject("EditGridView");
            _root = go.transform;
            _root.SetParent(parent, false);
            var overlay = new GameObject("EditOverlay");
            _overlay = overlay.transform;
            _overlay.SetParent(parent, false);
        }

        public string RoomId { get; private set; }

        /// <summary>방 내용 오브젝트 수(타일 + 엔티티 + 시작/목표/링크 끝점). 오버레이는 세지 않는다.</summary>
        public int ObjectCount
        {
            get { return _root.childCount; }
        }

        public bool CursorVisible
        {
            get { return _cursor != null && _cursor.activeSelf; }
        }

        public bool PendingVisible
        {
            get { return _pending != null && _pending.activeSelf; }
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

        public void Build(DungeonData d, RoomData room)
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
                ArtManifest.Create(ArtManifest.IdForEntity(e.Type), e.Id, _root, RoomLayout.CellToWorld(e.Pos.X, e.Pos.Y));
            }

            if (d.Start.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerStart, "start", _root, RoomLayout.CellToWorld(d.Start.Pos.X, d.Start.Pos.Y));
            }

            if (d.Goal.Room == room.Id)
            {
                ArtManifest.Create(ArtManifest.MarkerGoal, "goal", _root, RoomLayout.CellToWorld(d.Goal.Pos.X, d.Goal.Pos.Y));
            }

            foreach (LinkData l in d.Links)
            {
                string id = l.OneWay ? ArtManifest.MarkerLinkOneWay : ArtManifest.MarkerLink;
                if (l.From.Room == room.Id)
                {
                    ArtManifest.Create(id, "link", _root, RoomLayout.CellToWorld(l.From.Pos.X, l.From.Pos.Y));
                }

                if (l.To.Room == room.Id)
                {
                    ArtManifest.Create(id, "link", _root, RoomLayout.CellToWorld(l.To.Pos.X, l.To.Pos.Y));
                }
            }
        }

        public void SetCursor(bool visible, int x, int y)
        {
            Place(ref _cursor, ArtManifest.MarkerCursor, "cursor", visible, x, y);
        }

        public void SetPending(bool visible, int x, int y)
        {
            Place(ref _pending, ArtManifest.MarkerPending, "pending", visible, x, y);
        }

        private void Place(ref GameObject marker, string artId, string objectName, bool visible, int x, int y)
        {
            if (!visible)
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
            Vector3 cell = RoomLayout.CellToWorld(x, y);
            Vector3 p = marker.transform.localPosition;
            marker.transform.localPosition = new Vector3(cell.x, p.y, cell.z);
            marker.SetActive(true);
        }

        /// <summary>뷰를 완전히 없앤다(씬 정리용).</summary>
        public void Dispose()
        {
            Clear();
            ViewObjects.Dispose(_root.gameObject);
            ViewObjects.Dispose(_overlay.gameObject);
        }

        private void Clear()
        {
            for (int i = _root.childCount - 1; i >= 0; i--)
            {
                Transform child = _root.GetChild(i);
                child.SetParent(null); // Destroy는 프레임 끝에 일어나므로 먼저 떼어 내 ObjectCount가 바로 맞게 한다
                ViewObjects.Dispose(child.gameObject);
            }

            RoomId = null;
        }
    }
}
