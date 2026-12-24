using System.Collections.Generic;
using DBV.Unity;
using UnityEditor;
using UnityEngine;

namespace DBV.EditorTools
{
    /// <summary>
    /// 메뉴 DBV/Art/Build Catalog: 아래 표(ID → 프리팹 경로, 스케일, 오프셋, 회전, 피벗)로 Assets/Art/Resources/ArtCatalog.asset을 만들고 갱신한다
    /// (docs/specs/_archive/m6-3-ui-art.md §4.4). 씬/프리팹 YAML을 직접 쓰지 않기 위한 도구다. 표는 ④단계에서 모델을 연결하며 채운다(지금은 비어 있다).
    /// 표에 없는 ID는 플레이스홀더로 남는다.
    /// </summary>
    public static class ArtCatalogBuilder
    {
        private const string AssetPath = "Assets/Art/Resources/ArtCatalog.asset";

        private struct Row
        {
            public string Id;
            public string PrefabPath;
            public Vector3 Scale;
            public Vector3 Offset;
            public float Yaw;
            public bool PivotAtBase;

            public Row(string id, string prefabPath, Vector3 scale, Vector3 offset, float yaw, bool pivotAtBase)
            {
                Id = id;
                PrefabPath = prefabPath;
                Scale = scale;
                Offset = offset;
                Yaw = yaw;
                PivotAtBase = pivotAtBase;
            }
        }

        private const string Dun = "Assets/Art/KayKit/Dungeon/";
        private const string Chr = "Assets/Art/KayKit/Characters/";
        private const string Vil = "Assets/Art/KayKit/Village/";
        private const string Blk = "Assets/Art/KayKit/Blocks/";

        private static Row R(string id, string path, float scale, float ox, float oy, float oz, bool pivotAtBase)
        {
            return new Row(id, path, new Vector3(scale, scale, scale), new Vector3(ox, oy, oz), 0f, pivotAtBase);
        }

        // 축별 배율이 필요한 행(바닥 모델을 늘려 벽 블록으로 쓰는 경우 등)용.
        private static Row RS(string id, string path, float sx, float sy, float sz, float ox, float oy, float oz, bool pivotAtBase)
        {
            return new Row(id, path, new Vector3(sx, sy, sz), new Vector3(ox, oy, oz), 0f, pivotAtBase);
        }

