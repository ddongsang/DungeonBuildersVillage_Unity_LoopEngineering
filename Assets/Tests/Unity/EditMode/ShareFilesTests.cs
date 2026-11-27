using System.IO;
using DBV.Core.Dungeon.Share;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-2-share-ui.md §6: FileShareFiles는 임시 폴더에서 왕복하고, 위험한 이름과 큰 파일을 거부한다.</summary>
    public class ShareFilesTests
    {
        private string _outside;
        private string _root;
        private FileShareFiles _files;

        [SetUp]
        public void SetUp()
        {
            _outside = Path.Combine(Path.GetTempPath(), "dbv_share_" + System.Guid.NewGuid().ToString("N"));
            _root = Path.Combine(_outside, "share");
            Directory.CreateDirectory(_outside);
            _files = new FileShareFiles(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_outside))
            {
                Directory.Delete(_outside, true);
            }
        }

        private void PutInbox(string name, string content)
        {
            Directory.CreateDirectory(_files.InboxDirectory);
            File.WriteAllText(Path.Combine(_files.InboxDirectory, name), content);
        }

        [Test]
        public void Folders_AreUnderRoot()
        {
            Assert.AreEqual(Path.Combine(_root, "export"), _files.ExportDirectory);
            Assert.AreEqual(Path.Combine(_root, "inbox"), _files.InboxDirectory);
        }

        [Test]
        public void Export_WritesFile_AndOverwrites_WithoutTempLeftover()
        {
            string path;
            Assert.IsTrue(_files.TryWriteExport("d-1_ab12cd34.json", "one", out path));
            Assert.AreEqual(Path.Combine(_files.ExportDirectory, "d-1_ab12cd34.json"), path);
            Assert.AreEqual("one", File.ReadAllText(path));

            Assert.IsTrue(_files.TryWriteExport("d-1_ab12cd34.json", "two", out path));
            Assert.AreEqual("two", File.ReadAllText(path));
            Assert.AreEqual(0, Directory.GetFiles(_files.ExportDirectory, "*.tmp").Length);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("..")]
        [TestCase(".")]
        [TestCase("..\\x.json")]
        [TestCase("../x.json")]
        [TestCase("a/b.json")]
        [TestCase("a\\b.json")]
        [TestCase("C:x.json")]
        [TestCase("/abs.json")]
        public void Export_RejectsUnsafeNames(string name)
        {
            string path;
            Assert.IsFalse(_files.TryWriteExport(name, "x", out path));
            Assert.IsNull(path);
            Assert.IsFalse(File.Exists(Path.Combine(_outside, "x.json")));
        }

        [Test]
        public void Export_NullText_Fails()
        {
            string path;
            Assert.IsFalse(_files.TryWriteExport("a.json", null, out path));
        }

        [Test]
        public void ListInbox_MissingFolder_IsEmpty()
        {
            Assert.AreEqual(0, _files.ListInbox().Count);
        }

        [Test]
        public void ListInbox_OnlyJson_SortedByName_WithSizes()
        {
            PutInbox("b.json", "12345");
            PutInbox("a.json", "1");
            PutInbox("c.txt", "x");
            PutInbox("d.json.bak", "x");
            PutInbox("E.JSON", "xy");

            var list = _files.ListInbox();
            Assert.AreEqual(3, list.Count);
            Assert.AreEqual("E.JSON", list[0].Name);
            Assert.AreEqual("a.json", list[1].Name);
            Assert.AreEqual("b.json", list[2].Name);
            Assert.AreEqual(2, list[0].SizeBytes);
            Assert.AreEqual(1, list[1].SizeBytes);
            Assert.AreEqual(5, list[2].SizeBytes);
        }

        [Test]
        public void ListInbox_StopsAtMaxFiles()
        {
            for (int i = 0; i < FileShareFiles.MaxInboxFiles + 5; i++)
            {
                PutInbox("f" + i.ToString("D3") + ".json", "x");
            }

            Assert.AreEqual(FileShareFiles.MaxInboxFiles, _files.ListInbox().Count);
        }

        [Test]
        public void ReadInbox_ReadsText()
        {
            PutInbox("a.json", "{\"hello\":1}");
            string text;
            ShareError error;
            Assert.IsTrue(_files.TryReadInbox("a.json", out text, out error));
            Assert.AreEqual(ShareError.None, error);
            Assert.AreEqual("{\"hello\":1}", text);
        }

        [Test]
        public void ReadInbox_FileOverLimit_IsRefusedWithoutReading()
        {
            Directory.CreateDirectory(_files.InboxDirectory);
            string path = Path.Combine(_files.InboxDirectory, "big.json");
            using (var fs = new FileStream(path, FileMode.Create))
            {
                fs.SetLength(FileShareFiles.MaxReadBytes + 1);
            }

            string text;
            ShareError error;
            Assert.IsFalse(_files.TryReadInbox("big.json", out text, out error));
            Assert.AreEqual(ShareError.TooLarge, error);
            Assert.IsNull(text);
        }

        [Test]
        public void ReadInbox_FileExactlyAtLimit_IsRead()
        {
            Directory.CreateDirectory(_files.InboxDirectory);
            string path = Path.Combine(_files.InboxDirectory, "edge.json");
            File.WriteAllText(path, new string('a', (int)FileShareFiles.MaxReadBytes));

            string text;
            ShareError error;
            Assert.IsTrue(_files.TryReadInbox("edge.json", out text, out error));
            Assert.AreEqual((int)FileShareFiles.MaxReadBytes, text.Length);
        }

        [Test]
        public void ReadInbox_MissingFile_IsStorageFailed()
        {
            string text;
            ShareError error;
            Assert.IsFalse(_files.TryReadInbox("nope.json", out text, out error));
            Assert.AreEqual(ShareError.StorageFailed, error);
        }

        [TestCase("..\\secret.json")]
        [TestCase("../secret.json")]
        [TestCase("")]
        [TestCase(null)]
        public void ReadInbox_RejectsPathEscape(string name)
        {
            Directory.CreateDirectory(_files.InboxDirectory);
            File.WriteAllText(Path.Combine(_root, "secret.json"), "secret");

            string text;
            ShareError error;
            Assert.IsFalse(_files.TryReadInbox(name, out text, out error));
            Assert.AreEqual(ShareError.StorageFailed, error);
            Assert.IsNull(text);
        }

        [Test]
        public void ReadInbox_AbsolutePathOutsideInbox_IsRejected()
        {
            Directory.CreateDirectory(_files.InboxDirectory);
            string outsideFile = Path.Combine(_outside, "outside.json");
            File.WriteAllText(outsideFile, "outside");

            string text;
            ShareError error;
            Assert.IsFalse(_files.TryReadInbox(outsideFile, out text, out error));
            Assert.IsNull(text);
        }
    }
}
