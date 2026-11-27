using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/m5-3-room-preset.md §4~§6 (Core 부분). 순수 NUnit.</summary>
    public class RoomPresetTests
    {
        // ---- 도우미 ----

        private static RoomPreset Custom(string id, int w, int h, params EntityData[] entities)
        {
            var tiles = new List<string>();
            for (int y = 0; y < h; y++)
            {
                tiles.Add(y == 0 || y == h - 1 ? new string('#', w) : "#" + new string('.', w - 2) + "#");
            }

            return new RoomPreset
            {
                Id = id,
                Room = new RoomData { Id = id, Size = new GridSize(w, h), Tiles = tiles, Entities = new List<EntityData>(entities) }
            };
        }

        private static EntityData Ent(string id, EntityType type, int x, int y)
        {
            return new EntityData { Id = id, Type = type, Pos = new GridPos(x, y) };
        }

        private static RoomPreset Builtin(string id)
        {
            RoomPreset p;
            Assert.IsTrue(RoomPresets.TryGet(id, out p), id);
            return p;
        }

        private static bool Has(List<PresetError> errors, PresetErrorCode code)
        {
            return errors.Any(x => x.Code == code);
        }

        private static List<string> RoomSignature(DungeonData d, string roomId)
        {
            RoomData r = d.Rooms.First(x => x.Id == roomId);
            var sig = new List<string> { r.Size.W + "x" + r.Size.H };
            sig.AddRange(r.Tiles);
            sig.AddRange(r.Entities.Select(e => e.Type + "@" + e.Pos.X + "," + e.Pos.Y));
            return sig;
        }

        // ---- 내장 프리셋 ----

        [Test]
        public void BuiltIn_AllPassValidatorAndHaveUniqueIds()
        {
            Assert.GreaterOrEqual(RoomPresets.BuiltIn.Count, 5);
            Assert.AreEqual(RoomPresets.BuiltIn.Count, RoomPresets.BuiltIn.Select(p => p.Id).Distinct().Count());
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                Assert.IsTrue(p.IsBuiltIn, p.Id);
                Assert.AreEqual(p.Id, p.Room.Id);
                Assert.AreEqual(0, RoomPresetValidator.Validate(p).Count, p.Id + ": " + string.Join(";", RoomPresetValidator.Validate(p)));
            }
        }

        [Test]
        public void BuiltIn_ApplyToEmptyDungeonKeepsInvariants()
        {
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                DungeonEditor e = EditUtil.New();
                EditResult r = e.AddRoomFromPreset(p);
                EditUtil.AssertOk(r);
                EditUtil.AssertInvariants(e);
                EditUtil.RoundTrip(e.Snapshot());
                Assert.AreEqual(0, DungeonValidator.Validate(e.Snapshot()).Count, p.Id);
            }
        }

        [Test]
        public void BuiltIn_TryGetUnknownOrNull()
        {
            RoomPreset p;
            Assert.IsFalse(RoomPresets.TryGet("nope", out p));
            Assert.IsFalse(RoomPresets.TryGet(null, out p));
        }

        // ---- 검증기 거절 ----

        private static RoomPreset Mutated(Action<RoomPreset> change)
        {
            RoomPreset p = Custom("c1", 9, 7,
                Ent("a", EntityType.KeySmall, 2, 2),
                new EntityData { Id = "d", Type = EntityType.DoorLocked, Pos = new GridPos(6, 3), Params = new EntityParams { Lock = LockNames.KeySmall } },
                new EntityData { Id = "s", Type = EntityType.Switch, Pos = new GridPos(2, 4), Params = new EntityParams { Targets = new List<string> { "ds" } } },
                Ent("ds", EntityType.DoorSwitch, 6, 4));
            Assert.AreEqual(0, RoomPresetValidator.Validate(p).Count, "the base sample must be valid");
            change(p);
            return p;
        }

        [Test]
        public void Validator_RejectsEachBrokenRule()
        {
            var cases = new List<KeyValuePair<PresetErrorCode, Action<RoomPreset>>>
            {
                Case(PresetErrorCode.InvalidId, p => p.Id = "a/b"),
                Case(PresetErrorCode.InvalidId, p => p.Id = null),
                Case(PresetErrorCode.SizeOutOfRange, p => p.Room.Size = new GridSize(2, 7)),
                Case(PresetErrorCode.SizeOutOfRange, p => p.Room.Size = new GridSize(17, 7)),
                Case(PresetErrorCode.TilesMismatch, p => p.Room.Tiles.RemoveAt(0)),
                Case(PresetErrorCode.TilesMismatch, p => p.Room.Tiles[2] = "#."),
                Case(PresetErrorCode.UnknownTile, p => p.Room.Tiles[2] = "#...X...#"),
                Case(PresetErrorCode.HasLayout, p => p.Room.Layout = new LayoutData(0, 0)),
                Case(PresetErrorCode.NullEntity, p => p.Room.Entities.Add(null)),
                Case(PresetErrorCode.EmptyEntityId, p => p.Room.Entities[0].Id = ""),
                Case(PresetErrorCode.DuplicateEntityId, p => p.Room.Entities[1].Id = "a"),
                Case(PresetErrorCode.UnsupportedType, p => p.Room.Entities[0].Type = EntityType.HookPoint),
                Case(PresetErrorCode.UnsupportedType, p => p.Room.Entities[0].Type = (EntityType)99),
                Case(PresetErrorCode.PositionOutOfRange, p => p.Room.Entities[0].Pos = new GridPos(9, 2)),
                Case(PresetErrorCode.NotFloor, p => p.Room.Entities[0].Pos = new GridPos(0, 0)),
                Case(PresetErrorCode.CellShared, p => p.Room.Entities[1].Pos = new GridPos(2, 2)),
                Case(PresetErrorCode.TooManyEntities, p =>
                {
                    for (int i = 0; i < DungeonLimits.MaxEntitiesPerRoom; i++)
                    {
                        p.Room.Entities.Add(Ent("x" + i, EntityType.EnemyBasic, 1, 1));
                    }
                }),
                Case(PresetErrorCode.TooManyBlockResets, p =>
                {
                    p.Room.Entities.Add(Ent("r1", EntityType.BlockReset, 1, 1));
                    p.Room.Entities.Add(Ent("r2", EntityType.BlockReset, 7, 5));
                }),
                Case(PresetErrorCode.AdjacentBlockAndReset, p =>
                {
                    p.Room.Entities.Add(Ent("b", EntityType.PushBlock, 4, 1));
                    p.Room.Entities.Add(Ent("r", EntityType.BlockReset, 5, 1));
                }),
                Case(PresetErrorCode.InvalidParams, p => p.Room.Entities[1].Params = null),
                Case(PresetErrorCode.InvalidParams, p => p.Room.Entities[1].Params.Lock = "gold"),
                Case(PresetErrorCode.InvalidParams, p => p.Room.Entities[2].Params = null),
                Case(PresetErrorCode.InvalidParams, p => p.Room.Entities[0].Params = new EntityParams { Lock = LockNames.KeySmall }),
                Case(PresetErrorCode.InvalidTarget, p => p.Room.Entities[2].Params.Targets[0] = "nope"),
                Case(PresetErrorCode.InvalidTarget, p => p.Room.Entities[2].Params.Targets[0] = "a"),
                Case(PresetErrorCode.InvalidTarget, p => p.Room.Entities[2].Params.Targets.Add("ds"))
            };

            foreach (var c in cases)
            {
                RoomPreset p = Mutated(c.Value);
                List<PresetError> errors = RoomPresetValidator.Validate(p);
                Assert.IsTrue(Has(errors, c.Key), c.Key + " expected, got: " + string.Join(";", errors));
            }
        }

        private static KeyValuePair<PresetErrorCode, Action<RoomPreset>> Case(PresetErrorCode code, Action<RoomPreset> change)
        {
            return new KeyValuePair<PresetErrorCode, Action<RoomPreset>>(code, change);
        }

        [Test]
        public void Validator_NullPresetsDoNotThrow()
        {
            Assert.IsTrue(Has(RoomPresetValidator.Validate(null), PresetErrorCode.NullPreset));
            Assert.IsTrue(Has(RoomPresetValidator.Validate(new RoomPreset { Id = "a" }), PresetErrorCode.NullPreset));
        }

        [Test]
        public void Validator_AllowsSwitchWithoutTargets()
        {
            RoomPreset p = Custom("c1", 5, 5, new EntityData { Id = "s", Type = EntityType.Switch, Pos = new GridPos(2, 2), Params = new EntityParams { Targets = new List<string>() } });
            Assert.AreEqual(0, RoomPresetValidator.Validate(p).Count);
        }

        // ---- AddRoomFromPreset ----

        [Test]
        public void AddRoomFromPreset_EmptyMatchesPlainAddRoom()
        {
            DungeonEditor a = EditUtil.New();
            DungeonEditor b = EditUtil.New();
            EditResult ra = a.AddRoomFromPreset(Builtin(RoomPresets.EmptyId));
            EditResult rb = b.AddRoom(9, 7);
            EditUtil.AssertOk(ra);
            Assert.AreEqual(rb.NewId, ra.NewId);
            Assert.AreEqual(EditUtil.Json(b), EditUtil.Json(a));
        }

        [Test]
        public void AddRoomFromPreset_AssignsUniqueIdsAndMapsSwitchTargets()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.KeySmall, 3, 3));
            EditResult r = e.AddRoomFromPreset(Builtin(RoomPresets.SwitchDoorId));
            EditUtil.AssertOk(r);
            DungeonData d = e.Snapshot();
            var ids = d.Rooms.SelectMany(x => x.Entities).Select(x => x.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            RoomData room = d.Rooms.First(x => x.Id == r.NewId);
            EntityData sw = room.Entities.First(x => x.Type == EntityType.Switch);
            EntityData door = room.Entities.First(x => x.Type == EntityType.DoorSwitch);
            CollectionAssert.AreEqual(new[] { door.Id }, sw.Params.Targets);
            Assert.AreEqual("e2", sw.Id);
            Assert.AreEqual("e3", door.Id);
        }

        [Test]
        public void AddRoomFromPreset_DoesNotTouchOtherRoomsAutoLinks()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(6, 6));
            string lonely = e.PlaceEntity("r2", EntityType.Switch, 2, 2).NewId;
            CollectionAssert.IsEmpty(e.SwitchTargets(lonely));
            EditUtil.AssertOk(e.AddRoomFromPreset(Builtin(RoomPresets.SwitchDoorId)));
            CollectionAssert.IsEmpty(e.SwitchTargets(lonely), "the preset's door must not be linked to an unpaired switch elsewhere");
        }

        [Test]
        public void AddRoomFromPreset_TwiceIsDeterministicAndUndoIsOneStep()
        {
            DungeonEditor a = EditUtil.New();
            DungeonEditor b = EditUtil.New();
            foreach (DungeonEditor e in new[] { a, b })
            {
                EditUtil.AssertOk(e.AddRoomFromPreset(Builtin(RoomPresets.GuardId)));
                EditUtil.AssertOk(e.AddRoomFromPreset(Builtin(RoomPresets.GuardId)));
            }

            Assert.AreEqual(EditUtil.Json(a), EditUtil.Json(b));
            string twoRooms = EditUtil.Json(a);
            EditUtil.AssertOk(a.Undo());
            Assert.AreEqual(2, a.Snapshot().Rooms.Count);
            EditUtil.AssertOk(a.Redo());
            Assert.AreEqual(twoRooms, EditUtil.Json(a));
        }

        [Test]
        public void AddRoomFromPreset_Failures_AreAtomic()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(null), EditError.UnknownPreset);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(null, 1, 0), EditError.UnknownPreset);
            RoomPreset bad = Custom("c1", 9, 7, Ent("a", EntityType.KeySmall, 0, 0));
            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(bad), EditError.InvalidPreset);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(Builtin(RoomPresets.EmptyId), 0, 0), EditError.Occupied);
            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(Builtin(RoomPresets.EmptyId), 999, 0), EditError.InvalidLayout);
        }

        [Test]
        public void AddRoomFromPreset_RoomLimitFailsAtomically()
        {
            DungeonEditor e = EditUtil.New();
            for (int i = 1; i < DungeonLimits.MaxRooms; i++)
            {
                EditUtil.AssertOk(e.AddRoomFromPreset(Builtin(RoomPresets.EmptyId)));
            }

            EditUtil.AssertFailsAtomically(e, () => e.AddRoomFromPreset(Builtin(RoomPresets.GuardId)), EditError.TooManyRooms);
        }

        [Test]
        public void AddRoomFromPreset_DoesNotShareStateWithPreset()
        {
            DungeonEditor e = EditUtil.New();
            RoomPreset p = Builtin(RoomPresets.GuardId);
            EditResult r = e.AddRoomFromPreset(p);
            EditUtil.AssertOk(r);
            EditUtil.AssertOk(e.RemoveEntity(e.Snapshot().Rooms.First(x => x.Id == r.NewId).Entities[0].Id));
            Assert.AreEqual(2, p.Room.Entities.Count, "editing the dungeon must not change the built-in preset");
            Assert.AreEqual("e1", p.Room.Entities[0].Id);
        }

        // ---- ApplyPresetToRoom ----

        private static DungeonEditor TwoRooms()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            return e;
        }

        [Test]
        public void ApplyPresetToRoom_ReplacesContentKeepsIdAndSlot()
        {
            DungeonEditor e = TwoRooms();
            EditUtil.AssertOk(e.PlaceEntity("r2", EntityType.EnemyBasic, 2, 2));
            GridPos slot;
            Assert.IsTrue(e.TryGetRoomLayout("r2", out slot));
            EditResult r = e.ApplyPresetToRoom("r2", Builtin(RoomPresets.KeyDoorId));
            EditUtil.AssertOk(r);
            EditUtil.AssertInvariants(e);
            DungeonData d = e.Snapshot();
            RoomData room = d.Rooms.First(x => x.Id == "r2");
            Assert.AreEqual(new GridSize(9, 7), room.Size);
            Assert.AreEqual(7, room.Tiles.Count);
            Assert.AreEqual(2, room.Entities.Count);
            Assert.IsFalse(room.Entities.Any(x => x.Type == EntityType.EnemyBasic));
            Assert.AreEqual(slot.X, room.Layout.X);
            Assert.AreEqual(slot.Y, room.Layout.Y);
            var ids = d.Rooms.SelectMany(x => x.Entities).Select(x => x.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            Assert.IsNull(e.SwitchTargets("e1"), "the old enemy id must be gone");
        }

        [Test]
        public void ApplyPresetToRoom_UndoRestoresInOneStep()
        {
            DungeonEditor e = TwoRooms();
            EditUtil.AssertOk(e.PlaceEntity("r2", EntityType.EnemyBasic, 2, 2));
            string before = EditUtil.Json(e);
            EditUtil.AssertOk(e.ApplyPresetToRoom("r2", Builtin(RoomPresets.GuardId)));
            EditUtil.AssertOk(e.Undo());
            Assert.AreEqual(before, EditUtil.Json(e));
        }

        [Test]
        public void ApplyPresetToRoom_RefusesStartGoalAndLinks()
        {
            DungeonEditor e = TwoRooms();
            RoomPreset p = Builtin(RoomPresets.GuardId);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r1", p), EditError.RoomHasStartOrGoal);

            EditUtil.AssertOk(e.AddRoom(5, 5));
            EditUtil.AssertOk(e.AddLink("r2", 1, 1, "r3", 1, 1, false));
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r2", p), EditError.RoomHasLinks);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r3", p), EditError.RoomHasLinks);

            EditUtil.AssertOk(e.RemoveLink(0));
            EditUtil.AssertOk(e.ApplyPresetToRoom("r2", p));
        }

        [Test]
        public void ApplyPresetToRoom_RefusesExternalSwitchTargetsBothDirections()
        {
            DungeonEditor e = TwoRooms();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            string sw = e.PlaceEntity("r2", EntityType.Switch, 2, 2).NewId;
            EditResult door = e.PlaceEntity("r3", EntityType.DoorSwitch, 2, 2);
            Assert.AreEqual(sw, door.AutoLinkedId, "setup: the switch in r2 targets the door in r3");
            RoomPreset p = Builtin(RoomPresets.GuardId);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r2", p), EditError.RoomHasExternalTargets);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r3", p), EditError.RoomHasExternalTargets);

            // 같은 방 안의 스위치-문은 방 밖과 이어진 것이 아니므로 덮어쓸 수 있다.
            DungeonEditor f = TwoRooms();
            string s2 = f.PlaceEntity("r2", EntityType.Switch, 1, 1).NewId;
            Assert.IsNotNull(f.PlaceEntity("r2", EntityType.DoorSwitch, 2, 2).AutoLinkedId);
            EditUtil.AssertOk(f.ApplyPresetToRoom("r2", p));
            Assert.IsNull(f.SwitchTargets(s2));
        }

        [Test]
        public void CanOverwriteRoom_ReportsTheSameReasonsWithoutChangingAnything()
        {
            DungeonEditor e = TwoRooms();
            EditUtil.AssertOk(e.AddRoom(5, 5));
            string before = EditUtil.Json(e);
            int rev = e.Revision;
            Assert.AreEqual(EditError.RoomHasStartOrGoal, e.CanOverwriteRoom("r1"));
            Assert.AreEqual(EditError.UnknownRoom, e.CanOverwriteRoom("zz"));
            Assert.AreEqual(EditError.UnknownRoom, e.CanOverwriteRoom(null));
            Assert.AreEqual(EditError.None, e.CanOverwriteRoom("r2"));
            EditUtil.AssertOk(e.AddLink("r2", 1, 1, "r3", 1, 1, false));
            Assert.AreEqual(EditError.RoomHasLinks, e.CanOverwriteRoom("r3"));
            EditUtil.AssertOk(e.RemoveLink(0));
            string sw = e.PlaceEntity("r2", EntityType.Switch, 2, 2).NewId;
            Assert.IsNotNull(e.PlaceEntity("r3", EntityType.DoorSwitch, 2, 2).AutoLinkedId);
            Assert.AreEqual(EditError.RoomHasExternalTargets, e.CanOverwriteRoom("r2"));
            Assert.AreEqual(EditError.RoomHasExternalTargets, e.CanOverwriteRoom("r3"));
            Assert.IsNotNull(sw);
            Assert.AreNotEqual(before, EditUtil.Json(e));
            int rev2 = e.Revision;
            e.CanOverwriteRoom("r2");
            Assert.AreEqual(rev2, e.Revision, "the check must not touch the editor");
            Assert.Greater(rev2, rev);
        }

        [Test]
        public void ApplyPresetToRoom_UnknownRoomAndPresetFailuresAreAtomic()
        {
            DungeonEditor e = TwoRooms();
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("zz", Builtin(RoomPresets.GuardId)), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom(null, Builtin(RoomPresets.GuardId)), EditError.UnknownRoom);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r2", null), EditError.UnknownPreset);
            EditUtil.AssertFailsAtomically(e, () => e.ApplyPresetToRoom("r2", Custom("c1", 9, 7, Ent("a", EntityType.KeySmall, 0, 0))), EditError.InvalidPreset);
        }

        // ---- CapturePreset ----

        [Test]
        public void CapturePreset_DropsStartGoalLinksAndExternalTargets()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.KeySmall, 3, 3));
            EditUtil.AssertOk(e.AddRoom(5, 5));
            string sw = e.PlaceEntity("r1", EntityType.Switch, 4, 3).NewId;
            string inRoom = e.PlaceEntity("r1", EntityType.DoorSwitch, 5, 3).NewId;
            string outside = e.PlaceEntity("r2", EntityType.DoorSwitch, 2, 2).NewId;
            EditUtil.AssertOk(e.SetSwitchTargets(sw, new[] { inRoom, outside }));
            EditUtil.AssertOk(e.AddLink("r1", 2, 4, "r2", 1, 1, false));
            string before = EditUtil.Json(e);
            int rev = e.Revision;

            RoomPreset p = e.CapturePreset("r1", "u1");
            Assert.IsNotNull(p);
            Assert.IsFalse(p.IsBuiltIn);
            Assert.IsNull(p.Room.Layout);
            Assert.AreEqual(0, RoomPresetValidator.Validate(p).Count);
            EntityData captured = p.Room.Entities.First(x => x.Type == EntityType.Switch);
            CollectionAssert.AreEqual(new[] { inRoom }, captured.Params.Targets);
            Assert.AreEqual(before, EditUtil.Json(e), "capturing must not change the editor");
            Assert.AreEqual(rev, e.Revision);
        }

        [Test]
        public void CapturePreset_RejectsUnknownRoomAndBadId()
        {
            DungeonEditor e = EditUtil.New();
            Assert.IsNull(e.CapturePreset("zz", "u1"));
            Assert.IsNull(e.CapturePreset(null, "u1"));
            Assert.IsNull(e.CapturePreset("r1", "a/b"));
            Assert.IsNull(e.CapturePreset("r1", null));
        }

        [Test]
        public void CapturePreset_ThenApply_RebuildsTheSameRoom()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.AddRoom(7, 6));
            EditUtil.AssertOk(e.PlaceEntity("r2", EntityType.KeySmall, 2, 2));
            EditUtil.AssertOk(e.PlaceEntity("r2", EntityType.EnemyBasic, 4, 3));
            EditUtil.AssertOk(e.SetTile("r2", 3, 3, '~'));
            RoomPreset p = e.CapturePreset("r2", "u1");
            Assert.IsNotNull(p);

            EditResult added = e.AddRoomFromPreset(p);
            EditUtil.AssertOk(added);
            DungeonData d = e.Snapshot();
            CollectionAssert.AreEqual(RoomSignature(d, "r2"), RoomSignature(d, added.NewId));

            EditUtil.AssertOk(e.AddRoom(5, 5));
            EditUtil.AssertOk(e.ApplyPresetToRoom("r4", p));
            d = e.Snapshot();
            CollectionAssert.AreEqual(RoomSignature(d, "r2"), RoomSignature(d, "r4"));
        }

        // ---- 파일 읽기/쓰기 ----

        [Test]
        public void PresetFile_RoundTripsEveryBuiltIn()
        {
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                string json = DungeonWriter.WritePreset(p.Room);
                RoomData back;
                List<ReadError> errors;
                Assert.IsTrue(DungeonReader.TryReadPreset(json, out back, out errors), p.Id + ": " + string.Join(";", errors));
                Assert.AreEqual(json, DungeonWriter.WritePreset(back));
                Assert.AreEqual(0, RoomPresetValidator.Validate(new RoomPreset { Id = p.Id, Room = back }).Count);
            }
        }

        private static string GoodJson()
        {
            return DungeonWriter.WritePreset(Builtin(RoomPresets.KeyDoorId).Room);
        }

        private static void AssertReadFails(string json, ReadErrorCode expected)
        {
            RoomData room;
            List<ReadError> errors;
            Assert.IsFalse(DungeonReader.TryReadPreset(json, out room, out errors), "should fail with " + expected);
            Assert.IsNull(room);
            Assert.IsTrue(errors.Any(x => x.Code == expected), expected + " expected, got: " + string.Join(";", errors));
        }

        [Test]
        public void PresetFile_RejectsMalformedAndUntrustedInput()
        {
            string good = GoodJson();
            AssertReadFails(null, ReadErrorCode.InvalidJson);
            AssertReadFails("", ReadErrorCode.InvalidJson);
            AssertReadFails(good.Substring(0, good.Length / 2), ReadErrorCode.InvalidJson);
            AssertReadFails("[1]", ReadErrorCode.NotAnObject);
            AssertReadFails(good.Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"extra\": 1,"), ReadErrorCode.UnknownField);
            AssertReadFails(good.Replace("\"id\": \"key_door\"", "\"id\": \"key_door\", \"id\": \"x\""), ReadErrorCode.DuplicateField);
            AssertReadFails(good.Replace("\"w\": 9", "\"w\": \"9\""), ReadErrorCode.WrongFieldType);
            AssertReadFails(good.Replace("\"key_small\"", "\"bogus\""), ReadErrorCode.UnknownEntityType);
            AssertReadFails(good.Replace("\"schemaVersion\": 1,", ""), ReadErrorCode.MissingField);
            AssertReadFails(good.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2"), ReadErrorCode.WrongFieldType);
            AssertReadFails(good.Replace("\n}", ",\n}"), ReadErrorCode.InvalidJson);
            AssertReadFails("{\"schemaVersion\":1,\"room\":" + new string('[', 40) + new string(']', 40) + "}", ReadErrorCode.DepthExceeded);
        }

        [Test]
        public void PresetFile_SizeLimitIsThePresetLimit()
        {
            string pad = new string('x', DungeonLimits.MaxPresetFileBytes);
            AssertReadFails(GoodJson().Replace("\"schemaVersion\": 1", "\"schemaVersion\": 1, \"p\": \"" + pad + "\""), ReadErrorCode.FileTooLarge);
        }

        [Test]
        public void PresetFile_NeverThrowsOnArbitraryText()
        {
            var rng = new Random(7);
            string good = GoodJson();
            for (int i = 0; i < 300; i++)
            {
                var sb = new StringBuilder(good);
                int edits = 1 + rng.Next(4);
                for (int k = 0; k < edits; k++)
                {
                    int at = rng.Next(sb.Length);
                    switch (rng.Next(3))
                    {
                        case 0: sb.Remove(at, 1); break;
                        case 1: sb.Insert(at, "{}[],:\"x0-"[rng.Next(10)]); break;
                        default: sb[at] = "{}[],:\"x0-"[rng.Next(10)]; break;
                    }
                }

                RoomData room;
                List<ReadError> errors;
                bool ok = DungeonReader.TryReadPreset(sb.ToString(), out room, out errors);
                if (ok)
                {
                    RoomPresetValidator.Validate(new RoomPreset { Id = "c1", Room = room });
                }
            }
        }

        // ---- 사용자 프리셋 모음 ----

        private static RoomPreset UserPreset(string id)
        {
            RoomPreset p = Custom(id, 7, 6, Ent("a", EntityType.KeySmall, 2, 2));
            return p;
        }

        [Test]
        public void Library_SaveLoadDeleteRoundTrip()
        {
            var storage = new MemoryPresetStorage();
            var lib = new PresetLibrary(storage);
            Assert.AreEqual("u1", lib.NextUserId());
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(UserPreset("u1")));
            Assert.AreEqual("u2", lib.NextUserId());
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(UserPreset("u2")));
            List<RoomPreset> loaded = lib.Load();
            CollectionAssert.AreEqual(new[] { "u1", "u2" }, loaded.Select(x => x.Id).ToArray());
            Assert.IsTrue(loaded.All(x => !x.IsBuiltIn));
            Assert.AreEqual(PresetStoreResult.Ok, lib.Delete("u1"));
            Assert.AreEqual(PresetStoreResult.NotFound, lib.Delete("u1"));
            Assert.AreEqual(1, lib.Load().Count);
            Assert.AreEqual("u3", lib.NextUserId(), "ids are not reused below the max");
        }

        [Test]
        public void Library_NextIdSkipsUnreadableFiles()
        {
            var storage = new MemoryPresetStorage();
            storage.TryWrite("u7", "not json");
            var lib = new PresetLibrary(storage);
            Assert.AreEqual("u8", lib.NextUserId());
            Assert.AreEqual(0, lib.Load().Count);
        }

        [Test]
        public void Library_SkipsInvalidAndMismatchedFiles()
        {
            var storage = new MemoryPresetStorage();
            var lib = new PresetLibrary(storage);
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(UserPreset("u1")));
            storage.TryWrite("u2", "{");
            RoomPreset wrongId = UserPreset("u9");
            storage.TryWrite("u3", DungeonWriter.WritePreset(wrongId.Room));
            RoomPreset invalid = UserPreset("u4");
            invalid.Room.Entities[0].Pos = new GridPos(0, 0);
            storage.TryWrite("u4", DungeonWriter.WritePreset(invalid.Room));
            CollectionAssert.AreEqual(new[] { "u1" }, lib.Load().Select(x => x.Id).ToArray());
        }

        [Test]
        public void Library_Limits_AndFailures()
        {
            var storage = new MemoryPresetStorage();
            var lib = new PresetLibrary(storage);
            for (int i = 1; i <= DungeonLimits.MaxUserPresets; i++)
            {
                Assert.AreEqual(PresetStoreResult.Ok, lib.Save(UserPreset(lib.NextUserId())));
            }

            Assert.AreEqual(PresetStoreResult.TooMany, lib.Save(UserPreset(lib.NextUserId())));
            Assert.AreEqual(DungeonLimits.MaxUserPresets, storage.List().Count);
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(UserPreset("u1")), "overwriting an existing id is not a new preset");

            var lib2 = new PresetLibrary(new MemoryPresetStorage { FailWrites = true });
            Assert.AreEqual(PresetStoreResult.WriteFailed, lib2.Save(UserPreset("u1")));
            Assert.AreEqual(PresetStoreResult.Invalid, lib2.Save(null));
            Assert.AreEqual(PresetStoreResult.Invalid, lib2.Save(Builtin(RoomPresets.EmptyId)));
            Assert.AreEqual(PresetStoreResult.Invalid, lib2.Save(Custom("a/b", 5, 5)));
        }

        [Test]
        public void Storage_RejectsBadKeys()
        {
            var storage = new MemoryPresetStorage();
            Assert.IsFalse(storage.TryWrite("../x", "{}"));
            Assert.IsFalse(storage.TryWrite("", "{}"));
            string json;
            Assert.IsFalse(storage.TryRead("../x", out json));
            Assert.IsFalse(storage.Delete("../x"));
        }

        // ---- 썸네일 ----

        [Test]
        public void Thumbnail_BuiltInsHaveRoomSizeAndWallBorder()
        {
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                PresetThumbnail t = PresetThumbnail.Build(p.Room);
                Assert.AreEqual(p.Room.Size.W, t.W);
                Assert.AreEqual(p.Room.Size.H, t.H);
                for (int x = 0; x < t.W; x++)
                {
                    Assert.AreEqual(ThumbCell.Wall, t.At(x, 0), p.Id);
                    Assert.AreEqual(ThumbCell.Wall, t.At(x, t.H - 1), p.Id);
                }

                for (int y = 0; y < t.H; y++)
                {
                    Assert.AreEqual(ThumbCell.Wall, t.At(0, y), p.Id);
                    Assert.AreEqual(ThumbCell.Wall, t.At(t.W - 1, y), p.Id);
                }
            }
        }

        [Test]
        public void Thumbnail_EntityCellsUseTheirKind()
        {
            PresetThumbnail t = PresetThumbnail.Build(Builtin(RoomPresets.KeyDoorId).Room);
            Assert.AreEqual(ThumbCell.Key, t.At(2, 3));
            Assert.AreEqual(ThumbCell.Door, t.At(6, 3));
            Assert.AreEqual(ThumbCell.Floor, t.At(4, 3));
            t = PresetThumbnail.Build(Builtin(RoomPresets.SwitchDoorId).Room);
            Assert.AreEqual(ThumbCell.Switch, t.At(2, 3));
            t = PresetThumbnail.Build(Builtin(RoomPresets.PushBlockId).Room);
            Assert.AreEqual(ThumbCell.Block, t.At(3, 3));
            Assert.AreEqual(ThumbCell.Reset, t.At(6, 1));
            t = PresetThumbnail.Build(Builtin(RoomPresets.GuardId).Room);
            Assert.AreEqual(ThumbCell.Enemy, t.At(3, 2));
        }

        [Test]
        public void Thumbnail_IsDeterministicAndSafeOnBrokenRooms()
        {
            RoomData room = Builtin(RoomPresets.GuardId).Room;
            PresetThumbnail a = PresetThumbnail.Build(room);
            PresetThumbnail b = PresetThumbnail.Build(room);
            for (int y = 0; y < a.H; y++)
            {
                for (int x = 0; x < a.W; x++)
                {
                    Assert.AreEqual(a.At(x, y), b.At(x, y));
                }
            }

            Assert.IsNull(PresetThumbnail.Build(null));
            var broken = new RoomData { Id = "x", Size = new GridSize(4, 4), Tiles = new List<string> { "#" }, Entities = new List<EntityData> { null, Ent("e", EntityType.Boss, 99, 99), Ent("f", EntityType.Boss, 1, 1) } };
            PresetThumbnail t = PresetThumbnail.Build(broken);
            Assert.AreEqual(ThumbCell.Boss, t.At(1, 1));
            Assert.IsNull(PresetThumbnail.Build(new RoomData { Size = new GridSize(0, 0) }));
        }
    }
}