        // ④단계 연결표 [임시]: 치수는 docs/specs/_archive/m6-3-art-mapping.md §8의 측정값. 스케일은 균등 배율, 오프셋은 칸 바닥 기준(월드 단위).
        // PivotAtBase=true: 모델 원점이 바닥이라 높이 보정을 하지 않는다. 표에 없는 ID는 플레이스홀더로 남는다.
        private static readonly Row[] Table =
        {
            // 벽: 바닥 타일을 세로로 늘려 1칸 블록으로 쓴다(원본 y -0.1~0.05 → 0~1). 높이는 ArtManifest가 규칙대로 다시 맞춘다.
            // 석조 벽(docs/specs/_archive/combat-and-look.md §4.5): 늘린 바닥 타일 대신 돌 블록(BlockBits stone, 2.02 정육면체, 원점이 가운데)을 1칸에 맞춘다.
            // 원점이 가운데라 오프셋 0.5를 높이 배율과 함께 곱해 바닥이 0에 오게 한다(ArtPrefabInstance.ApplyFactor).
            R("tile.wall", Blk + "stone.fbx", 0.495f, 0f, 0.5f, 0f, true),
            // 방 컨셉(docs/specs/_archive/combat-and-look.md §4.4). 치수는 Logs/cli/model-bounds-combat.txt(메뉴 DBV/Art/Measure Combat Art).
            R("tile.floor.stone_b", Dun + "floor_tile_small_broken_A.fbx", 0.5f, 0f, -0.025f, 0f, true),
            R("tile.floor.stone_c", Dun + "floor_tile_small_weeds_A.fbx", 0.5f, 0f, -0.025f, 0f, true),
            R("tile.floor.forest", Blk + "grass.fbx", 0.5f, 0f, -0.5f, 0f, true),
            R("tile.wall.forest", Blk + "dirt_with_grass.fbx", 0.49f, 0f, 0.5f, 0f, true),
            R("tile.pit.forest", Blk + "dirt.fbx", 0.48f, 0f, -0.9f, 0f, true),
            R("tile.floor.water", Blk + "sand_A.fbx", 0.48f, 0f, -0.5f, 0f, true),
            R("tile.wall.water", Blk + "stone_dark.fbx", 0.488f, 0f, 0.5f, 0f, true),
            R("tile.pit.water", Blk + "water.fbx", 0.5f, 0f, -0.8f, 0f, true),
            R("decor.stone.barrel", Dun + "barrel_small_stack.fbx", 0.4f, 0f, 0f, 0f, true),
            R("decor.stone.banner", Dun + "banner_red.fbx", 0.3f, 0f, -0.16f, 0f, true),
            R("decor.stone.torch", Dun + "torch_mounted.fbx", 0.6f, 0f, 0.23f, 0f, true),
            R("decor.stone.rubble", Dun + "rubble_half.fbx", 0.2f, 0.4f, 0f, 0f, true),
            R("decor.stone.candle", Dun + "candle_triple.fbx", 0.35f, 0f, 0f, 0f, true),
            R("decor.forest.tree", Vil + "Forest/Tree_Bare_1_A_Color1.fbx", 0.5f, 0f, 0.13f, 0f, true),
            R("decor.forest.rock", Vil + "Forest/Rock_3_A_Color1.fbx", 0.8f, 0f, 0.37f, 0f, true),
            R("decor.forest.bush", Vil + "Forest/Bush_2_A_Color1.fbx", 1.2f, 0f, 0f, 0f, true),
            R("decor.forest.grass", Vil + "Forest/Grass_1_A_Color1.fbx", 0.6f, 0f, 0f, 0f, true),
            R("decor.forest.pebble", Vil + "Forest/Rock_1_A_Color1.fbx", 0.4f, 0f, 0f, 0f, true),
            R("decor.water.rock", Vil + "rock_single_A.fbx", 3f, 0f, 0f, 0f, true),
            R("decor.water.plant", Vil + "waterplant_B.fbx", 3f, 0f, 0.06f, 0f, true),
            R("decor.water.lily", Vil + "waterlily_B.fbx", 3f, 0f, 0.01f, 0f, true),
            R("decor.water.plant_small", Vil + "waterplant_A.fbx", 2f, 0f, 0.04f, 0f, true),
            R("marker.boss_token", Dun + "chest_gold.fbx", 0.35f, 0f, 0f, 0f, true),
            // 바닥: 2칸 폭 타일을 0.5배, 윗면이 y 0이 되도록 내린다.
            R("tile.floor", Dun + "floor_tile_small.fbx", 0.5f, 0f, -0.025f, 0f, true),
            // 구덩이: 열린 격자판(4x2)을 가로 0.25, 세로 0.5배로 1칸에 맞추고 윗면을 -0.3에 둔다.
            RS("tile.pit", Dun + "floor_tile_grate_open.fbx", 0.25f, 0.5f, 0.5f, 0f, -0.325f, 0f, true),
            R("entity.push_block", Dun + "box_large.fbx", 0.6f, 0f, 0f, 0f, true),
            R("entity.door_locked", Dun + "wall_gated.fbx", 0.25f, 0f, 0f, 0f, true),
            R("entity.door_switch", Dun + "wall_archedwindow_gated.fbx", 0.25f, 0f, 0f, 0f, true),
            R("entity.bomb_wall", Dun + "wall_cracked.fbx", 0.25f, 0f, 0f, 0f, true),
            R("entity.block_reset", Dun + "pillar_decorated.fbx", 0.3f, 0f, 0f, 0f, true),
            R("entity.key_small", Dun + "key.fbx", 0.6f, 0f, 0f, 0f, false),
            R("entity.key_boss", Dun + "keyring.fbx", 0.6f, 0f, 0f, 0f, false),
            R("marker.goal", Vil + "flag_blue.fbx", 3f, 0f, 0f, 0.33f, true),
            R("player", Chr + "Adventurers/Knight.fbx", 0.35f, 0f, 0.06f, 0f, true),
            R("entity.enemy_basic", Chr + "Skeletons/Skeleton_Minion.fbx", 0.35f, 0f, 0.06f, 0f, true),
            R("entity.boss", Chr + "Skeletons/Skeleton_Warrior.fbx", 0.45f, 0f, 0.06f, 0f, true),
            R("entity.item_bomb", Vil + "barrel.fbx", 2f, 0f, 0f, 0f, true),
            // 마을 (docs/specs/_archive/village-3d.md §4.3)
            R("village.ground", Vil + "hex_grass.fbx", 1f, 0f, 0f, 0f, true),
            R("village.lumber_yard", Vil + "building_lumbermill_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.quarry", Vil + "building_mine_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.home", Vil + "building_home_A_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.stock_wood", Vil + "resource_lumber.fbx", 1f, 0f, 0f, 0f, true),
            R("village.stock_stone", Vil + "resource_stone.fbx", 1f, 0f, 0f, 0f, true),
            // 지형과 배경을 담은 프리팹. 메뉴 DBV/Village/Build Backdrop Prefab이 만든다.
            R("village.backdrop", "Assets/Art/Village/VillageBackdrop.prefab", 1f, 0f, 0f, 0f, true),
            // 마을 배경 (docs/specs/_archive/village-terrain.md §4.5). 배율은 VillageLayout의 배치가 정한다.
            R("village.bg.castle", Vil + "building_castle_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.church", Vil + "building_church_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tavern", Vil + "building_tavern_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.home_a", Vil + "building_home_A_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.home_b", Vil + "building_home_B_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.market", Vil + "building_market_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.blacksmith", Vil + "building_blacksmith_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.windmill", Vil + "building_windmill_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.well", Vil + "building_well_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tower", Vil + "building_tower_A_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.archery_range", Vil + "building_archeryrange_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.barracks", Vil + "building_barracks_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.hill_trees_a", Vil + "hills_A_trees.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.hill_trees_b", Vil + "hills_B_trees.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.hill_trees_c", Vil + "hills_C_trees.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.hill_a", Vil + "hill_single_A.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.hill_b", Vil + "hill_single_B.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.barrel", Vil + "barrel.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.crate_big", Vil + "crate_A_big.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.crate_long", Vil + "crate_long_A.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.sack", Vil + "sack.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tent", Vil + "tent.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.wheelbarrow", Vil + "wheelbarrow.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.weapon_rack", Vil + "weaponrack.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.flag", Vil + "flag_blue.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_1a", Vil + "Forest/Tree_1_A_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_1b", Vil + "Forest/Tree_1_B_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_1c", Vil + "Forest/Tree_1_C_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_2a", Vil + "Forest/Tree_2_A_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_2b", Vil + "Forest/Tree_2_B_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_2c", Vil + "Forest/Tree_2_C_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_3a", Vil + "Forest/Tree_3_A_Color1.fbx", 1f, 0f, 0f, 0f, true),
            R("village.bg.tree_4a", Vil + "Forest/Tree_4_A_Color1.fbx", 1f, 0f, 0f, 0f, true),
        };

