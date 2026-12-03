using System.IO;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/village-3d.md §6 불변식 5~7과 이름표 언어 전환.</summary>
    public class VillageWorldTests
    {
        private sealed class NoClipboard : IClipboard
        {
            public string GetText() { return string.Empty; }
            public void SetText(string text) { }
        }

        private sealed class NoLoader : ISceneLoader
        {
            public void Load(SceneId scene) { }
        }

        private GameObject _root;
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            SceneArgs.Reset();
            ArtManifest.SetCatalogForTests(null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }

            if (_tempDir != null && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            ArtManifest.ResetCatalogForTests();
            SceneArgs.Reset();
        }

        private void Initialize(VillageBootstrap village)
        {
            village.Initialize(new MemoryDungeonStorage(), new NoClipboard(), new FileShareFiles(Path.Combine(_tempDir, "share")),
                new ImmediateJobRunner(), new NoLoader(), new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc)));
        }

        private VillageBootstrap Boot()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "dbv_village_world_" + System.Guid.NewGuid().ToString("N"));
            _root = new GameObject("TestVillageWorld");
            VillageBootstrap village = _root.AddComponent<VillageBootstrap>();
            Initialize(village);
            return village;
        }

        [Test]
        public void EmptyCatalog_CreatesOneObjectPerPlacement()
        {
            VillageBootstrap village = Boot();
            int expected = VillageLayout.GroundCells().Count() + VillageLayout.Objects.Count;
            Assert.AreEqual(expected, village.View.ObjectCount);
            Assert.AreEqual(expected, _root.transform.Find("VillageWorld").GetComponentsInChildren<MeshFilter>().Length);
        }

        [Test]
        public void InitializeTwice_DoesNotDuplicate()
        {
            VillageBootstrap village = Boot();
            int children = _root.transform.Find("VillageWorld").childCount;
            Initialize(village);
            Assert.AreEqual(children, _root.transform.Find("VillageWorld").childCount);
            Assert.AreEqual(1, _root.transform.Cast<Transform>().Count(t => t.name == "VillageWorld"));
        }

        [Test]
        public void Camera_IsOrthographic()
        {
            VillageBootstrap village = Boot();
            Assert.IsNotNull(village.WorldCamera);
            Assert.IsTrue(village.WorldCamera.orthographic);
        }

        [Test]
        public void BuildingLabels_FollowTheLanguage()
        {
            UiLanguage before = UiText.Current;
            try
            {
                UiText.Current = UiLanguage.En;
                VillageBootstrap village = Boot();
                Assert.AreEqual("Lumber Yard", village.View.LabelText(ArtManifest.VillageLumberYard));
                village.ToggleLanguage();
                Assert.AreEqual("채석장", village.View.LabelText(ArtManifest.VillageQuarry));
            }
            finally
            {
                UiText.Current = before;
                UiLanguageSetting.Save(before);
            }
        }
    }
}
