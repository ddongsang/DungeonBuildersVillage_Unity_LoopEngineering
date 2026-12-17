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
    /// 던전 편집 모델 (docs/specs/_archive/m5-editor.md §4.1). 작업 중인 DungeonData 하나를 소유하고 명령으로만 바꾼다.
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
                        Layout = new LayoutData(0, 0),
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
            FillLayouts(copy);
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

        /// <summary>방의 배치 슬롯. 편집기 안에서는 모든 방이 슬롯을 가진다. 방이 없으면 false.</summary>
        public bool TryGetRoomLayout(string roomId, out GridPos slot)
        {
            slot = default(GridPos);
            RoomData room = FindRoom(roomId);
            if (room == null || room.Layout == null)
            {
                return false;
            }

            slot = new GridPos(room.Layout.X, room.Layout.Y);
            return true;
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

        /// <summary>방을 추가한다. 슬롯은 마지막 방 오른쪽, 막히면 마지막 방에서 가장 가까운 빈 슬롯(맨해튼 거리, 같으면 y, x 작은 순).</summary>
        public EditResult AddRoom(int w, int h)
        {
            EditResult check = CheckNewRoom(w, h);
            if (check != null)
            {
                return check;
            }

            GridPos slot;
            if (!ChooseDefaultSlot(out slot))
            {
                return EditResult.Fail(EditError.InvalidLayout);
            }

            return InsertRoom(w, h, slot.X, slot.Y);
        }

        /// <summary>지정한 슬롯에 방을 추가한다. 슬롯은 범위 안이고 비어 있어야 한다.</summary>
        public EditResult AddRoom(int w, int h, int slotX, int slotY)
        {
            EditResult check = CheckNewRoom(w, h);
            if (check != null)
            {
                return check;
            }

            if (!DungeonLayout.InRange(slotX, slotY))
            {
                return EditResult.Fail(EditError.InvalidLayout);
            }

            if (SlotOwner(slotX, slotY, null) != null)
            {
                return EditResult.Fail(EditError.Occupied);
            }

            return InsertRoom(w, h, slotX, slotY);
        }

        /// <summary>방을 빈 슬롯으로 옮긴다. 같은 슬롯이면 상태 변화 없는 성공.</summary>
        public EditResult SetRoomLayout(string roomId, int x, int y)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (!DungeonLayout.InRange(x, y))
            {
                return EditResult.Fail(EditError.InvalidLayout);
            }

            if (room.Layout != null && room.Layout.X == x && room.Layout.Y == y)
            {
                return EditResult.Success();
            }

            if (SlotOwner(x, y, room) != null)
            {
                return EditResult.Fail(EditError.Occupied);
            }

            Commit();
            room.Layout = new LayoutData(x, y);
            return Done();
        }

        /// <summary>
        /// 방 컨셉을 바꾼다(docs/specs/_archive/combat-and-look.md §4.4, 실행 취소 대상). 석조는 null로 저장한다(파일에 쓰지 않는 기본값).
        /// 같은 컨셉이면 상태 변화 없는 성공. 모르는 값은 InvalidTheme.
        /// </summary>
        public EditResult SetRoomTheme(string roomId, string theme)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (!RoomTheme.IsKnown(theme))
            {
                return EditResult.Fail(EditError.InvalidTheme);
            }

            string stored = RoomTheme.ForFile(theme);
            if (RoomTheme.Resolve(room.Theme) == theme)
            {
                return EditResult.Success();
            }

            Commit();
            room.Theme = stored;
            return Done();
        }

        /// <summary>방 컨셉(null이면 석조로 푼 값). 방이 없으면 null.</summary>
        public string RoomThemeOf(string roomId)
        {
            RoomData room = FindRoom(roomId);
            return room == null ? null : RoomTheme.Resolve(room.Theme);
        }

        /// <summary>두 방의 슬롯을 맞바꾼다. 같은 방이면 상태 변화 없는 성공. 실행 취소는 한 단계.</summary>
        public EditResult SwapRoomLayouts(string roomIdA, string roomIdB)
        {
            RoomData a = FindRoom(roomIdA);
            RoomData b = FindRoom(roomIdB);
            if (a == null || b == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            if (a == b)
            {
                return EditResult.Success();
            }

            Commit();
            LayoutData tmp = a.Layout;
            a.Layout = b.Layout;
            b.Layout = tmp;
            return Done();
        }

        private static EditResult CheckNewRoom(int w, int h)
        {
            if (w < MinRoomSize || w > DungeonLimits.MaxRoomWidth || h < MinRoomSize || h > DungeonLimits.MaxRoomHeight)
            {
                return EditResult.Fail(EditError.OutOfRange);
            }

            return null;
        }

        private RoomData SlotOwner(int x, int y, RoomData except)
        {
            foreach (RoomData r in _data.Rooms)
            {
                if (r != except && r.Layout != null && r.Layout.X == x && r.Layout.Y == y)
                {
                    return r;
                }
            }

            return null;
        }

        private bool ChooseDefaultSlot(out GridPos slot)
        {
            slot = default(GridPos);
            RoomData last = _data.Rooms[_data.Rooms.Count - 1];
            int lx = last.Layout == null ? 0 : last.Layout.X;
            int ly = last.Layout == null ? 0 : last.Layout.Y;
            if (DungeonLayout.InRange(lx + 1, ly) && SlotOwner(lx + 1, ly, null) == null)
            {
                slot = new GridPos(lx + 1, ly);
                return true;
            }

            bool found = false;
            int bestDist = int.MaxValue;
            int max = DungeonLimits.MaxLayoutCoord;
            for (int y = -max; y <= max; y++)
            {
                for (int x = -max; x <= max; x++)
                {
                    int dist = Math.Abs(x - lx) + Math.Abs(y - ly);
                    // y, x 오름차순으로 훑으므로 거리가 같으면 먼저 나온 칸이 이긴다(엄격한 <).
                    if (dist < bestDist && SlotOwner(x, y, null) == null)
                    {
                        bestDist = dist;
                        slot = new GridPos(x, y);
                        found = true;
                    }
                }
            }

            return found;
        }

        private EditResult InsertRoom(int w, int h, int slotX, int slotY)
        {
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
            _data.Rooms.Add(new RoomData
            {
                Id = id,
                Size = new GridSize(w, h),
                Layout = new LayoutData(slotX, slotY),
                Tiles = tiles,
                Entities = new List<EntityData>()
            });
            return Done(id);
        }

        // ---- 방 프리셋 (docs/specs/_archive/m5-3-room-preset.md §4.4) ------------------------

        /// <summary>프리셋으로 새 방을 추가한다. 슬롯은 AddRoom(w, h)와 같은 규칙으로 고른다.</summary>
        public EditResult AddRoomFromPreset(RoomPreset preset)
        {
            EditResult check = CheckPreset(preset);
            if (check != null)
            {
                return check;
            }

            GridPos slot;
            if (!ChooseDefaultSlot(out slot))
            {
                return EditResult.Fail(EditError.InvalidLayout);
            }

            return InsertPresetRoom(preset, slot.X, slot.Y);
        }

        /// <summary>프리셋으로 지정한 슬롯에 새 방을 추가한다. 슬롯은 범위 안이고 비어 있어야 한다.</summary>
        public EditResult AddRoomFromPreset(RoomPreset preset, int slotX, int slotY)
        {
            EditResult check = CheckPreset(preset);
            if (check != null)
            {
                return check;
            }

            if (!DungeonLayout.InRange(slotX, slotY))
            {
                return EditResult.Fail(EditError.InvalidLayout);
            }

            if (SlotOwner(slotX, slotY, null) != null)
            {
                return EditResult.Fail(EditError.Occupied);
            }

            return InsertPresetRoom(preset, slotX, slotY);
        }

        /// <summary>
        /// 기존 방의 크기, 타일, 엔티티를 프리셋 내용으로 통째로 바꾼다. 방 id와 슬롯은 유지한다.
        /// 방 밖과 이어진 방(시작/출구, 링크 끝점, 방 밖과 이어진 스위치 대상)은 거절한다(§4.4 덮어쓰기 제약).
        /// 스위치-도어 자동 연결은 쓰지 않는다.
        /// </summary>
        public EditResult ApplyPresetToRoom(string roomId, RoomPreset preset)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditResult.Fail(EditError.UnknownRoom);
            }

            EditResult check = CheckPreset(preset);
            if (check != null)
            {
                return check;
            }

            EditError blocked = CanOverwriteRoom(roomId);
            if (blocked != EditError.None)
            {
                return EditResult.Fail(blocked);
            }

            Commit();
            List<EntityData> entities = BuildPresetEntities(preset);
            room.Size = preset.Room.Size;
            room.Tiles = new List<string>(preset.Room.Tiles);
            room.Theme = preset.Room.Theme;
            room.Entities = entities;
            return Done(room.Id);
        }

        /// <summary>
        /// 방을 프리셋으로 덮어쓸 수 있는가(읽기 전용). 방 밖과 이어진 방이면 이유를 돌려주고 아니면 None.
        /// UI가 확인 대화창을 띄우기 전에 부른다. 방이 없으면 UnknownRoom.
        /// </summary>
        public EditError CanOverwriteRoom(string roomId)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditError.UnknownRoom;
            }

            if (_data.Start.Room == room.Id || _data.Goal.Room == room.Id)
            {
                return EditError.RoomHasStartOrGoal;
            }

            foreach (LinkData l in _data.Links)
            {
                if (l.From.Room == room.Id || l.To.Room == room.Id)
                {
                    return EditError.RoomHasLinks;
                }
            }

            return HasExternalTargets(room) ? EditError.RoomHasExternalTargets : EditError.None;
        }

        /// <summary>
        /// 방을 프리셋 값으로 만든다(읽기 전용, 편집기 상태는 바뀌지 않는다). 시작/출구/링크/슬롯은 담지 않고
        /// 방 밖을 가리키는 스위치 대상은 뺀다. 방이 없거나 id가 키로 쓸 수 없거나 결과가 검증을 통과하지 못하면 null.
        /// </summary>
        public RoomPreset CapturePreset(string roomId, string presetId)
        {
            RoomData room = FindRoom(roomId);
            if (room == null || !StorageKey.IsValid(presetId))
            {
                return null;
            }

            RoomData copy = DungeonClone.CopyRoom(room);
            copy.Id = presetId;
            copy.Layout = null;
            var inRoom = new HashSet<string>(StringComparer.Ordinal);
            foreach (EntityData e in copy.Entities)
            {
                inRoom.Add(e.Id);
            }

            foreach (EntityData e in copy.Entities)
            {
                if (e.Params != null && e.Params.Targets != null)
                {
                    e.Params.Targets.RemoveAll(t => !inRoom.Contains(t));
                }
            }

            var preset = new RoomPreset { Id = presetId, IsBuiltIn = false, Room = copy };
            return RoomPresetValidator.IsValid(preset) ? preset : null;
        }

        private static EditResult CheckPreset(RoomPreset preset)
        {
            if (preset == null)
            {
                return EditResult.Fail(EditError.UnknownPreset);
            }

            return RoomPresetValidator.IsValid(preset) ? null : EditResult.Fail(EditError.InvalidPreset);
        }

        private EditResult InsertPresetRoom(RoomPreset preset, int slotX, int slotY)
        {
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
            Commit();
            _data.Rooms.Add(new RoomData
            {
                Id = id,
                Size = preset.Room.Size,
                Layout = new LayoutData(slotX, slotY),
                Theme = preset.Room.Theme,
                Tiles = new List<string>(preset.Room.Tiles),
                Entities = BuildPresetEntities(preset)
            });
            return Done(id);
        }

        /// <summary>프리셋 엔티티를 던전 전체에서 유일한 새 id(e + 번호)로 복사한다. 스위치 대상도 새 id로 바꾼다. 순서는 프리셋에 적힌 순서(결정적).</summary>
        private List<EntityData> BuildPresetEntities(RoomPreset preset)
        {
            var existing = new List<string>();
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    existing.Add(e.Id);
                }
            }

            int next = NextNumber(existing, 'e');
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (EntityData e in preset.Room.Entities)
            {
                map[e.Id] = "e" + next++;
            }

            var result = new List<EntityData>();
            foreach (EntityData e in preset.Room.Entities)
            {
                EntityParams p = null;
                if (e.Params != null)
                {
                    p = new EntityParams { Lock = e.Params.Lock };
                    if (e.Params.Targets != null)
                    {
                        p.Targets = new List<string>();
                        foreach (string t in e.Params.Targets)
                        {
                            p.Targets.Add(map[t]);
                        }
                    }
                }

                result.Add(new EntityData { Id = map[e.Id], Type = e.Type, Pos = e.Pos, Facing = e.Facing, Params = p });
            }

            return result;
        }

        /// <summary>이 방 스위치가 방 밖 엔티티를 가리키거나, 다른 방 스위치가 이 방 엔티티를 가리키는가.</summary>
        private bool HasExternalTargets(RoomData room)
        {
            var inRoom = new HashSet<string>(StringComparer.Ordinal);
            foreach (EntityData e in room.Entities)
            {
                inRoom.Add(e.Id);
            }

            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    if (e.Params == null || e.Params.Targets == null)
                    {
                        continue;
                    }

                    foreach (string t in e.Params.Targets)
                    {
                        if (r == room ? !inRoom.Contains(t) : inRoom.Contains(t))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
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

        /// <summary>
        /// PlaceEntity가 놓기 전에 하는 검사를 상태 변경 없이 돌린다(docs/specs/_archive/entity-placement.md §4.4).
        /// None이면 놓을 수 있다. 미리보기가 "놓을 수 없는 칸"을 판정할 때도 쓴다. 검사 규칙은 이 함수 한 곳에만 둔다.
        /// </summary>
        public EditError CheckPlaceEntity(string roomId, EntityType type, int x, int y)
        {
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return EditError.UnknownRoom;
            }

            if (!EditorPalette.IsAllowed(type))
            {
                return EditError.UnsupportedType;
            }

            EditError cell = CheckEntityCell(room, x, y, null);
            if (cell != EditError.None)
            {
                return cell;
            }

            if (CheckResetAdjacency(room, type, x, y, null) != EditError.None)
            {
                return EditError.AdjacentBlockAndReset;
            }

            if (room.Entities.Count >= DungeonLimits.MaxEntitiesPerRoom)
            {
                return EditError.TooManyEntities;
            }

            if (type == EntityType.BlockReset && CountOf(room, EntityType.BlockReset) >= DungeonLimits.MaxBlockResetsPerRoom)
            {
                return EditError.LimitReached;
            }

            return EditError.None;
        }

        public EditResult PlaceEntity(string roomId, EntityType type, int x, int y)
        {
            return PlaceEntity(roomId, type, x, y, null);
        }

        /// <summary>
        /// 놓을 방향을 지정해 놓는다(docs/specs/_archive/entity-placement.md §4.4). facing이 null이면 칸의 자동 규칙 값을 저장한다.
        /// 값이 있으면 방향을 가질 수 있는 type이어야 하고(UnsupportedType) 0/90/180/270이어야 한다(InvalidParam).
        /// </summary>
        public EditResult PlaceEntity(string roomId, EntityType type, int x, int y, int? facing)
        {
            EditError check = CheckPlaceEntity(roomId, type, x, y);
            if (check != EditError.None)
            {
                return EditResult.Fail(check);
            }

            if (facing.HasValue)
            {
                if (!EntityFacing.IsAllowed(type))
                {
                    return EditResult.Fail(EditError.UnsupportedType);
                }

                if (!EntityFacing.IsValid(facing.Value))
                {
                    return EditResult.Fail(EditError.InvalidParam);
                }
            }

            RoomData room = FindRoom(roomId);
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
            if (EntityFacing.IsAllowed(type))
            {
                // 놓는 순간의 자동 규칙 값을 저장한다. 이후 이웃 벽을 고쳐도 방향은 변하지 않는다(docs/specs/_archive/entity-facing.md §4.4).
                entity.Facing = facing.HasValue ? facing.Value : EntityFacing.Auto(room, x, y);
            }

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
            string partner = AutoLink(entity);
            return Done(id, partner);
        }

        /// <summary>
        /// 스위치-도어 자동 연결 (m5-1 §4.3). 방금 놓은 스위치/도어를 짝 없는 상대 중 가장 먼저 놓은 것 1개와 1:1로 잇는다.
        /// 이어진 상대 id를 돌려주고, 짝이 없으면 null. 놓을 때만 부르며 undo는 Commit의 스냅샷이 한 단계로 되돌린다.
        /// </summary>
        private string AutoLink(EntityData placed)
        {
            if (placed.Type == EntityType.Switch)
            {
                EntityData door = EarliestUnpairedDoor();
                if (door == null)
                {
                    return null;
                }

                placed.Params = new EntityParams { Targets = new List<string> { door.Id } };
                return door.Id;
            }

            if (placed.Type == EntityType.DoorSwitch)
            {
                EntityData sw = EarliestUnpairedSwitch();
                if (sw == null)
                {
                    return null;
                }

                if (sw.Params == null)
                {
                    sw.Params = new EntityParams();
                }

                if (sw.Params.Targets == null)
                {
                    sw.Params.Targets = new List<string>();
                }

                sw.Params.Targets.Add(placed.Id);
                return sw.Id;
            }

            return null;
        }

        private EntityData EarliestUnpairedSwitch()
        {
            EntityData best = null;
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    if (e.Type == EntityType.Switch && (e.Params == null || e.Params.Targets == null || e.Params.Targets.Count == 0)
                        && (best == null || PlacedBefore(e.Id, best.Id)))
                    {
                        best = e;
                    }
                }
            }

            return best;
        }

        private EntityData EarliestUnpairedDoor()
        {
            var paired = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    if (e.Type == EntityType.Switch && e.Params != null && e.Params.Targets != null)
                    {
                        foreach (string t in e.Params.Targets)
                        {
                            paired.Add(t);
                        }
                    }
                }
            }

            EntityData best = null;
            foreach (RoomData r in _data.Rooms)
            {
                foreach (EntityData e in r.Entities)
                {
                    if (e.Type == EntityType.DoorSwitch && !paired.Contains(e.Id) && (best == null || PlacedBefore(e.Id, best.Id)))
                    {
                        best = e;
                    }
                }
            }

            return best;
        }

        /// <summary>"먼저 놓은 것": id의 숫자 꼬리(e12 → 12)가 작은 쪽. 숫자가 없는 id는 그 뒤, 둘 다 없으면 문자열 사전순. [임시]</summary>
        public static bool PlacedBefore(string a, string b)
        {
            int na = TrailingNumber(a);
            int nb = TrailingNumber(b);
            if (na >= 0 && nb >= 0 && na != nb)
            {
                return na < nb;
            }

            if (na >= 0 != nb >= 0)
            {
                return na >= 0;
            }

            return string.CompareOrdinal(a, b) < 0;
        }

        private static int TrailingNumber(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return -1;
            }

            int i = id.Length;
            while (i > 0 && id[i - 1] >= '0' && id[i - 1] <= '9')
            {
                i--;
            }

            int digits = id.Length - i;
            if (digits == 0 || digits > 9)
            {
                return -1;
            }

            int n = 0;
            for (int k = i; k < id.Length; k++)
            {
                n = n * 10 + (id[k] - '0');
            }

            return n;
        }

        /// <summary>layout이 없는 방에 DungeonLayout.Resolve가 계산한 슬롯을 채운다(편집기 안에서는 모든 방이 슬롯을 가진다).</summary>
        private static void FillLayouts(DungeonData d)
        {
            if (d == null || d.Rooms == null)
            {
                return;
            }

            List<GridPos> slots = DungeonLayout.Resolve(d);
            for (int i = 0; i < d.Rooms.Count; i++)
            {
                if (d.Rooms[i] != null && d.Rooms[i].Layout == null)
                {
                    d.Rooms[i].Layout = new LayoutData(slots[i].X, slots[i].Y);
                }
            }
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

            if (CheckResetAdjacency(to, entity.Type, x, y, entity) != EditError.None)
            {
                return EditResult.Fail(EditError.AdjacentBlockAndReset);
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

        /// <summary>
        /// 판 모양 엔티티를 90도 돌린다(docs/specs/_archive/entity-facing.md §4.4). 현재 방향(저장된 값, 없으면 자동 규칙)에 90을 더하고
        /// 모델이 같아 보이는 주기(<see cref="EntityFacing.Period"/>)로 접는다. 결과는 항상 저장된 값이다.
        /// 없는 id는 UnknownEntity, 방향을 가질 수 없는 type은 UnsupportedType.
        /// </summary>
        public EditResult RotateEntity(string id)
        {
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index))
            {
                return EditResult.Fail(EditError.UnknownEntity);
            }

            EntityData entity = room.Entities[index];
            if (!EntityFacing.IsAllowed(entity.Type))
            {
                return EditResult.Fail(EditError.UnsupportedType);
            }

            int next = (EntityFacing.Resolve(room, entity) + EntityFacing.Step) % EntityFacing.Period(entity.Type);
            Commit();
            // Commit이 상태를 바꾸지 않으므로 위에서 찾은 참조가 그대로 유효하다.
            entity.Facing = next;
            return Done();
        }

        /// <summary>엔티티가 그려질 방향(도). 저장된 값이 없으면 자동 규칙 값. 없는 id이거나 방향을 가질 수 없는 type이면 false.</summary>
        /// <summary>
        /// 이 칸에 놓았을 때 자동 규칙이 주는 방향(docs/specs/_archive/entity-placement.md §4.3). 방이 없으면 false.
        /// 상태를 바꾸지 않는다.
        /// </summary>
        public bool TryGetAutoFacing(string roomId, int x, int y, out int degrees)
        {
            degrees = 0;
            RoomData room = FindRoom(roomId);
            if (room == null)
            {
                return false;
            }

            degrees = EntityFacing.Auto(room, x, y);
            return true;
        }

        public bool TryGetFacing(string id, out int degrees)
        {
            degrees = 0;
            RoomData room;
            int index;
            if (!FindEntity(id, out room, out index) || !EntityFacing.IsAllowed(room.Entities[index].Type))
            {
                return false;
            }

            degrees = EntityFacing.Resolve(room, room.Entities[index]);
            return true;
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
            var slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomData r in d.Rooms)
            {
                if (r == null || string.IsNullOrEmpty(r.Id) || r.Tiles == null || r.Entities == null || rooms.ContainsKey(r.Id))
                {
                    reason = "invalid or duplicate room";
                    return false;
                }

                // m5-1 §4.2: 슬롯은 있으면 범위 안이고 서로 겹치지 않는다(편집기 안에서는 항상 있다).
                if (r.Layout != null
                    && (!DungeonLayout.InRange(r.Layout.X, r.Layout.Y) || !slots.Add(r.Layout.X + "|" + r.Layout.Y)))
                {
                    reason = "room layout out of range or shared in " + r.Id;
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

        private EditResult Done(string newId = null, string autoLinkedId = null)
        {
            Revision++;
            return EditResult.Success(newId, autoLinkedId);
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

        /// <summary>
        /// block_reset과 밀기 블록의 초기 칸이 상하좌우로 인접하게 되는 배치인가(검증기와 같은 규칙). moving은 옮기는 중인 엔티티(자기 자신은 비교하지 않는다).
        /// </summary>
        private static EditError CheckResetAdjacency(RoomData room, EntityType type, int x, int y, EntityData moving)
        {
            if (type != EntityType.BlockReset && type != EntityType.PushBlock)
            {
                return EditError.None;
            }

            EntityType other = type == EntityType.BlockReset ? EntityType.PushBlock : EntityType.BlockReset;
            foreach (EntityData e in room.Entities)
            {
                if (e != moving && e.Type == other && System.Math.Abs(e.Pos.X - x) + System.Math.Abs(e.Pos.Y - y) == 1)
                {
                    return EditError.AdjacentBlockAndReset;
                }
            }

            return EditError.None;
        }

        private static int CountOf(RoomData room, EntityType type)
        {
            int n = 0;
            foreach (EntityData e in room.Entities)
            {
                if (e.Type == type)
                {
                    n++;
                }
            }

            return n;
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
