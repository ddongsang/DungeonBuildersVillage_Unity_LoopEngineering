using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-2-share-ui.md §6: ImportedCatalog는 읽기만 하고, 깨진 항목은 건너뛰고, 이름을 정리한다.</summary>
    public class ImportedCatalogTests
    {
        private MemoryDungeonStorage _storage;
        private ImportedCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryDungeonStorage();
            _catalog = new ImportedCatalog();
        }

        private static string DungeonJson(string name)
        {
            DungeonEditor editor = DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester");
            DungeonData data = editor.Snapshot();
            data.Name = name;
            return DungeonWriter.Write(data);
        }

        private void Put(string key, string json)
        {
            Assert.IsTrue(_storage.TryWrite(StorageKind.Imported, key, json, "{}"));
        }

        [Test]
        public void Empty_HasNoEntries_AndIsNotFull()
        {
            _catalog.Refresh(_storage);
            Assert.AreEqual(0, _catalog.Entries.Count);
            Assert.AreEqual(0, _catalog.StoredCount);
            Assert.IsFalse(_catalog.IsFull);
        }

        [Test]
        public void NullStorage_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => _catalog.Refresh(null));
            Assert.AreEqual(0, _catalog.Entries.Count);
        }

        [Test]
        public void ValidEntry_ShowsNameRoomsAndShortHash()
        {
            Put("iabcdef123456", DungeonJson("Cave"));
            _catalog.Refresh(_storage);

            Assert.AreEqual(1, _catalog.Entries.Count);
            ImportedEntry e = _catalog.Entries[0];
            Assert.AreEqual("iabcdef123456", e.Key);
            Assert.AreEqual("Cave", e.DisplayName);
            Assert.AreEqual(1, e.RoomCount);
            Assert.AreEqual("abcdef", e.ShortHash);
        }

        [Test]
        public void SameName_TwoDungeons_AreToldApartByShortHash()
        {
            Put("i111111aaaaaa", DungeonJson("Twin"));
            Put("i222222bbbbbb", DungeonJson("Twin"));
            _catalog.Refresh(_storage);

            Assert.AreEqual(2, _catalog.Entries.Count);
            Assert.AreEqual("Twin", _catalog.Entries[0].DisplayName);
            Assert.AreEqual("Twin", _catalog.Entries[1].DisplayName);
            Assert.AreNotEqual(_catalog.Entries[0].ShortHash, _catalog.Entries[1].ShortHash);
        }

        [Test]
        public void BrokenEntries_AreSkipped_ButStillCountTowardTheLimit()
        {
            Put("igood00000000", DungeonJson("Good"));
            Put("ibad000000001", "{ not json");
            Put("ibad000000002", "{\"schemaVersion\":1}");
            _catalog.Refresh(_storage);

            Assert.AreEqual(1, _catalog.Entries.Count);
            Assert.AreEqual("Good", _catalog.Entries[0].DisplayName);
            Assert.AreEqual(3, _catalog.StoredCount);
        }

        [Test]
        public void Names_AreSanitized()
        {
            Put("iaaaaaa000000", DungeonJson("  Evil‮   Name  "));
            _catalog.Refresh(_storage);

            Assert.AreEqual(1, _catalog.Entries.Count);
            Assert.AreEqual("Evil Name", _catalog.Entries[0].DisplayName);
        }

        [Test]
        public void IsFull_AtMaxImported()
        {
            for (int i = 0; i < ImportedCatalog.MaxImported - 1; i++)
            {
                Put("k" + i.ToString("D3"), "x");
            }

            _catalog.Refresh(_storage);
            Assert.IsFalse(_catalog.IsFull);

            Put("klast", "x");
            _catalog.Refresh(_storage);
            Assert.AreEqual(ImportedCatalog.MaxImported, _catalog.StoredCount);
            Assert.IsTrue(_catalog.IsFull);
        }

        [Test]
        public void Refresh_ReadsOnly_StorageIsUnchanged()
        {
            Put("iabcdef123456", DungeonJson("Cave"));
            string before;
            string proofBefore;
            _storage.TryRead(StorageKind.Imported, "iabcdef123456", out before, out proofBefore);

            _catalog.Refresh(_storage);

            string after;
            string proofAfter;
            Assert.IsTrue(_storage.TryRead(StorageKind.Imported, "iabcdef123456", out after, out proofAfter));
            Assert.AreEqual(before, after);
            Assert.AreEqual(proofBefore, proofAfter);
            Assert.AreEqual(1, _storage.List(StorageKind.Imported).Count);
            Assert.AreEqual(0, _storage.List(StorageKind.Saved).Count);
        }

        [TestCase("iabcdef123456", "abcdef")]
        [TestCase("iab", "ab")]
        [TestCase("x", "x")]
        [TestCase("handplaced-key", "handpl")]
        [TestCase("", "")]
        public void ShortHashOf_Cases(string key, string expected)
        {
            Assert.AreEqual(expected, ImportedCatalog.ShortHashOf(key));
        }
    }
}
