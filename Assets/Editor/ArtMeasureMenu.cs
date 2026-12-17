using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Art/Measure Combat Art: 전투와 화면 작업(docs/specs/_archive/combat-and-look.md §4.4~4.5)에 쓰는 모델의 경계 상자를 재서
    /// Logs/cli/model-bounds-combat.txt에 쓴다. ArtCatalogBuilder 표의 배율과 오프셋을 정할 때 쓴다(배치모드 -executeMethod 가능).
    /// </summary>
    public static class ArtMeasureMenu
    {
        private static readonly string[] Paths =
        {
            "Assets/Art/KayKit/Dungeon/wall.fbx",
            "Assets/Art/KayKit/Dungeon/wall_corner.fbx",
            "Assets/Art/KayKit/Dungeon/wall_half.fbx",
            "Assets/Art/KayKit/Dungeon/wall_pillar.fbx",
            "Assets/Art/KayKit/Dungeon/wall_broken.fbx",
            "Assets/Art/KayKit/Dungeon/floor_tile_small_broken_A.fbx",
            "Assets/Art/KayKit/Dungeon/floor_tile_small_weeds_A.fbx",
            "Assets/Art/KayKit/Dungeon/floor_tile_small_decorated.fbx",
            "Assets/Art/KayKit/Dungeon/floor_dirt_small_A.fbx",
            "Assets/Art/KayKit/Dungeon/torch_mounted.fbx",
            "Assets/Art/KayKit/Dungeon/banner_red.fbx",
            "Assets/Art/KayKit/Dungeon/barrel_small_stack.fbx",
            "Assets/Art/KayKit/Dungeon/rubble_half.fbx",
            "Assets/Art/KayKit/Dungeon/candle_triple.fbx",
            "Assets/Art/KayKit/Dungeon/chest_gold.fbx",
            "Assets/Art/KayKit/Blocks/grass.fbx",
            "Assets/Art/KayKit/Blocks/dirt.fbx",
            "Assets/Art/KayKit/Blocks/dirt_with_grass.fbx",
            "Assets/Art/KayKit/Blocks/stone.fbx",
            "Assets/Art/KayKit/Blocks/stone_dark.fbx",
            "Assets/Art/KayKit/Blocks/sand_A.fbx",
            "Assets/Art/KayKit/Blocks/sand_with_grass.fbx",
            "Assets/Art/KayKit/Blocks/water.fbx",
            "Assets/Art/KayKit/Village/Forest/Rock_1_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Rock_3_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Bush_1_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Bush_2_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Grass_1_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Grass_2_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Tree_Bare_1_A_Color1.fbx",
            "Assets/Art/KayKit/Village/Forest/Tree_1_A_Color1.fbx",
            "Assets/Art/KayKit/Village/waterlily_A.fbx",
            "Assets/Art/KayKit/Village/waterlily_B.fbx",
            "Assets/Art/KayKit/Village/waterplant_A.fbx",
            "Assets/Art/KayKit/Village/waterplant_B.fbx",
            "Assets/Art/KayKit/Village/rock_single_A.fbx",
            "Assets/Art/KayKit/Characters/Adventurers/Knight.fbx",
            "Assets/Art/KayKit/Characters/Skeletons/Skeleton_Minion.fbx",
        };

        [MenuItem("DBV/Art/Measure Combat Art")]
        public static void Measure()
        {
            var sb = new StringBuilder();
            foreach (string path in Paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    sb.Append(path).Append(" : MISSING\n");
                    continue;
                }

                GameObject go = Object.Instantiate(prefab);
                Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
                Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds();
                for (int i = 1; i < rs.Length; i++)
                {
                    b.Encapsulate(rs[i].bounds);
                }

                var anim = go.GetComponentInChildren<Animator>(true);
                sb.Append(Path.GetFileName(path))
                    .Append(" : size=").Append(b.size.ToString("F3"))
                    .Append(" center=").Append(b.center.ToString("F3"))
                    .Append(" min.y=").Append(b.min.y.ToString("F3"))
                    .Append(" renderers=").Append(rs.Length)
                    .Append(" animator=").Append(anim != null ? (anim.avatar != null ? anim.avatar.name : "noavatar") : "none")
                    .Append('\n');
                Object.DestroyImmediate(go);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/Art/KayKit/Characters/Animations" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                sb.Append("clip ").Append(p).Append('\n');
            }

            foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets/Art/KayKit/Characters/Animations" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer != null)
                {
                    sb.Append("model ").Append(p).Append(" animationType=").Append(importer.animationType)
                        .Append(" avatarSetup=").Append(importer.avatarSetup).Append('\n');
                    foreach (ModelImporterClipAnimation clip in importer.defaultClipAnimations)
                    {
                        sb.Append("  take ").Append(clip.name).Append(" frames ").Append(clip.firstFrame).Append('-').Append(clip.lastFrame).Append('\n');
                    }
                }
            }

            foreach (string p in new[] { "Assets/Art/KayKit/Characters/Adventurers/Knight.fbx", "Assets/Art/KayKit/Characters/Skeletons/Skeleton_Minion.fbx", "Assets/Art/KayKit/Characters/Skeletons/Skeleton_Warrior.fbx" })
            {
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer != null)
                {
                    sb.Append("character ").Append(p).Append(" animationType=").Append(importer.animationType)
                        .Append(" avatarSetup=").Append(importer.avatarSetup).Append('\n');
                }
            }

            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "cli");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "model-bounds-combat.txt"), sb.ToString());
            Debug.Log("DBV: measured " + Paths.Length + " models");
        }
    }
}
