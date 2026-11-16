using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DBV.Core.Dungeon;

namespace DBV.Core.Tests.Dungeon
{
    /// <summary>
    /// 구조 검증 규칙 테스트(docs/specs/DUNGEON_SCHEMA.md §2). 규칙마다 정상 샘플과 비정상 샘플을 둔다.
    /// 비정상 샘플은 의도한 오류 코드와 경로를 정확히 낸다. 순수 NUnit만 사용한다.
    /// </summary>
    public class DungeonValidatorTests
    {
        // ---- 샘플 빌더 -------------------------------------------------------

        private static List<string> Tiles(int w, int h)
        {
            var rows = new List<string>();
            for (int y = 0; y < h; y++)
            {
                rows.Add(new string(TileLegend.Floor, w));
            }

            return rows;
        }

        private static RoomData Room(string id, int w = 5, int h = 4)
        {
            return new RoomData
            {
                Id = id,
                Size = new GridSize(w, h),
                Tiles = Tiles(w, h),
                Entities = new List<EntityData>()
            };
        }

        private static EntityData Entity(string id, EntityType type, int x, int y)
        {
            return new EntityData { Id = id, Type = type, Pos = new GridPos(x, y) };
        }

        /// <summary>정상 샘플: 방 2개, 엔티티 4개(열쇠, 잠긴 문, 스위치, 스위치 문), 연결 1개.</summary>
        private static DungeonData Valid()
        {
            RoomData r1 = Room("r1");
            r1.Entities.Add(Entity("e1", EntityType.KeySmall, 3, 2));
            r1.Entities.Add(new EntityData
            {
                Id = "e2",
                Type = EntityType.DoorLocked,
                Pos = new GridPos(4, 1),
                Params = new EntityParams { Lock = "key_small" }
            });
            r1.Entities.Add(new EntityData
            {
                Id = "e3",
                Type = EntityType.Switch,
                Pos = new GridPos(2, 2),
                Params = new EntityParams { Targets = new List<string> { "e4" } }
            });
            r1.Entities.Add(Entity("e4", EntityType.DoorSwitch, 0, 1));

            return new DungeonData
            {
                SchemaVersion = DungeonLimits.SupportedSchemaVersion,
                Id = "d-1",
                Name = "첫 번째 던전",
                Author = new AuthorData { Id = "u1", Name = "작성자" },
                Rooms = new List<RoomData> { r1, Room("r2") },
                Links = new List<LinkData>
                {
                    new LinkData
                    {
                        From = new EndpointData { Room = "r1", Pos = new GridPos(4, 1) },
                        To = new EndpointData { Room = "r2", Pos = new GridPos(0, 1) }
                    }
                },
                Start = new EndpointData { Room = "r1", Pos = new GridPos(1, 1) },
                Goal = new GoalData { Room = "r2", Pos = new GridPos(2, 2), Type = GoalType.Exit }
            };
        }

        private static void AssertSingleError(DungeonData dungeon, ValidationCode code, string path)
        {
            List<ValidationError> errors = DungeonValidator.Validate(dungeon);
            Assert.AreEqual(1, errors.Count, "expected exactly one error, got: " + string.Join(" | ", errors));
            Assert.AreEqual(code, errors[0].Code);
            Assert.AreEqual(path, errors[0].Path);
            Assert.IsNotEmpty(errors[0].Message);
        }

        private static void AssertValid(DungeonData dungeon)
        {
            List<ValidationError> errors = DungeonValidator.Validate(dungeon);
            Assert.IsEmpty(errors, string.Join(" | ", errors));
        }

        // ---- 정상 샘플 -------------------------------------------------------

        [Test]
        public void Valid_Sample_HasNoErrors()
        {
            AssertValid(Valid());
        }

        [Test]
        public void Valid_AtLimits_HasNoErrors()
        {
            DungeonData d = Valid();
            d.Name = new string('a', DungeonLimits.MaxNameLength);
            d.Rooms = new List<RoomData>();
            for (int i = 0; i < DungeonLimits.MaxRooms; i++)
            {
                d.Rooms.Add(Room("r" + i, DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight));
            }

            for (int i = 0; i < DungeonLimits.MaxEntitiesPerRoom; i++)
            {
                d.Rooms[0].Entities.Add(Entity("e" + i, EntityType.PushBlock, i % DungeonLimits.MaxRoomWidth, 0));
            }

            d.Links.Clear();
            d.Start = new EndpointData { Room = "r0", Pos = new GridPos(0, 0) };
            d.Goal = new GoalData { Room = "r1", Pos = new GridPos(15, 11), Type = GoalType.Boss };

            AssertValid(d);
        }

