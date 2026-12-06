using System.IO;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/village-terrain.md §6 불변식 6~8, 11과 이름표 언어 전환.</summary>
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
            int expected = VillageTerrain.Cells().Sum(c => VillageTerrain.Layers(c).Count()) + VillageLayout.Objects.Count;
            Assert.AreEqual(expected, village.View.ObjectCount);
            Assert.AreEqual(expected, _root.transform.Find("VillageWorld").GetComponentsInChildren<MeshFilter>().Length);
        }

        [Test]
        public void BackdropPrefabInTheCatalog_ReplacesTheGeneratedBackground()
        {
            var model = new GameObject("fake backdrop");
            var catalog = ScriptableObject.CreateInstance<ArtCatalog>();
            try
            {
                catalog.SetEntries(new[] { new ArtCatalog.Entry { Id = ArtManifest.VillageBackdropId, Prefab = model } });
                ArtManifest.SetCatalogForTests(catalog);
                VillageBootstrap village = Boot();
                Assert.AreEqual(1 + VillageLayout.Game.Count, village.View.ObjectCount);
                Transform world = _root.transform.Find("VillageWorld");
                Assert.IsNotNull(world.Find(ArtManifest.VillageBackdropId));
                Assert.IsNull(world.Find(VillageBackdrop.GroundGroup));
            }
            finally
            {
                Object.DestroyImmediate(model);
                Object.DestroyImmediate(catalog);
            }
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
        public void Camera_IsPerspective_AndShowsTheGameBuildings()
        {
            VillageBootstrap village = Boot();
            Camera camera = village.WorldCamera;
            Assert.IsNotNull(camera);
            Assert.IsFalse(camera.orthographic);
            try
            {
                foreach (float aspect in new[] { 16f / 9f, 4f / 3f })
                {
                    camera.aspect = aspect;
                    VillageView.ApplyCamera(camera, aspect);
                    foreach (VillagePlacement p in VillageLayout.Objects.Where(o => o.ArtId == ArtManifest.VillageLumberYard
                        || o.ArtId == ArtManifest.VillageQuarry || o.ArtId == ArtManifest.VillageHome))
                    {
                        Vector3 v = camera.WorldToViewportPoint(p.World);
                        Assert.Greater(v.z, 0f, p.ArtId);
                        Assert.That(v.x, Is.InRange(0f, 1f), p.ArtId + " " + aspect);
                        Assert.That(v.y, Is.InRange(0f, 1f), p.ArtId + " " + aspect);
                    }
                }
            }
            finally
            {
                camera.ResetAspect();
            }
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
