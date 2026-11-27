using System.Collections.Generic;
using System.IO;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-3-room-preset.md §6: 썸네일 픽셀/텍스처 캐시, ArtManifest 색, 파일 저장소.</summary>
    public class PresetPureTests
    {
        // ---- ArtManifest 썸네일 색 ----

        [Test]
        public void ArtManifest_HasAColorForEveryThumbCell()
        {
            foreach (ThumbCell cell in System.Enum.GetValues(typeof(ThumbCell)))
            {
                string id = ArtManifest.ThumbId(cell);
                Color c;
                Assert.IsTrue(ArtManifest.TryThumbColor(id, out c), cell + " -> " + id);
                Assert.AreEqual(1f, c.a, 0.0001f, id);
            }

            Color none;
            Assert.IsFalse(ArtManifest.TryThumbColor("nope", out none));
            Assert.IsFalse(ArtManifest.TryThumbColor(null, out none));
        }

        [Test]
        public void ArtManifest_WallAndFloorThumbColorsDiffer()
        {
            Color wall, floor;
            Assert.IsTrue(ArtManifest.TryThumbColor("thumb.wall", out wall));
            Assert.IsTrue(ArtManifest.TryThumbColor("thumb.floor", out floor));
            Assert.AreNotEqual(wall, floor);
        }

        // ---- 픽셀 ----

        [Test]
        public void Pixels_SizeIsCellsTimesPixelsPerCell()
        {
            foreach (RoomPreset p in RoomPresets.BuiltIn)
            {
                int w, h;
                Color32[] px = PresetThumbnails.Pixels(PresetThumbnail.Build(p.Room), out w, out h);
                Assert.AreEqual(p.Room.Size.W * PresetThumbnails.PixelsPerCell, w, p.Id);
                Assert.AreEqual(p.Room.Size.H * PresetThumbnails.PixelsPerCell, h, p.Id);
                Assert.AreEqual(w * h, px.Length, p.Id);
            }

            int w2, h2;
            Assert.IsNull(PresetThumbnails.Pixels(null, out w2, out h2));
        }

        [Test]
        public void Pixels_PaintCellsWithTheirKindColorAndFlipRows()
        {
            RoomPreset p = RoomPresets.BuiltIn.First(x => x.Id == RoomPresets.KeyDoorId);
            int w, h;
            Color32[] px = PresetThumbnails.Pixels(PresetThumbnail.Build(p.Room), out w, out h);
            int s = PresetThumbnails.PixelsPerCell;
            Color32 wall = Of(ThumbCell.Wall);
            Color32 key = Of(ThumbCell.Key);
            Color32 door = Of(ThumbCell.Door);

            // 방의 위쪽 줄(y=0)은 텍스처의 맨 위(마지막 줄)이고 전부 벽이다.
            for (int x = 0; x < w; x++)
            {
                Assert.AreEqual(wall, px[(h - 1) * w + x], "top row, x=" + x);
                Assert.AreEqual(wall, px[0 * w + x], "bottom row, x=" + x);
            }

            // 열쇠는 방 칸 (2,3), 문은 (6,3). 칸 안 모든 픽셀이 같은 색이다.
            for (int py = 0; py < s; py++)
            {
                for (int pxl = 0; pxl < s; pxl++)
                {
                    int ty = p.Room.Size.H - 1 - 3;
                    Assert.AreEqual(key, px[(ty * s + py) * w + 2 * s + pxl]);
                    Assert.AreEqual(door, px[(ty * s + py) * w + 6 * s + pxl]);
                }
            }
        }

        private static Color32 Of(ThumbCell cell)
        {
            Color c;
            Assert.IsTrue(ArtManifest.TryThumbColor(ArtManifest.ThumbId(cell), out c));
            return c;
        }

        // ---- 텍스처 캐시 ----

        [Test]
        public void Cache_ReusesTexturesAndRemovesUserOnes()
        {
            var cache = new PresetThumbnailCache();
            try
            {
                RoomPreset builtIn = RoomPresets.BuiltIn[1];
                Texture2D a = cache.Get(builtIn);
                Assert.IsNotNull(a);
                Assert.AreSame(a, cache.Get(builtIn));
                Assert.AreEqual(builtIn.Room.Size.W * PresetThumbnails.PixelsPerCell, a.width);
                Assert.AreEqual(FilterMode.Point, a.filterMode);

                var user = new RoomPreset { Id = "u1", IsBuiltIn = false, Room = builtIn.Room };
                Texture2D u = cache.Get(user);
                Assert.AreNotSame(a, u, "built-in and user presets with the same id space are separate");
                Assert.AreEqual(2, cache.Count);
                cache.RemoveUser("u1");
                Assert.AreEqual(1, cache.Count);
                Assert.IsTrue(u == null, "the removed texture is destroyed");
                Assert.IsNull(cache.Get(null));
            }
            finally
            {
                cache.Clear();
            }

            Assert.AreEqual(0, cache.Count);
        }

        // ---- 파일 저장소 ----

        private string _outside;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _outside = Path.Combine(Path.GetTempPath(), "dbv_preset_test_" + System.Guid.NewGuid().ToString("N"));
            _root = Path.Combine(_outside, "presets");
            Directory.CreateDirectory(_outside);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_outside))
            {
                Directory.Delete(_outside, true);
            }
        }

        [Test]
        public void FileStorage_RoundTripsListsAndDeletes()
        {
            var storage = new FilePresetStorage(_root);
            Assert.AreEqual(0, storage.List().Count, "a missing folder is an empty list");
            Assert.IsTrue(storage.TryWrite("u2", "{\"b\":1}"));
            Assert.IsTrue(storage.TryWrite("u1", "{\"a\":1}"));
            Assert.IsTrue(storage.TryWrite("u1", "{\"a\":2}"), "overwriting works");
            string json;
            Assert.IsTrue(storage.TryRead("u1", out json));
            Assert.AreEqual("{\"a\":2}", json);
            CollectionAssert.AreEqual(new[] { "u1", "u2" }, storage.List().ToArray());
            Assert.IsTrue(File.Exists(Path.Combine(_root, "dbv_u1.json")));
            Assert.IsFalse(File.Exists(Path.Combine(_root, "dbv_u1.json.tmp")), "no temp file is left behind");
            Assert.IsTrue(storage.Delete("u1"));
            Assert.IsFalse(storage.Delete("u1"));
            Assert.IsFalse(storage.TryRead("u1", out json));
        }

        [Test]
        public void FileStorage_RejectsDangerousKeysAndNeverWritesOutside()
        {
            var storage = new FilePresetStorage(_root);
            string[] bad = { "../x", "..\\x", "a/b", "", null, "con:", "x y" };
            foreach (string key in bad)
            {
                string json;
                Assert.IsFalse(storage.TryWrite(key, "{}"), "write " + key);
                Assert.IsFalse(storage.TryRead(key, out json), "read " + key);
                Assert.IsFalse(storage.Delete(key), "delete " + key);
            }

            Assert.IsFalse(File.Exists(Path.Combine(_outside, "dbv_x.json")));
            Assert.IsFalse(storage.TryWrite("u1", null));
        }

        [Test]
        public void FileStorage_ListIgnoresStrangeFiles()
        {
            var storage = new FilePresetStorage(_root);
            Directory.CreateDirectory(_root);
            File.WriteAllText(Path.Combine(_root, "notes.txt"), "x");
            File.WriteAllText(Path.Combine(_root, "dbv_bad key.json"), "x");
            Assert.IsTrue(storage.TryWrite("u1", "{}"));
            CollectionAssert.AreEqual(new[] { "u1" }, storage.List().ToArray());
        }

        [Test]
        public void Library_OnFileStorage_SavesAndReloadsAPreset()
        {
            var lib = new PresetLibrary(new FilePresetStorage(_root));
            RoomPreset source = RoomPresets.BuiltIn.First(x => x.Id == RoomPresets.SwitchDoorId);
            var saved = new RoomPreset { Id = lib.NextUserId(), IsBuiltIn = false, Room = source.Room };
            saved.Room = new RoomData { Id = saved.Id, Size = source.Room.Size, Tiles = source.Room.Tiles, Entities = source.Room.Entities };
            Assert.AreEqual(PresetStoreResult.Ok, lib.Save(saved));

            var again = new PresetLibrary(new FilePresetStorage(_root));
            List<RoomPreset> loaded = again.Load();
            Assert.AreEqual(1, loaded.Count);
            Assert.AreEqual("u1", loaded[0].Id);
            Assert.AreEqual(2, loaded[0].Room.Entities.Count);
            Assert.AreEqual("u2", again.NextUserId());
        }
    }
}
