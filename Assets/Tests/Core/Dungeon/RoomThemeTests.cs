using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Tests.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon
{
    /// <summary>docs/specs/_archive/combat-and-look.md §4.4, §5 조건 4: 방 컨셉 필드의 읽기/쓰기/검증, 해시 불변, 편집과 프리셋.</summary>
    public class RoomThemeTests
    {
        private static string Json(string themeField)
        {
            return "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[{\"id\":\"r1\"," +
                   "\"size\":{\"w\":5,\"h\":3}," + themeField + "\"tiles\":[\"#####\",\"#...#\",\"#####\"],\"entities\":[]}],\"links\":[]," +
                   "\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r1\",\"pos\":[3,1],\"type\":\"exit\"}}";
        }

        [TestCase("", null)]
        [TestCase("\"theme\":\"stone\",", "stone")]
        [TestCase("\"theme\":\"forest\",", "forest")]
        [TestCase("\"theme\":\"water\",", "water")]
        public void Read_AcceptsTheKnownValues(string field, string expected)
        {
            DungeonLoadResult r = DungeonLoader.Load(Json(field));
            Assert.IsTrue(r.Success);
            Assert.AreEqual(expected, r.Data.Rooms[0].Theme);
        }

        [Test]
        public void Read_RejectsANonString_AsWrongFieldType()
        {
            DungeonData data;
            List<ReadError> errors;
            Assert.IsFalse(DungeonReader.TryRead(Json("\"theme\":3,"), out data, out errors));
            Assert.IsTrue(errors.Any(e => e.Code == ReadErrorCode.WrongFieldType && e.Path.EndsWith("theme")));
        }

        [Test]
        public void Validate_RejectsAnUnknownValue_AsInvalidTheme()
        {
            DungeonLoadResult r = DungeonLoader.Load(Json("\"theme\":\"lava\","));
            Assert.IsFalse(r.Success);
            Assert.IsTrue(r.ValidationErrors.Any(e => e.Code == ValidationCode.InvalidTheme && e.Path == "rooms[0].theme"));
        }

        [Test]
        public void Write_OmitsStone_AndWritesTheOthers()
        {
            DungeonData d = DungeonLoader.Load(Json("")).Data;
            StringAssert.DoesNotContain("theme", DungeonWriter.Write(d));
            d.Rooms[0].Theme = RoomTheme.Stone;
            StringAssert.DoesNotContain("theme", DungeonWriter.Write(d), "stone is the default and is not written");
            d.Rooms[0].Theme = RoomTheme.Water;
            string json = DungeonWriter.Write(d);
            StringAssert.Contains("\"theme\": \"water\"", json);
            DungeonLoadResult back = DungeonLoader.Load(json);
            Assert.IsTrue(back.Success);
            Assert.AreEqual(RoomTheme.Water, back.Data.Rooms[0].Theme);
            Assert.AreEqual(json, DungeonWriter.Write(back.Data), "round trip");
        }

        [Test]
        public void ContentHash_DoesNotChange_ForStoneOrOldFiles()
        {
            DungeonData plain = DungeonLoader.Load(Json("")).Data;
            DungeonData stone = DungeonLoader.Load(Json("\"theme\":\"stone\",")).Data;
            DungeonData forest = DungeonLoader.Load(Json("\"theme\":\"forest\",")).Data;
            Assert.AreEqual(ShareEnvelope.ContentHash(plain), ShareEnvelope.ContentHash(stone));
            Assert.AreNotEqual(ShareEnvelope.ContentHash(plain), ShareEnvelope.ContentHash(forest), "a real theme is part of the content");

            DungeonData first = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            string before = ShareEnvelope.ContentHash(first);
            foreach (RoomData room in first.Rooms)
            {
                room.Theme = RoomTheme.Stone;
            }

            Assert.AreEqual(before, ShareEnvelope.ContentHash(first), "existing dungeons keep their hash");
        }

        [Test]
        public void Theme_IsScreenOnly_NoEffectOnSolverOrCost()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            var path = PlayFiles.Solve(d).Path;
            DungeonCostResult cost = DungeonCosts.Calculate(d);
            foreach (RoomData room in d.Rooms)
            {
                room.Theme = RoomTheme.Forest;
            }

            Assert.AreEqual(path, PlayFiles.Solve(d).Path);
            Assert.AreEqual(cost, DungeonCosts.Calculate(d));
        }

        [Test]
        public void Editor_SetRoomTheme_IsUndoable_AndRejectsUnknownValues()
        {
            DungeonEditor ed = DungeonEditor.NewDungeon(new SplitMixRandom(3), "u", "U");
            string room = ed.Snapshot().Rooms[0].Id;
            Assert.AreEqual(RoomTheme.Stone, ed.RoomThemeOf(room));
            Assert.IsTrue(ed.SetRoomTheme(room, RoomTheme.Forest).Ok);
            Assert.AreEqual(RoomTheme.Forest, ed.Snapshot().Rooms[0].Theme);
            Assert.IsTrue(ed.Undo().Ok);
            Assert.IsNull(ed.Snapshot().Rooms[0].Theme, "undo returns to the default");
            Assert.AreEqual(EditError.InvalidTheme, ed.SetRoomTheme(room, "lava").Error);
            Assert.AreEqual(EditError.UnknownRoom, ed.SetRoomTheme("nope", RoomTheme.Water).Error);
            Assert.IsTrue(ed.SetRoomTheme(room, RoomTheme.Water).Ok);
            Assert.IsTrue(ed.SetRoomTheme(room, RoomTheme.Stone).Ok);
            Assert.IsNull(ed.Snapshot().Rooms[0].Theme, "stone is stored as the omitted default");
        }

        [Test]
        public void Presets_KeepTheTheme()
        {
            DungeonEditor ed = DungeonEditor.NewDungeon(new SplitMixRandom(3), "u", "U");
            string room = ed.Snapshot().Rooms[0].Id;
            Assert.IsTrue(ed.SetRoomTheme(room, RoomTheme.Water).Ok);
            RoomPreset preset = ed.CapturePreset(room, "u1");
            Assert.IsNotNull(preset);
            Assert.AreEqual(RoomTheme.Water, preset.Room.Theme);

            string json = DungeonWriter.WritePreset(preset.Room);
            RoomData back;
            List<ReadError> errors;
            Assert.IsTrue(DungeonReader.TryReadPreset(json, out back, out errors));
            Assert.AreEqual(RoomTheme.Water, back.Theme, "the preset file keeps it");

            EditResult added = ed.AddRoomFromPreset(preset);
            Assert.IsTrue(added.Ok);
            Assert.AreEqual(RoomTheme.Water, ed.RoomThemeOf(added.NewId));
        }

        [Test]
        public void Next_CyclesStoneForestWater()
        {
            Assert.AreEqual(RoomTheme.Forest, RoomTheme.Next(null));
            Assert.AreEqual(RoomTheme.Water, RoomTheme.Next(RoomTheme.Forest));
            Assert.AreEqual(RoomTheme.Stone, RoomTheme.Next(RoomTheme.Water));
        }
    }
}
