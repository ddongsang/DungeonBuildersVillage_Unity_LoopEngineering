using System.Collections.Generic;
using System.IO;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m5-editor.md §5 조건 14: FileDungeonStorage는 임시 폴더에서 왕복하고 위험한 키를 거부한다.</summary>
    public class FileDungeonStorageTests
    {
        private string _root;
        private string _outside;
        private FileDungeonStorage _storage;

        [SetUp]
        public void SetUp()
        {
            _outside = Path.Combine(Path.GetTempPath(), "dbv_test_" + System.Guid.NewGuid().ToString("N"));
            _root = Path.Combine(_outside, "root");
            Directory.CreateDirectory(_outside);
            _storage = new FileDungeonStorage(_root);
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
        public void Saved_RoundTrips_WithProofSidecar()
        {
            Assert.IsTrue(_storage.TryWrite(StorageKind.Saved, "d-abc", "{\"a\":1}", "{\"p\":2}"));
            string d, p;
            Assert.IsTrue(_storage.TryRead(StorageKind.Saved, "d-abc", out d, out p));
            Assert.AreEqual("{\"a\":1}", d);
            Assert.AreEqual("{\"p\":2}", p);
            Assert.IsTrue(File.Exists(Path.Combine(_root, "saved", "dbv_d-abc.json")));
            Assert.IsTrue(File.Exists(Path.Combine(_root, "saved", "dbv_d-abc.clear.json")));
        }

        [Test]
        public void Draft_RoundTrips_WithoutProof_AndKindsAreSeparate()
        {
            Assert.IsTrue(_storage.TryWrite(StorageKind.Draft, "x1", "draft-json", null));
            string d, p;
            Assert.IsTrue(_storage.TryRead(StorageKind.Draft, "x1", out d, out p));
            Assert.AreEqual("draft-json", d);
            Assert.IsNull(p);
            Assert.IsFalse(_storage.TryRead(StorageKind.Saved, "x1", out d, out p));
        }

        [Test]
        public void Write_OverwritesAnExistingEntry()
        {
            Assert.IsTrue(_storage.TryWrite(StorageKind.Saved, "k", "one", "p1"));
            Assert.IsTrue(_storage.TryWrite(StorageKind.Saved, "k", "two", "p2"));
            string d, p;
            Assert.IsTrue(_storage.TryRead(StorageKind.Saved, "k", out d, out p));
            Assert.AreEqual("two", d);
            Assert.AreEqual("p2", p);
            Assert.AreEqual(0, Directory.GetFiles(Path.Combine(_root, "saved"), "*.tmp").Length);
        }

        [Test]
        public void KindAndProofMustBeConsistent()
        {
            Assert.IsFalse(_storage.TryWrite(StorageKind.Saved, "k", "d", null));
            Assert.IsFalse(_storage.TryWrite(StorageKind.Draft, "k", "d", "p"));
            Assert.IsFalse(_storage.TryWrite(StorageKind.Draft, "k", null, null));
        }

        [Test]
        public void MissingProofFile_ReadsAsNullProof()
        {
            Assert.IsTrue(_storage.TryWrite(StorageKind.Saved, "k", "d", "p"));
            File.Delete(Path.Combine(_root, "saved", "dbv_k.clear.json"));
            string d, p;
            Assert.IsTrue(_storage.TryRead(StorageKind.Saved, "k", out d, out p));
            Assert.AreEqual("d", d);
            Assert.IsNull(p);
        }

        [Test]
        public void List_IsSorted_AndIgnoresProofFilesAndForeignFiles()
        {
            _storage.TryWrite(StorageKind.Saved, "b", "d", "p");
            _storage.TryWrite(StorageKind.Saved, "a", "d", "p");
            File.WriteAllText(Path.Combine(_root, "saved", "dbv_bad key.json"), "x");
            File.WriteAllText(Path.Combine(_root, "saved", "other.json"), "x");
            CollectionAssert.AreEqual(new[] { "a", "b" }, new List<string>(_storage.List(StorageKind.Saved)));
            Assert.AreEqual(0, _storage.List(StorageKind.Draft).Count);
        }

        [Test]
        public void Delete_RemovesBothFiles_AndReportsMissing()
        {
            _storage.TryWrite(StorageKind.Saved, "k", "d", "p");
            Assert.IsTrue(_storage.Delete(StorageKind.Saved, "k"));
            Assert.IsFalse(File.Exists(Path.Combine(_root, "saved", "dbv_k.json")));
            Assert.IsFalse(File.Exists(Path.Combine(_root, "saved", "dbv_k.clear.json")));
            Assert.IsFalse(_storage.Delete(StorageKind.Saved, "k"));
        }

        public static IEnumerable<string> BadKeys()
        {
            yield return null;
            yield return "";
            yield return "../x";
            yield return "..\\x";
            yield return "..";
            yield return "a/b";
            yield return "a b";
            yield return "a.json";
            yield return "C:evil";
            yield return new string('a', 65);
            yield return "x\0";
        }

        [TestCaseSource(nameof(BadKeys))]
        public void UnsafeKeys_AreRejected_AndNothingEscapesTheRoot(string key)
        {
            string d, p;
            Assert.IsFalse(_storage.TryWrite(StorageKind.Saved, key, "d", "p"));
            Assert.IsFalse(_storage.TryWrite(StorageKind.Draft, key, "d", null));
            Assert.IsFalse(_storage.TryRead(StorageKind.Saved, key, out d, out p));
            Assert.IsFalse(_storage.Delete(StorageKind.Saved, key));
            Assert.AreEqual(0, Directory.GetFiles(_outside, "*", SearchOption.AllDirectories).Length, "a file was created");
        }

        [Test]
        public void UnwritableRoot_ReturnsFalseInsteadOfThrowing()
        {
            string blocker = Path.Combine(_outside, "blocker");
            File.WriteAllText(blocker, "not a directory");
            var broken = new FileDungeonStorage(Path.Combine(blocker, "sub"));
            Assert.IsFalse(broken.TryWrite(StorageKind.Saved, "k", "d", "p"));
            string d, p;
            Assert.IsFalse(broken.TryRead(StorageKind.Saved, "k", out d, out p));
            Assert.AreEqual(0, broken.List(StorageKind.Saved).Count);
        }
    }
}
