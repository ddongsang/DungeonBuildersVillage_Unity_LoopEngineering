using System;
using System.Collections.Generic;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Edit
{
    public sealed class EditorOpenResult
    {
        public DungeonEditor Editor;
        public EditError Error;
        public string Reason;
    }

    /// <summary>
    /// 던전 편집 모델 (docs/specs/m5-editor.md §4.1). 작업 중인 DungeonData 하나를 소유하고 명령으로만 바꾼다.
    /// 어떤 입력에도 예외를 던지지 않으며, 실패한 명령은 상태와 Revision을 바꾸지 않는다.
    /// 편집 규칙은 여기 한 곳이다. 구조 검증/비용/솔버는 기존 DungeonValidator/DungeonCosts/DungeonSolver를 부른다.
    /// </summary>
    public sealed class DungeonEditor
    {
        // [임시] 새 던전 템플릿 (m5-editor.md §7)
        public const int TemplateWidth = 11;
        public const int TemplateHeight = 8;
        public const string DefaultName = "새 던전";

        /// <summary>[임시] 방 추가 최소 크기.</summary>
        public const int MinRoomSize = 3;

        /// <summary>[임시] undo 단계 수.</summary>
        public const int MaxUndo = 100;

        private DungeonData _data;
        private readonly List<DungeonData> _undo = new List<DungeonData>();
        private readonly List<DungeonData> _redo = new List<DungeonData>();

        private DungeonEditor(DungeonData data)
        {
            _data = data;
        }

        // ---- 생성 ---------------------------------------------------------------

        public static DungeonEditor NewDungeon(IRandom rng, string authorId, string authorName)
        {
            if (rng == null)
            {
                throw new ArgumentNullException("rng");
            }

            var id = new StringBuilder("d-");
            for (int i = 0; i < 3; i++)
            {
                id.Append(rng.NextInt(0, 65536).ToString("x4"));
            }

            var tiles = new List<string>();
            string wall = new string(TileLegend.Wall, TemplateWidth);
            string mid = TileLegend.Wall + new string(TileLegend.Floor, TemplateWidth - 2) + TileLegend.Wall;
            for (int y = 0; y < TemplateHeight; y++)
            {
                tiles.Add(y == 0 || y == TemplateHeight - 1 ? wall : mid);
            }

            var data = new DungeonData
            {
                SchemaVersion = DungeonLimits.SupportedSchemaVersion,
                Id = id.ToString(),
                Name = DefaultName,
                Author = new AuthorData { Id = authorId ?? "", Name = authorName ?? "" },
                Rooms = new List<RoomData>
                {
                    new RoomData
                    {
                        Id = "r1",
                        Size = new GridSize(TemplateWidth, TemplateHeight),
                        Tiles = tiles,
                        Entities = new List<EntityData>()
                    }
                },
                Links = new List<LinkData>(),
                Start = new EndpointData { Room = "r1", Pos = new GridPos(1, 1) },
                Goal = new GoalData { Room = "r1", Pos = new GridPos(TemplateWidth - 2, TemplateHeight - 2), Type = GoalType.Exit }
            };
            return new DungeonEditor(data);
        }

        /// <summary>데이터를 깊게 복사해 편집기를 연다. §4.1 불변을 만족하지 못하면 InvalidDungeon.</summary>
        public static EditorOpenResult FromData(DungeonData data)
        {
            var result = new EditorOpenResult();
            string reason;
            if (data == null)
            {
                result.Error = EditError.InvalidDungeon;
                result.Reason = "data is null";
                return result;
            }

            DungeonData copy = DungeonClone.Copy(data);
            if (!CheckInvariants(copy, out reason))
            {
                result.Error = EditError.InvalidDungeon;
                result.Reason = reason;
                return result;
            }

            result.Editor = new DungeonEditor(copy);
            return result;
        }

        // ---- 읽기 ---------------------------------------------------------------

        public int Revision { get; private set; }

        public bool CanUndo { get { return _undo.Count > 0; } }

        public bool CanRedo { get { return _redo.Count > 0; } }

        public DungeonData Snapshot()
        {
            return DungeonClone.Copy(_data);
        }

        /// <summary>방 id 목록(순서 유지).</summary>
        public IReadOnlyList<string> RoomIds()
        {
            var ids = new List<string>();
            foreach (RoomData r in _data.Rooms)
            {
                ids.Add(r.Id);
            }

            return ids;
        }

        /// <summary>칸에 있는 엔티티 id. 없거나 방/좌표가 잘못되면 null.</summary>
        public string EntityIdAt(string roomId, int x, int y)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return null;
            }

            EntityData e = EntityAt(room, x, y);
            return e == null ? null : e.Id;
        }

        /// <summary>칸이 어떤 링크의 끝점이면 그 링크 번호, 아니면 -1.</summary>
        public int LinkIndexAt(string roomId, int x, int y)
        {
            for (int i = 0; i < _data.Links.Count; i++)
            {
                LinkData l = _data.Links[i];
                if (Matches(l.From, roomId, x, y) || Matches(l.To, roomId, x, y))
                {
                    return i;
                }
            }

            return -1;
        }

        public bool TryGetEntity(string id, out EntityType type, out string roomId, out GridPos pos)
        {
            type = EntityType.Unknown;
            roomId = null;
            pos = default(GridPos);
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index))
            {
                return false;
            }

            EntityData e = room.Entities[index];
            type = e.Type;
            roomId = room.Id;
            pos = e.Pos;
            return true;
        }

        /// <summary>스위치의 현재 대상 id 목록(복사본). 스위치가 아니면 null.</summary>
        public List<string> SwitchTargets(string id)
        {
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index) || room.Entities[index].Type != EntityType.Switch)
            {
                return null;
            }

            EntityParams p = room.Entities[index].Params;
            return p == null || p.Targets == null ? new List<string>() : new List<string>(p.Targets);
        }

        // ---- 분석(상태를 바꾸지 않는다) --------------------------------------------

        public List<ValidationError> Validate()
        {
            return DungeonValidator.Validate(_data);
        }

        public DungeonCostResult Cost()
        {
            return DungeonCosts.Calculate(_data);
        }

        public SolveResult Solve(SolverOptions options, IClock clock)
        {
            return DungeonSolver.Solve(Snapshot(), options ?? new SolverOptions(), clock);
        }

        // ---- 명령 ---------------------------------------------------------------

        public EditResult SetName(string name)
        {
            if (name == null)
            {
                return EditResult.Fail(EditError.InvalidName);
            }

            string trimmed = name.Trim();
            if (trimmed.Length == 0 || trimmed.Length > DungeonLimits.MaxNameLength)
            {
                return EditResult.Fail(EditError.InvalidName);
            }

            if (trimmed == _data.Name)
            {
                return EditResult.Success();
            }

            Commit();
            _data.Name = trimmed;
            return Done();
        }

        /// <summary>칸 타일 변경. 같은 문자로 바꾸는 것은 상태/Revision/undo 변화 없는 성공이다.</summary>
        public EditResult SetTile(string roomId, int x, int y, char c)
        {
            if (c != TileLegend.Wall && c != TileLegend.Floor && c != TileLegend.Pit)
            {
                return EditResult.Fail(EditError.InvalidTile);
            }

            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (!InRoom(room, x, y))
            {
                return EditResult.Fail(EditError.OutOfRange);
            }

            if (room.Tiles[y][x] == c)
            {
                return EditResult.Success();
            }

            if (c != TileLegend.Floor)
            {
                if (EntityAt(room, x, y) != null)
                {
                    return EditResult.Fail(EditError.Occupied);
                }

                if (ReservedCode(room.Id, x, y) != 0)
                {
                    return EditResult.Fail(EditError.ReservedCell);
                }
            }

            Commit();
            char[] row = room.Tiles[y].ToCharArray();
            row[x] = c;
            room.Tiles[y] = new string(row);
            return Done();
        }

        public EditResult AddRoom(int w, int h)
        {
            if (w < MinRoomSize || w > DungeonLimits.MaxRoomWidth || h < MinRoomSize || h > DungeonLimits.MaxRoomHeight)
            {
                return EditResult.Fail(EditError.OutOfRange);
            }

            if (_data.Rooms.Count >= DungeonLimits.MaxRooms)
            {
                return EditResult.Fail(EditError.TooManyRooms);
            }

            var ids = new List<string>();
            foreach (RoomData r in _data.Rooms)
            {
                ids.Add(r.Id);
            }

            string id = "r" + NextNumber(ids, 'r');
            var tiles = new List<string>();
            string wall = new string(TileLegend.Wall, w);
            string mid = TileLegend.Wall + new string(TileLegend.Floor, w - 2) + TileLegend.Wall;
            for (int y = 0; y < h; y++)
            {
                tiles.Add(y == 0 || y == h - 1 ? wall : mid);
            }

            Commit();
            _data.Rooms.Add(new RoomData { Id = id, Size = new GridSize(w, h), Tiles = tiles, Entities = new List<EntityData>() });
            return Done(id);
        }

        public EditResult RemoveRoom(string roomId)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (_data.Start.Room == room.Id || _data.Goal.Room == room.Id)
            {
                return EditResult.Fail(EditError.RoomHasStartOrGoal);
            }

            Commit();
            var gone = new HashSet<string>();
            foreach (EntityData e in room.Entities)
            {
                gone.Add(e.Id);
            }

            _data.Rooms.Remove(room);
            _data.Links.RemoveAll(l => l.From.Room == room.Id || l.To.Room == room.Id);
            StripTargets(gone);
            return Done();
        }

        public EditResult PlaceEntity(string roomId, EntityType type, int x, int y)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (!EditorPalette.IsAllowed(type))
            {
                return EditResult.Fail(EditError.UnsupportedType);
            }

            EditError cell = CheckEntityCell(room, x, y, null);
            if (cell != EditError.None)
            {
                return EditResult.Fail(cell);
            }

            if (room.Entities.Count >= DungeonLimits.MaxEntitiesPerRoom)
            {
                return EditResult.Fail(EditError.TooManyEntities);
            }

            var ids = new List<string>();
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    ids.Add(e.Id);
                }
            }

            string id = "e" + NextNumber(ids, 'e');
            var entity = new EntityData { Id = id, Type = type, Pos = new GridPos(x, y) };
            if (type == EntityType.DoorLocked)
            {
                entity.Params = new EntityParams { Lock = LockNames.KeySmall };
            }
            else if (type == EntityType.Switch)
            {
                entity.Params = new EntityParams { Targets = new List<string>() };
            }

            Commit();
            room.Entities.Add(entity);
            return Done(id);
        }

        public EditResult MoveEntity(string id, string roomId, int x, int y)
        {
            RoomData from;
            int index;
            if (!FindEntity(id, out from, out index))
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            RoomData to = FindRoom(roomId);
            if (to == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            EntityData entity = from.Entities[index];
            EditError cell = CheckEntityCell(to, x, y, entity);
            if (cell != EditError.None)
            {
                return EditResult.Fail(cell);
            }

            if (from == to && entity.Pos.X == x && entity.Pos.Y == y)
            {
                return EditResult.Success();
            }

            if (from != to && to.Entities.Count >= DungeonLimits.MaxEntitiesPerRoom)
            {
                return EditResult.Fail(EditError.TooManyEntities);
            }

            Commit();
            // Commit이 상태를 바꾸지 않으므로 위에서 찾은 참조가 그대로 유효하다.
            from.Entities.RemoveAt(index);
            entity.Pos = new GridPos(x, y);
            to.Entities.Add(entity);
            return Done();
        }

        public EditResult RemoveEntity(string id)
        {
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index))
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            Commit();
            room.Entities.RemoveAt(index);
            StripTargets(new HashSet<string> { id });
            return Done();
        }

        public EditResult SetDoorLock(string id, string lockName)
        {
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index))
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            EntityData e = room.Entities[index];
            if (e.Type != EntityType.DoorLocked || !LockNames.IsKnown(lockName))
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            Commit();
            e.Params = new EntityParams { Lock = lockName };
            return Done();
        }

        public EditResult SetSwitchTargets(string id, IList<string> targets)
        {
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index))
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            EntityData e = room.Entities[index];
            if (e.Type != EntityType.Switch || targets == null)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string t in targets)
            {
                RoomData tr;
                int ti;
                if (t == null || !seen.Add(t) || !FindEntity(t, out tr, out ti) || tr.Entities[ti].Type != EntityType.DoorSwitch)
                {
                    return EditResult.Fail(EditError.InvalidParam);
                }
            }

            Commit();
            e.Params = new EntityParams { Targets = new List<string>(targets) };
            return Done();
        }

        public EditResult SetStart(string roomId, int x, int y)
        {
            RoomData room = FindRoom(roomId);
            EditError err = CheckEndpointCell(room, x, y, 1);
            if (err != EditError.None)
            {
                return EditResult.Fail(err);
            }

            Commit();
            _data.Start = new EndpointData { Room = room.Id, Pos = new GridPos(x, y) };
            return Done();
        }

        public EditResult SetGoal(string roomId, int x, int y, GoalType type)
        {
            if (type != GoalType.Exit && type != GoalType.Boss)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            RoomData room = FindRoom(roomId);
            EditError err = CheckEndpointCell(room, x, y, 2);
            if (err != EditError.None)
            {
                return EditResult.Fail(err);
            }

            Commit();
            _data.Goal = new GoalData { Room = room.Id, Pos = new GridPos(x, y), Type = type };
            return Done();
        }

        public EditResult AddLink(string fromRoom, int fx, int fy, string toRoom, int tx, int ty, bool oneWay)
        {
            RoomData a = FindRoom(fromRoom);
            RoomData b = FindRoom(toRoom);
            EditError err = CheckEndpointCell(a, fx, fy, 0);
            if (err != EditError.None)
            {
                return EditResult.Fail(err);
            }

            err = CheckEndpointCell(b, tx, ty, 0);
            if (err != EditError.None)
            {
                return EditResult.Fail(err);
            }

            if (a == b && fx == tx && fy == ty)
            {
                return EditResult.Fail(EditError.InvalidParam);
            }

            Commit();
            _data.Links.Add(new LinkData
            {
                From = new EndpointData { Room = a.Id, Pos = new GridPos(fx, fy) },
                To = new EndpointData { Room = b.Id, Pos = new GridPos(tx, ty) },
                OneWay = oneWay
            });
            return Done();
        }

        public EditResult RemoveLink(int index)
        {
            if (index < 0 || index >= _data.Links.Count)
            {
                return EditResult.Fail(EditError.OutOfRange);
            }

            Commit();
            _data.Links.RemoveAt(index);
            return Done();
        }

        public EditResult SetLinkOneWay(int index, bool oneWay)
        {
            if (index < 0 || index >= _data.Links.Count)
            {
                return EditResult.Fail(EditError.OutOfRange);
            }

            if (_data.Links[index].OneWay == oneWay)
            {
                return EditResult.Success();
            }

            Commit();
            _data.Links[index].OneWay = oneWay;
            return Done();
        }

        public EditResult Undo()
        {
            if (_undo.Count == 0)
            {
                return EditResult.Fail(EditError.NothingToUndo);
            }

            _redo.Add(_data);
            _data = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            Revision++;
            return EditResult.Success();
        }

        public EditResult Redo()
        {
            if (_redo.Count == 0)
            {
                return EditResult.Fail(EditError.NothingToRedo);
            }

            _undo.Add(_data);
            _data = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            Revision++;
            return EditResult.Success();
        }

        // ---- 불변 검사 ------------------------------------------------------------

        /// <summary>
        /// §4.1 불변(시작/목표/링크 끝점은 바닥이고 비어 있으며 서로 겹치지 않음, id 유일, 칸당 엔티티 1개, 한도, 허용된 엔티티만).
        /// FromData와 테스트가 쓴다. 어떤 입력에도 예외를 던지지 않는다.
        /// </summary>
        public static bool CheckInvariants(DungeonData d, out string reason)
        {
            reason = null;
            if (d == null)
            {
                reason = "data is null";
                return false;
            }

            if (d.SchemaVersion != DungeonLimits.SupportedSchemaVersion)
            {
                reason = "unsupported schemaVersion";
                return false;
            }

            if (d.Id == null || d.Name == null || d.Author == null || d.Author.Id == null || d.Author.Name == null)
            {
                reason = "id/name/author is null";
                return false;
            }

            if (d.Rooms == null || d.Links == null || d.Start == null || d.Goal == null)
            {
                reason = "rooms/links/start/goal is null";
                return false;
            }

            if (d.Rooms.Count < 1 || d.Rooms.Count > DungeonLimits.MaxRooms)
            {
                reason = "room count out of range";
                return false;
            }

            var rooms = new Dictionary<string, RoomData>(StringComparer.Ordinal);
            var entityIds = new HashSet<string>(StringComparer.Ordinal);
            var entityCells = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomData r in d.Rooms)
            {
                if (r == null || string.IsNullOrEmpty(r.Id) || r.Tiles == null || r.Entities == null || rooms.ContainsKey(r.Id))
                {
                    reason = "invalid or duplicate room";
                    return false;
                }

                if (r.Size.W < 1 || r.Size.H < 1 || r.Size.W > DungeonLimits.MaxRoomWidth || r.Size.H > DungeonLimits.MaxRoomHeight
                    || r.Tiles.Count != r.Size.H)
                {
                    reason = "room size/tiles mismatch in " + r.Id;
                    return false;
                }

                foreach (string row in r.Tiles)
                {
                    if (row == null || row.Length != r.Size.W)
                    {
                        reason = "tile row length mismatch in " + r.Id;
                        return false;
                    }

                    foreach (char ch in row)
                    {
                        if (ch != TileLegend.Wall && ch != TileLegend.Floor && ch != TileLegend.Pit)
                        {
                            reason = "unknown tile in " + r.Id;
                            return false;
                        }
                    }
                }

                if (r.Entities.Count > DungeonLimits.MaxEntitiesPerRoom)
                {
                    reason = "too many entities in " + r.Id;
                    return false;
                }

                rooms[r.Id] = r;
                foreach (EntityData e in r.Entities)
                {
                    if (e == null || string.IsNullOrEmpty(e.Id) || !entityIds.Add(e.Id) || !EditorPalette.IsAllowed(e.Type))
                    {
                        reason = "invalid, duplicate or unsupported entity in " + r.Id;
                        return false;
                    }

                    if (!InRoom(r, e.Pos.X, e.Pos.Y) || r.Tiles[e.Pos.Y][e.Pos.X] != TileLegend.Floor)
                    {
                        reason = "entity " + e.Id + " is not on a floor tile";
                        return false;
                    }

                    if (!entityCells.Add(r.Id + "|" + e.Pos.X + "|" + e.Pos.Y))
                    {
                        reason = "two entities share a cell in " + r.Id;
                        return false;
                    }
                }
            }

            var reserved = new HashSet<string>(StringComparer.Ordinal);
            if (!CheckReserved(rooms, entityCells, reserved, d.Start.Room, d.Start.Pos, out reason)
                || !CheckReserved(rooms, entityCells, reserved, d.Goal.Room, d.Goal.Pos, out reason))
            {
                return false;
            }

            foreach (LinkData l in d.Links)
            {
                if (l == null || l.From == null || l.To == null
                    || !CheckReserved(rooms, entityCells, reserved, l.From.Room, l.From.Pos, out reason)
                    || !CheckReserved(rooms, entityCells, reserved, l.To.Room, l.To.Pos, out reason))
                {
                    if (reason == null)
                    {
                        reason = "invalid link";
                    }

                    return false;
                }
            }

            return true;
        }

        private static bool CheckReserved(Dictionary<string, RoomData> rooms, HashSet<string> entityCells,
            HashSet<string> reserved, string roomId, GridPos pos, out string reason)
        {
            reason = null;
            RoomData room;
            if (roomId == null || !rooms.TryGetValue(roomId, out room))
            {
                reason = "endpoint references an unknown room";
                return false;
            }

            if (!InRoom(room, pos.X, pos.Y) || room.Tiles[pos.Y][pos.X] != TileLegend.Floor)
            {
                reason = "endpoint is not on a floor tile in " + roomId;
                return false;
            }

            string key = roomId + "|" + pos.X + "|" + pos.Y;
            if (entityCells.Contains(key))
            {
                reason = "endpoint is occupied by an entity in " + roomId;
                return false;
            }

            if (!reserved.Add(key))
            {
                reason = "two endpoints share a cell in " + roomId;
                return false;
            }

            return true;
        }

        // ---- 내부 ---------------------------------------------------------------

        private void Commit()
        {
            _undo.Add(DungeonClone.Copy(_data));
            if (_undo.Count > MaxUndo)
            {
                _undo.RemoveAt(0);
            }

            _redo.Clear();
        }

        private EditResult Done(string newId = null)
        {
            Revision++;
            return EditResult.Success(newId);
        }

        private RoomData FindRoom(string id)
        {
            if (id == null)
            {
                return null;
            }

            foreach (RoomData r in _data.Rooms)
            {
                if (r.Id == id)
                {
                    return r;
                }
            }

            return null;
        }

        private bool FindEntity(string id, out RoomData room, out int index)
        {
            room = null;
            index = -1;
            if (id == null)
            {
                return false;
            }

            foreach (RoomData r in _data.Rooms)
            {
                for (int i = 0; i < r.Entities.Count; i++)
                {
                    if (r.Entities[i].Id == id)
                    {
                        room = r;
                        index = i;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool InRoom(RoomData room, int x, int y)
        {
            return x >= 0 && y >= 0 && x < room.Size.W && y < room.Size.H;
        }

        private static EntityData EntityAt(RoomData room, int x, int y)
        {
            foreach (EntityData e in room.Entities)
            {
                if (e.Pos.X == x && e.Pos.Y == y)
                {
                    return e;
                }
            }

            return null;
        }

        private static bool Matches(EndpointData e, string roomId, int x, int y)
        {
            return e.Room == roomId && e.Pos.X == x && e.Pos.Y == y;
        }

        /// <summary>0 = 예약 아님, 1 = 시작, 2 = 목표, 3 = 링크 끝점.</summary>
        private int ReservedCode(string roomId, int x, int y)
        {
            if (Matches(_data.Start, roomId, x, y))
            {
                return 1;
            }

            if (_data.Goal.Room == roomId && _data.Goal.Pos.X == x && _data.Goal.Pos.Y == y)
            {
                return 2;
            }

            return LinkIndexAt(roomId, x, y) >= 0 ? 3 : 0;
        }

        /// <summary>엔티티를 놓을 수 있는 칸인가. moving은 옮기는 중인 엔티티(자기 칸은 비어 있는 것으로 본다).</summary>
        private EditError CheckEntityCell(RoomData room, int x, int y, EntityData moving)
        {
            if (!InRoom(room, x, y))
            {
                return EditError.OutOfRange;
            }

            if (room.Tiles[y][x] != TileLegend.Floor)
            {
                return EditError.NotFloor;
            }

            EntityData other = EntityAt(room, x, y);
            if (other != null && other != moving)
            {
                return EditError.Occupied;
            }

            if (ReservedCode(room.Id, x, y) != 0)
            {
                return EditError.ReservedCell;
            }

            return EditError.None;
        }

        /// <summary>시작/목표/링크 끝점 칸 검사. allowedCode는 자기 자신의 현재 칸으로 옮기는 것을 허용하는 예약 코드(1 시작, 2 목표, 0 없음).</summary>
        private EditError CheckEndpointCell(RoomData room, int x, int y, int allowedCode)
        {
            if (room == null)
            {
                return EditError.UnknownRoom;
            }

            if (!InRoom(room, x, y))
            {
                return EditError.OutOfRange;
            }

            if (room.Tiles[y][x] != TileLegend.Floor)
            {
                return EditError.NotFloor;
            }

            if (EntityAt(room, x, y) != null)
            {
                return EditError.Occupied;
            }

            int code = ReservedCode(room.Id, x, y);
            if (code != 0 && code != allowedCode)
            {
                return EditError.ReservedCell;
            }

            return EditError.None;
        }

        private void StripTargets(HashSet<string> removedIds)
        {
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    if (e.Params != null && e.Params.Targets != null)
                    {
                        e.Params.Targets.RemoveAll(t => removedIds.Contains(t));
                    }
                }
            }
        }

        /// <summary>id 목록에서 prefix + 숫자 꼴의 최댓값 + 1 (없으면 1).</summary>
        private static int NextNumber(IEnumerable<string> ids, char prefix)
        {
            int max = 0;
            foreach (string id in ids)
            {
                if (id == null || id.Length < 2 || id[0] != prefix)
                {
                    continue;
                }

                int n = 0;
                bool ok = true;
                for (int i = 1; i < id.Length; i++)
                {
                    char c = id[i];
                    if (c < '0' || c > '9' || n > 100000000)
                    {
                        ok = false;
                        break;
                    }

                    n = n * 10 + (c - '0');
                }

                if (ok && n > max)
                {
                    max = n;
                }
            }

            return max + 1;
        }
    }
}