        private const string Anim = "Assets/Art/KayKit/Characters/Animations/";

        // 캐릭터 동작(docs/specs/_archive/combat-and-look.md §4.5): ID, 애니메이션 FBX, 그 안의 테이크 이름.
        private static readonly string[,] ClipTable =
        {
            { ArtManifest.AnimIdle, Anim + "Rig_Medium_General.fbx", "Idle_A" },
            { ArtManifest.AnimWalk, Anim + "Rig_Medium_MovementBasic.fbx", "Walking_A" },
            { ArtManifest.AnimAttack, Anim + "Rig_Medium_CombatMelee.fbx", "Melee_1H_Attack_Chop" },
            { ArtManifest.AnimHit, Anim + "Rig_Medium_General.fbx", "Hit_A" },
            { ArtManifest.AnimDeath, Anim + "Rig_Medium_General.fbx", "Death_A" },
        };

        private static List<ArtCatalog.ClipEntry> BuildClips()
        {
            var clips = new List<ArtCatalog.ClipEntry>();
            for (int i = 0; i < ClipTable.GetLength(0); i++)
            {
                AnimationClip found = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ClipTable[i, 1]))
                {
                    var clip = o as AnimationClip;
                    if (clip != null && clip.name == ClipTable[i, 2])
                    {
                        found = clip;
                        break;
                    }
                }

                if (found == null)
                {
                    Debug.LogError("DBV: clip not found for " + ClipTable[i, 0] + ": " + ClipTable[i, 1] + " / " + ClipTable[i, 2]);
                    continue;
                }