        [Test]
        public void Validate_IsDeterministic()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Pos = new GridPos(99, 99);
            d.Links[0].To.Room = "nope";

            string a = string.Join("|", DungeonValidator.Validate(d));
            string b = string.Join("|", DungeonValidator.Validate(d));

            Assert.AreEqual(a, b);
        }

        // ---- schemaVersion / 이름 / id --------------------------------------

        [Test]
        public void UnsupportedSchemaVersion_IsRejected()
        {
            DungeonData d = Valid();
            d.SchemaVersion = 2;

            AssertSingleError(d, ValidationCode.UnsupportedSchemaVersion, "schemaVersion");
        }

        [Test]
        public void NameTooLong_IsRejected()
        {
            DungeonData d = Valid();
            d.Name = new string('a', DungeonLimits.MaxNameLength + 1);

            AssertSingleError(d, ValidationCode.NameTooLong, "name");
        }

        [Test]
        public void EmptyDungeonId_IsRejected()
        {
            DungeonData d = Valid();
            d.Id = "";

            AssertSingleError(d, ValidationCode.EmptyId, "id");
        }

        // ---- id 중복 --------------------------------------------------------

        [Test]
        public void DuplicateRoomId_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms.Add(Room("r1"));

            AssertSingleError(d, ValidationCode.DuplicateRoomId, "rooms[2].id");
        }

        [Test]
        public void DuplicateEntityId_WithinRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[1].Id = "e1";

            AssertSingleError(d, ValidationCode.DuplicateEntityId, "rooms[0].entities[1].id");
        }

        [Test]
        public void DuplicateEntityId_AcrossRooms_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[1].Entities.Add(Entity("e1", EntityType.PushBlock, 1, 1));

            AssertSingleError(d, ValidationCode.DuplicateEntityId, "rooms[1].entities[0].id");
        }

        // ---- 존재하지 않는 방/엔티티 참조 ------------------------------------

        [Test]
        public void LinkToUnknownRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Links[0].To.Room = "r9";

            AssertSingleError(d, ValidationCode.UnknownRoomReference, "links[0].to.room");
        }

        [Test]
        public void LinkFromUnknownRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Links[0].From.Room = "r9";

            AssertSingleError(d, ValidationCode.UnknownRoomReference, "links[0].from.room");
        }

        [Test]
        public void StartInUnknownRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Start.Room = "r9";

            AssertSingleError(d, ValidationCode.UnknownRoomReference, "start.room");
        }

        [Test]
        public void GoalInUnknownRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Goal.Room = "r9";

            AssertSingleError(d, ValidationCode.UnknownRoomReference, "goal.room");
        }

        [Test]
        public void SwitchTargetingUnknownEntity_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params.Targets = new List<string> { "e4", "e99" };

            AssertSingleError(d, ValidationCode.UnknownEntityReference, "rooms[0].entities[2].params.targets[1]");
        }

        [Test]
        public void SwitchTargetingEntityInAnotherRoom_IsAccepted()
        {
            DungeonData d = Valid();
            d.Rooms[1].Entities.Add(Entity("e5", EntityType.DoorSwitch, 1, 1));
            d.Rooms[0].Entities[2].Params.Targets = new List<string> { "e4", "e5" };

            AssertValid(d);
        }

        // ---- 범위 밖 좌표 ---------------------------------------------------

        [TestCase(5, 0)]
        [TestCase(0, 4)]
        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        public void EntityOutOfRange_IsRejected(int x, int y)
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Pos = new GridPos(x, y);

            AssertSingleError(d, ValidationCode.PositionOutOfRange, "rooms[0].entities[0].pos");
        }

        [Test]
        public void EntityOnLastCell_IsAccepted()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Pos = new GridPos(4, 3);

            AssertValid(d);
        }

        [Test]
        public void LinkEndpointOutOfRange_IsRejected()
        {
            DungeonData d = Valid();
            d.Links[0].To.Pos = new GridPos(0, 4);

            AssertSingleError(d, ValidationCode.PositionOutOfRange, "links[0].to.pos");
        }

        [Test]
        public void StartOutOfRange_IsRejected()
        {
            DungeonData d = Valid();
            d.Start.Pos = new GridPos(5, 1);

            AssertSingleError(d, ValidationCode.PositionOutOfRange, "start.pos");
        }

        [Test]
        public void GoalOutOfRange_IsRejected()
        {
            DungeonData d = Valid();
            d.Goal.Pos = new GridPos(2, -1);

            AssertSingleError(d, ValidationCode.PositionOutOfRange, "goal.pos");
        }

        // ---- tiles ----------------------------------------------------------

        [Test]
        public void TilesWrongRowCount_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Tiles.RemoveAt(0);

            AssertSingleError(d, ValidationCode.TilesSizeMismatch, "rooms[0].tiles");
        }

        [Test]
        public void TilesWrongRowLength_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Tiles[2] = "....";

            AssertSingleError(d, ValidationCode.TilesSizeMismatch, "rooms[0].tiles[2]");
        }

        [Test]
        public void TilesUsingLegend_AreAccepted()
        {
            DungeonData d = Valid();
            d.Rooms[0].Tiles[0] = new string(TileLegend.Wall, 5);
            d.Rooms[0].Tiles[1] = "." + TileLegend.Pit + "..#";

            AssertValid(d);
        }

        [Test]
        public void TilesUnknownCharacter_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Tiles[1] = "..?..";

            AssertSingleError(d, ValidationCode.UnknownTile, "rooms[0].tiles[1]");
        }

        // ---- 크기/한도 ------------------------------------------------------

        [TestCase(0, 4)]
        [TestCase(5, 0)]
        [TestCase(-3, 4)]
        public void NonPositiveRoomSize_IsRejected(int w, int h)
        {
            DungeonData d = Valid();
            d.Rooms[1].Size = new GridSize(w, h);
            d.Rooms[1].Tiles = Tiles(Math.Max(w, 0), Math.Max(h, 0));
            d.Goal.Pos = new GridPos(0, 0);
            d.Links[0].To.Pos = new GridPos(0, 0);

            List<ValidationError> errors = DungeonValidator.Validate(d);

            Assert.IsTrue(errors.Any(e => e.Code == ValidationCode.InvalidRoomSize && e.Path == "rooms[1].size"),
                string.Join(" | ", errors));
        }

        [TestCase(DungeonLimits.MaxRoomWidth + 1, DungeonLimits.MaxRoomHeight)]
        [TestCase(DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight + 1)]
        public void RoomTooLarge_IsRejected(int w, int h)
        {
            DungeonData d = Valid();
            d.Rooms[1] = Room("r2", w, h);

            AssertSingleError(d, ValidationCode.RoomTooLarge, "rooms[1].size");
        }

        [Test]
        public void TooManyRooms_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms = new List<RoomData>();
            for (int i = 0; i <= DungeonLimits.MaxRooms; i++)
            {
                d.Rooms.Add(Room("r" + i));
            }

            d.Links.Clear();
            d.Start.Room = "r0";
            d.Goal.Room = "r1";

            AssertSingleError(d, ValidationCode.TooManyRooms, "rooms");
        }

        [Test]
        public void TooManyEntitiesInRoom_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[1] = Room("r2", DungeonLimits.MaxRoomWidth, DungeonLimits.MaxRoomHeight);
            for (int i = 0; i <= DungeonLimits.MaxEntitiesPerRoom; i++)
            {
                d.Rooms[1].Entities.Add(Entity("x" + i, EntityType.PushBlock, i % DungeonLimits.MaxRoomWidth, 0));
            }

            AssertSingleError(d, ValidationCode.TooManyEntities, "rooms[1].entities");
        }

        // ---- 엔티티 type ----------------------------------------------------

        [Test]
        public void UnknownEntityType_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Type = EntityType.Unknown;

            AssertSingleError(d, ValidationCode.UnknownEntityType, "rooms[0].entities[0].type");
        }

        [Test]
        public void UndefinedEntityTypeValue_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Type = (EntityType)999;

            AssertSingleError(d, ValidationCode.UnknownEntityType, "rooms[0].entities[0].type");
        }

        // ---- params 규칙 (docs/specs/DUNGEON_SCHEMA.md §2.3) ------------------------
        // Valid() 샘플: entities[1]=door_locked(lock), [2]=switch(targets=[e4]), [3]=door_switch, [0]=key_small

        [Test]
        public void DoorLocked_WithBossKeyLock_IsAccepted()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[1].Params.Lock = LockNames.KeyBoss;

            AssertValid(d);
        }

        [Test]
        public void Switch_WithMultipleDoorSwitchTargets_IsAccepted()
        {
            DungeonData d = Valid();
            d.Rooms[1].Entities.Add(Entity("e5", EntityType.DoorSwitch, 1, 1));
            d.Rooms[0].Entities[2].Params.Targets = new List<string> { "e4", "e5" };

            AssertValid(d);
        }

        [Test]
        public void DoorLocked_WithoutParams_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[1].Params = null;

            AssertSingleError(d, ValidationCode.InvalidLockParam, "rooms[0].entities[1].params");
        }

        [Test]
        public void DoorLocked_WithUnknownLock_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[1].Params.Lock = "banana";

            AssertSingleError(d, ValidationCode.InvalidLockParam, "rooms[0].entities[1].params.lock");
        }

        [Test]
        public void DoorLocked_WithTargets_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[1].Params.Targets = new List<string> { "e4" };

            AssertSingleError(d, ValidationCode.ParamsNotAllowed, "rooms[0].entities[1].params.targets");
        }

        [Test]
        public void Switch_WithoutParams_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params = null;

            AssertSingleError(d, ValidationCode.InvalidTargetsParam, "rooms[0].entities[2].params");
        }

        [Test]
        public void Switch_WithEmptyTargets_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params.Targets = new List<string>();

            AssertSingleError(d, ValidationCode.InvalidTargetsParam, "rooms[0].entities[2].params.targets");
        }

        [Test]
        public void Switch_TargetingNonDoorSwitch_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params.Targets = new List<string> { "e1" };

            AssertSingleError(d, ValidationCode.InvalidTargetsParam, "rooms[0].entities[2].params.targets[0]");
        }

        [Test]
        public void Switch_WithLock_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params.Lock = LockNames.KeySmall;

            AssertSingleError(d, ValidationCode.ParamsNotAllowed, "rooms[0].entities[2].params.lock");
        }

        [Test]
        public void KeyWithParams_IsRejected()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[0].Params = new EntityParams { Lock = LockNames.KeySmall };

            AssertSingleError(d, ValidationCode.ParamsNotAllowed, "rooms[0].entities[0].params");
        }

        [Test]
        public void Switch_UnknownTargetId_StillReportsUnknownEntityReference()
        {
            DungeonData d = Valid();
            d.Rooms[0].Entities[2].Params.Targets = new List<string> { "e99" };

            AssertSingleError(d, ValidationCode.UnknownEntityReference, "rooms[0].entities[2].params.targets[0]");
        }

        // ---- 신뢰하지 않는 입력: null 방어 -----------------------------------

        [Test]
        public void NullDungeon_ReportsError_WithoutThrowing()
        {
            AssertSingleError(null, ValidationCode.NullField, "$");
        }

        [Test]
        public void NullCollections_ReportErrors_WithoutThrowing()
        {
            var d = new DungeonData { SchemaVersion = DungeonLimits.SupportedSchemaVersion, Id = "d" };

            List<ValidationError> errors = null;
            Assert.DoesNotThrow(() => errors = DungeonValidator.Validate(d));

            string[] paths = errors.Where(e => e.Code == ValidationCode.NullField).Select(e => e.Path).ToArray();
            CollectionAssert.IsSupersetOf(paths, new[] { "name", "author", "rooms", "links", "start", "goal" });
        }

        [Test]
        public void NullElements_ReportErrors_WithoutThrowing()
        {
            DungeonData d = Valid();
            d.Rooms.Add(null);
            d.Rooms[0].Entities.Add(null);
            d.Rooms[0].Tiles.Add(null);
            d.Links.Add(null);

            Assert.DoesNotThrow(() => DungeonValidator.Validate(d));
            Assert.IsTrue(DungeonValidator.Validate(d).Any(e => e.Code == ValidationCode.NullField));
        }
    }
}
