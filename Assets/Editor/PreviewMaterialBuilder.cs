using System.Collections.Generic;
using DBV.Unity;
using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Art/Build Preview Materials: 커서 미리보기용 디더 재질을 아틀라스마다 하나씩(텍스처 없는 것 하나 포함) 만들고
    /// ArtCatalog.asset의 미리보기 재질 목록을 채운다(docs/specs/_archive/preview-dither.md §4.3). 재질 YAML을 직접 쓰지 않기 위한 도구다.
    /// 다시 실행하면 같은 경로의 재질을 갱신한다. 엔티티 목록에 새 아틀라스가 생기면 Table에 행을 더한다(시험이 막는다).
    /// </summary>
    public static class PreviewMaterialBuilder
    {
        private const string ShaderPath = "Assets/Art/Shaders/SG_DitherFade.shadergraph";
        private const string CatalogPath = "Assets/Art/Resources/ArtCatalog.asset";
        private const string Folder = "Assets/Art/Materials/Preview"; // [임시] 재질 폴더

        // 재질 이름 → _BaseMap 텍스처 경로(null = 텍스처 없음, 플레이스홀더용).
        private static readonly KeyValuePair<string, string>[] Table =
        {
            new KeyValuePair<string, string>("M_Preview_Dungeon", "Assets/Art/KayKit/Dungeon/dungeon_texture.png"),
            new KeyValuePair<string, string>("M_Preview_Skeleton", "Assets/Art/KayKit/Characters/Skeletons/skeleton_texture.png"),
            new KeyValuePair<string, string>("M_Preview_Hexagon", "Assets/Art/KayKit/Village/hexagons_medieval.png"),
            new KeyValuePair<string, string>("M_Preview_Plain", null),
        };

        [MenuItem("DBV/Art/Build Preview Materials")]
        public static void Build()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogError("DBV: preview shader not found: " + ShaderPath);
                return;
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogError("DBV: catalog not found (run DBV/Art/Build Catalog first): " + CatalogPath);
                return;
            }

            EnsureFolder(Folder);
            var materials = new List<Material>();
            foreach (KeyValuePair<string, string> row in Table)
            {
                Texture2D texture = null;
                if (row.Value != null)
                {
                    texture = AssetDatabase.LoadAssetAtPath<Texture2D>(row.Value);
                    if (texture == null)
                    {
                        Debug.LogError("DBV: preview texture not found for " + row.Key + ": " + row.Value);
                        continue;
                    }
                }

                string path = Folder + "/" + row.Key + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                else
                {
                    material.shader = shader;
                }

                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Fade", ArtCatalog.PreviewFade);
                EditorUtility.SetDirty(material);
                materials.Add(material);
            }

            catalog.SetPreviewMaterials(materials);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("DBV: built " + materials.Count + " preview materials in " + Folder);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