                clips.Add(new ArtCatalog.ClipEntry { Id = ClipTable[i, 0], Clip = found });
            }

            return clips;
        }

        private const string Ui = "Assets/Art/Kenney/UI/";

        // UI 스킨(docs/specs/_archive/combat-and-look.md §4.6). 먼저 메뉴 DBV/Art/Import UI Sprites로 스프라이트 임포트를 맞춘다.
        private static readonly string[,] SpriteTable =
        {
            { ArtManifest.UiButton, Ui + "button_rectangle_depth_flat.png" },
            { ArtManifest.UiButtonFlat, Ui + "button_rectangle_flat.png" },
            { ArtManifest.UiPanel, Ui + "input_rectangle.png" },
            { ArtManifest.UiFrame, Ui + "button_rectangle_border.png" },
            { ArtManifest.UiBarBack, Ui + "slide_horizontal_grey.png" },
            { ArtManifest.UiBarFill, Ui + "slide_horizontal_grey_section_wide.png" },
            { ArtManifest.UiDivider, Ui + "divider.png" },
            { ArtManifest.UiIconCheck, Ui + "icon_checkmark.png" },
            { ArtManifest.UiIconCross, Ui + "icon_cross.png" },
            // 교체용 UI 그림: 임포트 설정은 UiSkinImporter가 맞춘다.
            { ArtManifest.UiSkinPanel, UiSkinImporter.Dir + "panel.png" },
            { ArtManifest.UiSkinButton, UiSkinImporter.Dir + "button.png" },
            { ArtManifest.UiSkinButtonPrimary, UiSkinImporter.Dir + "button_primary.png" },
            { ArtManifest.UiSkinTitleTab, UiSkinImporter.Dir + "title_tab.png" },
            { ArtManifest.UiSkinPill, UiSkinImporter.Dir + "pill.png" },
            { ArtManifest.UiSkinBubble, UiSkinImporter.Dir + "bubble.png" },
            { ArtManifest.UiSkinIconWood, UiSkinImporter.Dir + "icon_wood.png" },
            { ArtManifest.UiSkinIconStone, UiSkinImporter.Dir + "icon_stone.png" },
            { ArtManifest.UiSkinIconGold, UiSkinImporter.Dir + "icon_gold.png" },
            { ArtManifest.UiSkinIconBuild, UiSkinImporter.Dir + "icon_build.png" },
            { ArtManifest.UiSkinIconMine, UiSkinImporter.Dir + "icon_mine.png" },
            { ArtManifest.UiSkinIconImported, UiSkinImporter.Dir + "icon_imported.png" },
        };

        private static List<ArtCatalog.SpriteEntry> BuildSprites()
        {
            var sprites = new List<ArtCatalog.SpriteEntry>();
            for (int i = 0; i < SpriteTable.GetLength(0); i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteTable[i, 1]);
                if (sprite == null)
                {
                    Debug.LogError("DBV: sprite not found for " + SpriteTable[i, 0] + ": " + SpriteTable[i, 1]);
                    continue;
                }

                sprites.Add(new ArtCatalog.SpriteEntry { Id = SpriteTable[i, 0], Sprite = sprite });
            }

            return sprites;
        }

        [MenuItem("DBV/Art/Build Catalog")]
        public static void Build()
        {
            var known = new HashSet<string>(ArtManifest.AllIds);
            var entries = new List<ArtCatalog.Entry>();
            foreach (Row row in Table)
            {
                if (!known.Contains(row.Id))
                {
                    Debug.LogError("DBV: unknown art id in the catalog table: " + row.Id);
                    continue;
                }

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(row.PrefabPath);
                if (prefab == null)
                {
                    Debug.LogError("DBV: prefab not found for " + row.Id + ": " + row.PrefabPath);
                    continue;
                }

                entries.Add(new ArtCatalog.Entry
                {
                    Id = row.Id,
                    Prefab = prefab,
                    Scale = row.Scale,
                    Offset = row.Offset,
                    YawDegrees = row.Yaw,
                    PivotAtBase = row.PivotAtBase
                });
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ArtCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }

            catalog.SetEntries(entries);
            catalog.SetClips(BuildClips());
            catalog.SetSprites(BuildSprites());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("DBV: built " + AssetPath + " with " + entries.Count + " entries");
        }
    }
}
