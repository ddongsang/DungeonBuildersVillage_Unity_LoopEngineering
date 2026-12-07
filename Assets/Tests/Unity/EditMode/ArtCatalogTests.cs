using System;
using System.Collections.Generic;
using System.IO;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-3-ui-art.md §5 조건 6, 7: 카탈로그 프리팹 사용/폴백, 벽 높이 배율, 프리팹 생성 호출 위치.</summary>
    public class ArtCatalogTests
    {
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private GameObject _parent;

        [SetUp]
        public void SetUp()
        {
            _parent = new GameObject("TestParent");
            _made.Add(_parent);
        }

        [TearDown]
        public void TearDown()
        {
            ArtManifest.ResetCatalogForTests();
            foreach (UnityEngine.Object o in _made)
            {
                if (o != null)
                {
                    UnityEngine.Object.DestroyImmediate(o);
                }
            }

            _made.Clear();
        }

        private GameObject MakeModel(string name)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube); // 시험용 모델(프리팹 대용)
            cube.name = name;
            _made.Add(cube);
            return cube;
        }

        private ArtCatalog Catalog(params ArtCatalog.Entry[] entries)
        {
            ArtCatalog catalog = ScriptableObject.CreateInstance<ArtCatalog>();
            catalog.SetEntries(entries);
            _made.Add(catalog);
            ArtManifest.SetCatalogForTests(catalog);
            return catalog;
        }

        [Test]
        public void WithoutACatalog_EverythingIsAPlaceholder()
        {
            ArtManifest.SetCatalogForTests(null);
            GameObject go = ArtManifest.Create("tile.floor", "t", _parent.transform, Vector3.zero);
            Assert.IsNull(go.GetComponent<ArtPrefabInstance>());
        }

        [Test]
        public void PrefabEntry_IsInstantiated_WithScaleOffsetYaw_AndNoColliders()
        {
            GameObject model = MakeModel("Model");
            Catalog(new ArtCatalog.Entry
            {
                Id = "entity.key_small",
                Prefab = model,
                Scale = new Vector3(2f, 3f, 4f),
                Offset = new Vector3(0.1f, 0.2f, 0.3f),
                YawDegrees = 90f,
                PivotAtBase = true
            });

            Vector3 basePos = new Vector3(5f, 0f, 7f);
            GameObject go = ArtManifest.Create("entity.key_small", "key1", _parent.transform, basePos);
            _made.Add(go);

            Assert.AreNotSame(model, go, "an instance, not the source object");
            Assert.AreEqual("key1", go.name);
            Assert.AreSame(_parent.transform, go.transform.parent);
            Assert.IsNotNull(go.GetComponent<ArtPrefabInstance>());
            Assert.AreEqual(0, go.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(new Vector3(2f, 3f, 4f), go.transform.localScale);
            Assert.AreEqual(5.1f, go.transform.localPosition.x, 1e-4f);
            Assert.AreEqual(0.2f, go.transform.localPosition.y, 1e-4f);
            Assert.AreEqual(7.3f, go.transform.localPosition.z, 1e-4f);
            Assert.AreEqual(90f, go.transform.localEulerAngles.y, 1e-3f);
        }

        [Test]
        public void EntryWithoutAPrefab_FallsBackToAPlaceholder()
        {
            Catalog(new ArtCatalog.Entry { Id = "tile.floor", Prefab = null });
            GameObject go = ArtManifest.Create("tile.floor", "t", _parent.transform, Vector3.zero);
            _made.Add(go);
            Assert.IsNull(go.GetComponent<ArtPrefabInstance>());
        }

        [Test]
        public void UnknownId_StillThrows_EvenWithACatalog()
        {
            Catalog(new ArtCatalog.Entry { Id = "entity.key_small", Prefab = MakeModel("m") });
            Assert.Throws<ArgumentException>(() => ArtManifest.Create("no.such.id", "x", _parent.transform, Vector3.zero));
        }

        [Test]
        public void WallHeight_ScalesAPrefab_ByTheFactorOfTheNominalHeight()
        {
            // tile.wall의 기준 높이는 1이고 가운데 원점 모델은 높이의 절반만큼 올라간다.
            Catalog(new ArtCatalog.Entry { Id = "tile.wall", Prefab = MakeModel("wallModel"), Scale = new Vector3(1f, 1f, 1f), PivotAtBase = false });

            GameObject go = ArtManifest.Create("tile.wall", "w", _parent.transform, Vector3.zero, 0.5f);
            _made.Add(go);
            Assert.AreEqual(0.5f, go.transform.localScale.y, 1e-4f);
            Assert.AreEqual(0.25f, go.transform.localPosition.y, 1e-4f);

            ArtManifest.SetHeight(go, 1f);
            Assert.AreEqual(1f, go.transform.localScale.y, 1e-4f);
            Assert.AreEqual(0.5f, go.transform.localPosition.y, 1e-4f);
        }

        [Test]
        public void ScaleColor_DarkensEveryRendererOfAPrefab()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                Assert.Ignore("URP Lit shader not available in this run");
            }

            GameObject model = MakeModel("colored");
            var material = new Material(lit);
            _made.Add(material);
            material.SetColor("_BaseColor", new Color(0.8f, 0.4f, 0.2f, 1f));
            model.GetComponent<Renderer>().sharedMaterial = material;
            Catalog(new ArtCatalog.Entry { Id = "entity.key_small", Prefab = model });

            GameObject go = ArtManifest.Create("entity.key_small", "k", _parent.transform, Vector3.zero);
            _made.Add(go);
            ArtManifest.ScaleColor(go, 0.5f);

            var block = new MaterialPropertyBlock();
            go.GetComponent<Renderer>().GetPropertyBlock(block);
            Color c = block.GetColor(Shader.PropertyToID("_BaseColor"));
            Assert.AreEqual(0.4f, c.r, 1e-3f);
            Assert.AreEqual(0.2f, c.g, 1e-3f);
            Assert.AreEqual(0.1f, c.b, 1e-3f);
        }

        [Test]
        public void ScaleColor_StillWorksOnPlaceholders()
        {
            ArtManifest.SetCatalogForTests(null);
            GameObject go = ArtManifest.Create("tile.floor", "t", _parent.transform, Vector3.zero);
            _made.Add(go);
            var before = new MaterialPropertyBlock();
            go.GetComponent<Renderer>().GetPropertyBlock(before);
            Color c0 = before.GetColor(Shader.PropertyToID("_BaseColor"));

            ArtManifest.ScaleColor(go, 0.5f);
            var after = new MaterialPropertyBlock();
            go.GetComponent<Renderer>().GetPropertyBlock(after);
            Color c1 = after.GetColor(Shader.PropertyToID("_BaseColor"));
            Assert.AreEqual(c0.r * 0.5f, c1.r, 1e-4f);
        }

        private Material LitMaterial(Texture baseMap)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                Assert.Ignore("URP Lit shader not available in this run");
            }

            var m = new Material(lit);
            m.SetTexture("_BaseMap", baseMap);
            _made.Add(m);
            return m;
        }

        private Texture2D TestTexture(string name)
        {
            var t = new Texture2D(2, 2) { name = name };
            _made.Add(t);
            return t;
        }

        [Test]
        public void ApplyPreviewLook_SwapsToThePreviewMaterialOfTheSameTexture_AndTurnsOffShadows()
        {
            // docs/specs/_archive/preview-dither.md §4.5
            Texture2D atlas = TestTexture("atlas");
            Material original = LitMaterial(atlas);
            original.SetColor("_BaseColor", Color.yellow);
            Material previewAtlas = LitMaterial(atlas);
            Material previewPlain = LitMaterial(null);
            GameObject model = MakeModel("withAtlas");
            model.GetComponent<Renderer>().sharedMaterial = original;
            ArtCatalog catalog = Catalog(new ArtCatalog.Entry { Id = "entity.key_small", Prefab = model });
            catalog.SetPreviewMaterials(new[] { previewPlain, previewAtlas });

            GameObject go = ArtManifest.Create("entity.key_small", "p", _parent.transform, Vector3.zero);
            _made.Add(go);
            ArtManifest.ApplyPreviewLook(go);

            Renderer r = go.GetComponent<Renderer>();
            Assert.AreSame(previewAtlas, r.sharedMaterial);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode);
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            Assert.AreEqual(Color.yellow, block.GetColor(Shader.PropertyToID("_BaseColor")), "the original color moves to the block");
            Assert.AreSame(original, model.GetComponent<Renderer>().sharedMaterial, "the source renderer keeps its material");
            Assert.AreEqual(Color.yellow, original.GetColor("_BaseColor"), "the material asset is not written");
        }

        [Test]
        public void ApplyPreviewLook_NoTextureUsesThePlainMaterial_AndAnUnknownTextureIsLeftAsIs()
        {
            Material previewPlain = LitMaterial(null);
            Material noTexture = LitMaterial(null);
            Material otherAtlas = LitMaterial(TestTexture("other"));
            GameObject plain = MakeModel("plain");
            plain.GetComponent<Renderer>().sharedMaterial = noTexture;
            GameObject other = MakeModel("other");
            other.GetComponent<Renderer>().sharedMaterial = otherAtlas;
            ArtCatalog catalog = Catalog(
                new ArtCatalog.Entry { Id = "entity.key_small", Prefab = plain },
                new ArtCatalog.Entry { Id = "entity.key_boss", Prefab = other });
            catalog.SetPreviewMaterials(new[] { previewPlain });

            GameObject a = ArtManifest.Create("entity.key_small", "a", _parent.transform, Vector3.zero);
            GameObject b = ArtManifest.Create("entity.key_boss", "b", _parent.transform, Vector3.zero);
            _made.Add(a);
            _made.Add(b);
            ArtManifest.ApplyPreviewLook(a);
            ArtManifest.ApplyPreviewLook(b);

            Assert.AreSame(previewPlain, a.GetComponent<Renderer>().sharedMaterial);
            Assert.AreSame(otherAtlas, b.GetComponent<Renderer>().sharedMaterial, "no matching preview material: unchanged");
        }

        [Test]
        public void ApplyPreviewLook_WithoutPreviewMaterials_ChangesNothing()
        {
            Material original = LitMaterial(null);
            GameObject model = MakeModel("m");
            model.GetComponent<Renderer>().sharedMaterial = original;
            Catalog(new ArtCatalog.Entry { Id = "entity.key_small", Prefab = model });

            GameObject go = ArtManifest.Create("entity.key_small", "p", _parent.transform, Vector3.zero);
            _made.Add(go);
            UnityEngine.Rendering.ShadowCastingMode shadows = go.GetComponent<Renderer>().shadowCastingMode;
            ArtManifest.ApplyPreviewLook(go);

            Assert.AreSame(original, go.GetComponent<Renderer>().sharedMaterial);
            Assert.AreEqual(shadows, go.GetComponent<Renderer>().shadowCastingMode);
        }

        [Test]
        public void PanelYaw_FollowsTheWallsAroundTheCell()
        {
            var room = new DBV.Core.Dungeon.RoomData
            {
                Tiles = new List<string> { "#####", "#.#.#", "#...#", "#####" }
            };
            Assert.AreEqual(0f, RoomLayout.PanelYaw(room, 1, 1), "walls left and right: panel spans x");
            Assert.AreEqual(90f, RoomLayout.PanelYaw(room, 2, 2), "walls above and below: panel spans z");
            Assert.AreEqual(0f, RoomLayout.PanelYaw(room, 1, 2), "corner-like cell: default");
        }

        [Test]
        public void PrimitiveAndInstantiateCalls_LiveOnlyInArtManifest()
        {
            string root = Path.Combine(Application.dataPath, "Scripts", "Unity");
            var offenders = new List<string>();
            foreach (string path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(path) == "ArtManifest.cs")
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimStart();
                    if (line.StartsWith("//"))
                    {
                        continue;
                    }

                    if (line.Contains("CreatePrimitive(") || line.Contains("Object.Instantiate(") || line.Contains(" Instantiate("))
                    {
                        offenders.Add(Path.GetFileName(path) + ":" + (i + 1));
                    }
                }
            }

            Assert.IsEmpty(offenders, "visual objects are created only in ArtManifest: " + string.Join(", ", offenders));
        }
    }
}
