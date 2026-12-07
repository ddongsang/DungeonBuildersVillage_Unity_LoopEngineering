using System;
using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>
    /// docs/specs/_archive/preview-dither.md §6 E1~E3: 실제 셰이더와 카탈로그의 미리보기 재질. 재질은 메뉴 DBV/Art/Build Preview Materials가 만든다
    /// (메뉴를 실행하지 않았거나 새 아틀라스가 빠지면 실패한다).
    /// </summary>
    public class PreviewMaterialTests
    {
        private static ArtCatalog RealCatalog()
        {
            ArtCatalog catalog = Resources.Load<ArtCatalog>("ArtCatalog");
            Assert.IsNotNull(catalog, "Assets/Art/Resources/ArtCatalog.asset");
            return catalog;
        }

        [Test]
        public void E1_TheDitherShaderExists_WithItsProperties()
        {
            Shader shader = Shader.Find(ArtCatalog.PreviewShaderName);
            Assert.IsNotNull(shader, ArtCatalog.PreviewShaderName);
            foreach (string property in new[] { "_BaseMap", "_BaseColor", "_Fade" })
            {
                Assert.GreaterOrEqual(shader.FindPropertyIndex(property), 0, property);
            }
        }

        [Test]
        public void E2_EveryEntityModelMaterial_HasAPreviewMaterialOfTheSameTexture()
        {
            ArtCatalog catalog = RealCatalog();
            int baseMap = Shader.PropertyToID("_BaseMap");
            var missing = new List<string>();
            Material plain;
            if (!catalog.TryGetPreviewMaterial(null, out plain))
            {
                missing.Add("(placeholder: no texture)");
            }

            foreach (EntityType type in Enum.GetValues(typeof(EntityType)))
            {
                string id = ArtManifest.IdForEntity(type);
                ArtCatalog.Entry entry;
                if (id == null || !catalog.TryGet(id, out entry))
                {
                    continue; // 플레이스홀더는 위의 텍스처 없는 재질을 쓴다
                }

                foreach (Renderer r in entry.Prefab.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material m in r.sharedMaterials)
                    {
                        Texture t = m != null && m.HasProperty(baseMap) ? m.GetTexture(baseMap) : null;
                        Material preview;
                        if (!catalog.TryGetPreviewMaterial(t, out preview))
                        {
                            missing.Add(id + ": " + (t != null ? t.name : "none"));
                        }
                    }
                }
            }

            Assert.IsEmpty(missing, "run DBV/Art/Build Preview Materials or add the atlas to its table: " + string.Join(", ", missing));
        }

        [Test]
        public void E3_PreviewMaterials_UseTheDitherShader_WhiteColor_AndTheFadeConstant()
        {
            ArtCatalog catalog = RealCatalog();
            Assert.AreEqual(4, catalog.PreviewMaterials.Count, "dungeon, skeleton, hexagon, plain");
            foreach (Material m in catalog.PreviewMaterials)
            {
                Assert.IsNotNull(m);
                Assert.AreEqual(ArtCatalog.PreviewShaderName, m.shader.name, m.name);
                Assert.AreEqual(ArtCatalog.PreviewFade, m.GetFloat("_Fade"), 1e-5f, m.name);
                Assert.AreEqual(Color.white, m.GetColor("_BaseColor"), m.name);
            }
        }
    }
}
