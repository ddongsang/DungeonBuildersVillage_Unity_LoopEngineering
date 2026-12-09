using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/_archive/entity-facing.md 1단계(데이터): 스키마, 읽기/검증/쓰기, 자동 규칙, 복제, 불변식.</summary>
    public class EntityFacingTests
    {
        private const string AllEntities = "02_all_entities.json";

        private static DungeonData Load(string name)
        {
            DungeonLoadResult r = DungeonLoader.Load(SampleFiles.ReadValid(name));
            Assert.That(r.Success, Is.True, name);
            return r.Data;
        }

        private static List<EntityData> All(DungeonData d)
        {
            return d.Rooms.SelectMany(r => r.Entities).ToList();
        }

        private static EntityData FirstOf(DungeonData d, EntityType type)
        {
            EntityData e = All(d).FirstOrDefault(x => x.Type == type);
            Assert.That(e, Is.Not.Null, "sample has no " + type);
            return e;
        }

        private static RoomData RoomOf(DungeonData d, EntityData e)
        {
            return d.Rooms.First(r => r.Entities.Contains(e));
        }

        private static RoomData Room(params string[] tiles)
        {
            return new RoomData { Id = "t", Size = new GridSize(tiles[0].Length, tiles.Length), Tiles = new List<string>(tiles), Entities = new List<EntityData>() };
        }

        // ---- 읽기 / 쓰기 ----

        [TestCase(0)]
        [TestCase(90)]
        [TestCase(180)]
        [TestCase(270)]
        public void Facing_RoundTrips_AndValidates(int degrees)
        {
            DungeonData d = Load(AllEntities);
            FirstOf(d, EntityType.DoorLocked).Facing = degrees;
            string text = DungeonWriter.Write(d);
            StringAssert.Contains("\"facing\": " + degrees, text);

            DungeonData back;
            List<ReadError> errors;
            Assert.That(DungeonReader.TryRead(text, out back, out errors), Is.True, string.Join("; ", errors));
            Assert.That(FirstOf(back, EntityType.DoorLocked).Facing, Is.EqualTo(degrees));
            Assert.That(DungeonValidator.Validate(back), Is.Empty);
            Assert.That(DungeonWriter.Write(back), Is.EqualTo(text));
        }

        [Test]
        public void Facing_IsWrittenRightAfterPos_AndBeforeParams()
        {
            DungeonData d = Load(AllEntities);
            EntityData door = FirstOf(d, EntityType.DoorLocked);
            door.Facing = 90;
            string text = DungeonWriter.Write(d);
            int pos = text.IndexOf("\"facing\": 90", System.StringComparison.Ordinal);
            Assert.That(pos, Is.GreaterThan(0));
            Assert.That(text.IndexOf("\"params\"", pos, System.StringComparison.Ordinal), Is.GreaterThan(pos));
        }

        [TestCaseSource(typeof(SampleFiles), nameof(SampleFiles.Valid))]
        public void WithoutFacing_NothingIsWritten(string name)
        {
            Assert.That(DungeonWriter.Write(Load(name)), Does.Not.Contain("facing"));
        }

        [TestCase("90.0")]
        [TestCase("\"90\"")]
        [TestCase("null")]
        [TestCase("true")]
        public void Reader_RejectsAFacingThatIsNotAnInteger(string literal)
        {
            DungeonData d = Load(AllEntities);
            FirstOf(d, EntityType.DoorLocked).Facing = 90;
            string text = DungeonWriter.Write(d).Replace("\"facing\": 90", "\"facing\": " + literal);

            DungeonData back;
            List<ReadError> errors;
            Assert.That(DungeonReader.TryRead(text, out back, out errors), Is.False);
            Assert.That(errors.Any(e => e.Code == ReadErrorCode.WrongFieldType && e.Path.EndsWith(".facing")),
                string.Join("; ", errors.Select(e => e.ToString())));
        }

        // ---- 검증 ----

        [TestCase(45)]
        [TestCase(-90)]
        [TestCase(360)]
        [TestCase(1)]
        public void Validator_RejectsAValueOutsideTheFourAngles(int degrees)
        {
            DungeonData d = Load(AllEntities);
            FirstOf(d, EntityType.DoorLocked).Facing = degrees;
            List<ValidationError> errors = DungeonValidator.Validate(d);
            Assert.That(errors.Any(e => e.Code == ValidationCode.InvalidFacing && e.Path.EndsWith(".facing")),
                string.Join("; ", errors.Select(e => e.ToString())));
        }

        [TestCase(EntityType.KeySmall)]
        [TestCase(EntityType.KeyBoss)]
        [TestCase(EntityType.Switch)]
        [TestCase(EntityType.PushBlock)]
        [TestCase(EntityType.EnemyBasic)]
        [TestCase(EntityType.BlockReset)]
        public void Validator_RejectsAFacingOnATypeThatTakesNone(EntityType type)
        {
            DungeonData d = Load(AllEntities);
            EntityData e = All(d).FirstOrDefault(x => x.Type == type);
            if (e == null)
            {
                Assert.Ignore("sample has no " + type);
            }

            e.Facing = 90;
            List<ValidationError> errors = DungeonValidator.Validate(d);
            Assert.That(errors.Any(x => x.Code == ValidationCode.FacingNotAllowed), string.Join("; ", errors.Select(x => x.ToString())));
        }

        [TestCase(EntityType.DoorLocked)]
        [TestCase(EntityType.DoorSwitch)]
        [TestCase(EntityType.BombWall)]
        public void Validator_AcceptsAllFourAnglesOnThePanelTypes(EntityType type)
        {
            DungeonData d = Load(AllEntities);
            EntityData e = FirstOf(d, type);
            foreach (int degrees in new[] { 0, 90, 180, 270 })
            {
                e.Facing = degrees;
                Assert.That(DungeonValidator.Validate(d), Is.Empty, type + " " + degrees);
            }
        }

        [Test]
        public void IsAllowed_IsExactlyThePanelTypes()
        {
            foreach (EntityType t in System.Enum.GetValues(typeof(EntityType)))
            {
                bool panel = t == EntityType.DoorLocked || t == EntityType.DoorSwitch || t == EntityType.BombWall;
                Assert.That(EntityFacing.IsAllowed(t), Is.EqualTo(panel), t.ToString());
            }
        }

        // ---- 해시 ----

        [TestCase("01_minimal.json", "dacb1922e1b1305c17b88a2ccc76796a95e97048411410d089f4ea28bd0fa66d")]
        [TestCase("02_all_entities.json", "256d78d0b6dce50e5eeed1e91ea262ceaf3a4966d5a7bfb11261a1cb6e05920b")]
        [TestCase("03_korean_name.json", "1d1e69fa35d32702cb2c53469c74239dba9bf218e589ebea4fd93339c0790349")]
        [TestCase("04_limits_boundary.json", "11ea7679922919c26f04ccf9aa049861ddf2c08856820f283b0d763c969d9e8f")]
        [TestCase("05_oneway_links.json", "2e7374bc9dc0b9ec05689794c3b9b9025a7a44d9b645c74e88a6e8ab6133cc89")]
        public void ContentHash_OfExistingSamples_IsUnchanged(string name, string golden)
        {
            // facing 필드를 넣기 전(2026-12-02)에 잰 값. 이 값이 바뀌면 M7 식별자가 깨진다.
            Assert.That(ShareEnvelope.ContentHash(Load(name)), Is.EqualTo(golden));
        }

        [Test]
        public void ContentHash_IncludesFacing()
        {
            DungeonData a = Load(AllEntities);
            DungeonData b = Load(AllEntities);
            FirstOf(b, EntityType.DoorLocked).Facing = 90;
            DungeonData c = Load(AllEntities);
            FirstOf(c, EntityType.DoorLocked).Facing = 0;
            Assert.That(ShareEnvelope.ContentHash(b), Is.Not.EqualTo(ShareEnvelope.ContentHash(a)));
            Assert.That(ShareEnvelope.ContentHash(c), Is.Not.EqualTo(ShareEnvelope.ContentHash(a)));
            Assert.That(ShareEnvelope.ContentHash(b), Is.Not.EqualTo(ShareEnvelope.ContentHash(c)));
        }

        // ---- 자동 규칙과 Resolve ----

        [Test]
        public void Auto_FollowsTheWallsAroundTheCell()
        {
            RoomData room = Room(
                "#####",
                "#.#.#",
                "#.#.#",
                "#...#",
                "#####");
            Assert.That(EntityFacing.Auto(room, 1, 2), Is.EqualTo(0), "walls left and right");
            Assert.That(EntityFacing.Auto(room, 2, 3), Is.EqualTo(90), "walls above and below");
            Assert.That(EntityFacing.Auto(room, 1, 3), Is.EqualTo(0), "corner-like cell");
            Assert.That(EntityFacing.Auto(room, 3, 2), Is.EqualTo(0), "walls left and right (second corridor)");
        }

        [Test]
        public void Auto_TreatsOutsideTheRoomAsWall_AndOpenCellsAsZero()
        {
            Assert.That(EntityFacing.Auto(Room("..."), 1, 0), Is.EqualTo(90), "above and below are outside");
            Assert.That(EntityFacing.Auto(Room("#####", "#...#", "#...#", "#...#", "#####"), 2, 2), Is.EqualTo(0), "all neighbours open");
        }

        [Test]
        public void Resolve_PrefersTheStoredValue_AndFallsBackToAuto()
        {
            RoomData room = Room("#####", "#.#.#", "#.#.#", "#...#", "#####");
            var stored = new EntityData { Id = "e1", Type = EntityType.DoorLocked, Pos = new GridPos(2, 3), Facing = 0 };
            var unset = new EntityData { Id = "e2", Type = EntityType.DoorLocked, Pos = new GridPos(2, 3) };
            Assert.That(EntityFacing.Resolve(room, stored), Is.EqualTo(0), "stored 0 beats auto 90");
            Assert.That(EntityFacing.Resolve(room, unset), Is.EqualTo(90), "unset follows the walls");
        }

        [Test]
        public void Period_IsHalfTurnForPanels_AndFullTurnOtherwise()
        {
            Assert.That(EntityFacing.Period(EntityType.DoorLocked), Is.EqualTo(180));
            Assert.That(EntityFacing.Period(EntityType.BombWall), Is.EqualTo(180));
            Assert.That(EntityFacing.Period(EntityType.KeySmall), Is.EqualTo(360));
        }

        // ---- 복제와 프리셋 ----

        /// <summary>에디터로 문 하나와 열쇠 하나를 놓고, 문에 facing 90을 넣어 다시 연 편집기.</summary>
        private static DungeonEditor EditorWithATurnedDoor()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.DoorLocked, 5, 3));
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.KeySmall, 3, 3));
            DungeonData d = e.Snapshot();
            FirstOf(d, EntityType.DoorLocked).Facing = 90;
            EditorOpenResult open = DungeonEditor.FromData(d);
            Assert.That(open.Editor, Is.Not.Null, open.Reason);
            return open.Editor;
        }

        [Test]
        public void Facing_SurvivesSnapshotsAndCopies()
        {
            DungeonEditor editor = EditorWithATurnedDoor();
            DungeonData snap = editor.Snapshot();
            Assert.That(FirstOf(snap, EntityType.DoorLocked).Facing, Is.EqualTo(90));
            Assert.That(FirstOf(snap, EntityType.KeySmall).Facing, Is.Null, "other entities stay unset");
            Assert.That(DungeonWriter.Write(snap), Is.EqualTo(EditUtil.Json(editor)));
        }

        [Test]
        public void Facing_SurvivesCapturingAndApplyingARoomPreset()
        {
            DungeonEditor editor = EditorWithATurnedDoor();
            RoomPreset preset = editor.CapturePreset("r1", "u1");
            Assert.That(preset, Is.Not.Null);
            Assert.That(preset.Room.Entities.First(e => e.Type == EntityType.DoorLocked).Facing, Is.EqualTo(90));

            EditUtil.AssertOk(editor.AddRoomFromPreset(preset));
            RoomData fresh = editor.Snapshot().Rooms.Last();
            Assert.That(fresh.Entities.First(e => e.Type == EntityType.DoorLocked).Facing, Is.EqualTo(90));
            Assert.That(fresh.Entities.First(e => e.Type == EntityType.KeySmall).Facing, Is.Null);
        }

        // ---- 불변식: 방향은 화면 전용 ----

        [Test]
        public void Facing_DoesNotChangeTheSolverCostsOrReplay()
        {
            DungeonData plain = Load(AllEntities);
            DungeonData turned = Load(AllEntities);
            foreach (EntityData e in All(turned).Where(x => EntityFacing.IsAllowed(x.Type)))
            {
                e.Facing = 90;
            }

            Assert.That(All(turned).Any(e => e.Facing.HasValue), Is.True, "the sample has panel entities");

            SolveResult a = DungeonSolver.Solve(plain, new SolverOptions(), EditUtil.Clock());
            SolveResult b = DungeonSolver.Solve(turned, new SolverOptions(), EditUtil.Clock());
            Assert.That(b.Status, Is.EqualTo(a.Status));
            Assert.That(b.Path, Is.EqualTo(a.Path));
            Assert.That(b.StatesExplored, Is.EqualTo(a.StatesExplored));

            DungeonCostResult ca = DungeonCosts.Calculate(plain);
            DungeonCostResult cb = DungeonCosts.Calculate(turned);
            Assert.That(cb.Build, Is.EqualTo(ca.Build));
            Assert.That(cb.UpkeepPerHour, Is.EqualTo(ca.UpkeepPerHour));
            Assert.That(cb.IncomePerHour, Is.EqualTo(ca.IncomePerHour));

            if (a.Status == SolveStatus.Solvable)
            {
                Assert.That(DungeonSolver.Replay(turned, a.Path), Is.EqualTo(DungeonSolver.Replay(plain, a.Path)));
            }
        }
    }
}
