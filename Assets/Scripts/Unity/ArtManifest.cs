using System;
using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>플레이스홀더 규격: 프리미티브 종류, 색, 크기, 바닥 위 높이(중심의 y).</summary>
    public struct PlaceholderSpec
    {
        public PrimitiveType Primitive;
        public Color Color;
        public Vector3 Scale;
        public float CenterY;

        public PlaceholderSpec(PrimitiveType primitive, Color color, Vector3 scale, float centerY)
        {
            Primitive = primitive;
            Color = color;
            Scale = scale;
            CenterY = centerY;
        }
    }

    /// <summary>
    /// 시각 요소는 문자열 ID로만 참조한다 (CLAUDE.md Architecture rule 5). 지금은 모든 ID가 프리미티브 플레이스홀더이고,
    /// 실제 아트가 들어오면 이 표의 규격만 바꾼다. GameObject.CreatePrimitive는 이 파일에서만 호출한다.
    /// </summary>
    public static class ArtManifest
    {
        public const string TileFloor = "tile.floor";
        public const string TileWall = "tile.wall";
        public const string TilePit = "tile.pit";
        public const string MarkerGoal = "marker.goal";
        public const string MarkerStart = "marker.start";
        public const string MarkerLink = "marker.link";
        public const string MarkerLinkOneWay = "marker.link_oneway";
        public const string MarkerLinkBeam = "marker.link_beam";
        public const string MarkerLinkBeamOneWay = "marker.link_beam_oneway";
        public const string MarkerCursor = "marker.cursor";
        public const string MarkerPending = "marker.pending";
        public const string MarkerSelection = "marker.selection";
        /// <summary>쓰러진 보스의 출현 칸에 남는 징표(docs/specs/_archive/combat-and-look.md §4.3). 밟으면 사라진다.</summary>
        public const string MarkerBossToken = "marker.boss_token";
        public const string Player = "player";
        /// <summary>적 공격 예고의 바닥 표시(docs/specs/_archive/m6-7-combat-feel.md §4.1). 색은 CombatView가 SetColor로 정한다.</summary>
        public const string FxTelegraphBox = "fx.telegraph_box";
        public const string FxTelegraphDisc = "fx.telegraph_disc";
        /// <summary>맞은 자리에서 퍼지는 고리(docs/specs/_archive/m6-7-combat-feel.md §4.2). 메시는 코드로 만든다.</summary>
        public const string FxShockwave = "fx.shockwave";
        /// <summary>처치 때 튀는 조각(docs/specs/_archive/m6-7-combat-feel.md §4.3).</summary>
        public const string FxShard = "fx.shard";
        public const string VillageGround = "village.ground";
        public const string VillageBackdropId = "village.backdrop";
        public const string VillageLumberYard = "village.lumber_yard";
        public const string VillageQuarry = "village.quarry";
        public const string VillageHome = "village.home";
        public const string VillageStockWood = "village.stock_wood";
        public const string VillageStockStone = "village.stock_stone";
        /// <summary>아직 짓지 않은 건물 자리(docs/specs/_archive/village-economy.md §4.5) [임시].</summary>
        public const string VillagePlot = "village.plot";
        /// <summary>건물 위 미수령 아이콘(docs/specs/_archive/village-feedback.md §4.2) [임시: 구 placeholder, ASSET_REQUESTS.md 참고].</summary>
        public const string VillagePendingWood = "village.pending.wood";
        public const string VillagePendingStone = "village.pending.stone";
        /// <summary>건설 진행 막대의 바탕과 채움, 완료 대기 아이콘(docs/specs/_archive/village-build-time.md §4.6) [임시: placeholder].</summary>
        public const string VillageBuildBarBack = "village.build_bar.back";
        public const string VillageBuildBarFill = "village.build_bar.fill";
        public const string VillageReady = "village.ready";

        // 마을 배경 장식(docs/specs/_archive/village-terrain.md §4.3). 보기 전용이다.
        public const string BgCastle = "village.bg.castle";
        public const string BgChurch = "village.bg.church";
        public const string BgTavern = "village.bg.tavern";
        public const string BgHomeA = "village.bg.home_a";
        public const string BgHomeB = "village.bg.home_b";
        public const string BgMarket = "village.bg.market";
        public const string BgBlacksmith = "village.bg.blacksmith";
        public const string BgWindmill = "village.bg.windmill";
        public const string BgWell = "village.bg.well";
        public const string BgTower = "village.bg.tower";
        public const string BgArcheryRange = "village.bg.archery_range";
        public const string BgBarracks = "village.bg.barracks";
        public const string BgHillTreesA = "village.bg.hill_trees_a";
        public const string BgHillTreesB = "village.bg.hill_trees_b";
        public const string BgHillTreesC = "village.bg.hill_trees_c";
        public const string BgHillA = "village.bg.hill_a";
        public const string BgHillB = "village.bg.hill_b";
        public const string BgTree1A = "village.bg.tree_1a";
        public const string BgTree1B = "village.bg.tree_1b";
        public const string BgTree1C = "village.bg.tree_1c";
        public const string BgTree2A = "village.bg.tree_2a";
        public const string BgTree2B = "village.bg.tree_2b";
        public const string BgTree2C = "village.bg.tree_2c";
        public const string BgTree3A = "village.bg.tree_3a";
        public const string BgTree4A = "village.bg.tree_4a";
        public const string BgBarrel = "village.bg.barrel";
        public const string BgCrateBig = "village.bg.crate_big";
        public const string BgCrateLong = "village.bg.crate_long";
        public const string BgSack = "village.bg.sack";
        public const string BgTent = "village.bg.tent";
        public const string BgWheelbarrow = "village.bg.wheelbarrow";
        public const string BgWeaponRack = "village.bg.weapon_rack";
        public const string BgFlag = "village.bg.flag";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly Dictionary<string, PlaceholderSpec> Specs = Build();

        private static Dictionary<string, PlaceholderSpec> Build()
        {
            var cube = PrimitiveType.Cube;
            var d = new Dictionary<string, PlaceholderSpec>
            {
                { TileFloor, new PlaceholderSpec(cube, new Color(0.62f, 0.58f, 0.5f), new Vector3(1f, 0.1f, 1f), -0.05f) },
                { TileWall, new PlaceholderSpec(cube, new Color(0.35f, 0.33f, 0.38f), new Vector3(1f, 1f, 1f), 0.5f) },
                { TilePit, new PlaceholderSpec(cube, new Color(0.08f, 0.08f, 0.1f), new Vector3(1f, 0.1f, 1f), -0.35f) },
                { MarkerGoal, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.85f, 0.2f), new Vector3(0.8f, 0.02f, 0.8f), 0.02f) },
                { MarkerStart, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.3f, 0.7f, 1f), new Vector3(0.7f, 0.02f, 0.7f), 0.02f) },
                { MarkerLink, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.7f, 0.4f, 1f), new Vector3(0.95f, 0.02f, 0.95f), 0.03f) },
                { MarkerLinkOneWay, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.5f, 0.1f), new Vector3(0.95f, 0.02f, 0.95f), 0.03f) },
                // 방 이동 포털의 기둥(M4.1 §4.4): 벽보다 높이 솟아 멀리서도 보인다.
                { MarkerLinkBeam, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.7f, 0.4f, 1f), new Vector3(0.14f, 0.9f, 0.14f), 0.9f) },
                { MarkerLinkBeamOneWay, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.5f, 0.1f), new Vector3(0.14f, 0.9f, 0.14f), 0.9f) },
                { MarkerCursor, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 1f, 1f), new Vector3(0.95f, 0.02f, 0.95f), 0.06f) },
                { MarkerPending, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.2f, 0.9f), new Vector3(0.5f, 0.03f, 0.5f), 0.09f) },
                // 선택된 엔티티 표식(entity-facing §4.5): 커서보다 조금 큰 노란 원판이라 커서 아래로 테두리가 보인다.
                { MarkerSelection, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.9f, 0.1f), new Vector3(1.1f, 0.02f, 1.1f), 0.04f) },
                // 보스 징표(docs/specs/_archive/combat-and-look.md §4.3): 금빛 상자.
                { MarkerBossToken, new PlaceholderSpec(cube, new Color(1f, 0.8f, 0.2f), new Vector3(0.5f, 0.4f, 0.4f), 0.2f) },
                { FxTelegraphBox, new PlaceholderSpec(cube, new Color(1f, 1f, 1f), new Vector3(1f, 0.002f, 1f), 0f) },
                { FxTelegraphDisc, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 1f, 1f), new Vector3(1f, 0.001f, 1f), 0f) },
                { FxShockwave, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 1f, 1f), new Vector3(1f, 1f, 1f), 0f) },
                { FxShard, new PlaceholderSpec(cube, new Color(1f, 1f, 1f), new Vector3(0.15f, 0.15f, 0.15f), 0f) },
                { Player, new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.2f, 0.6f, 1f), new Vector3(0.6f, 0.5f, 0.6f), 0.5f) },
                { "entity.key_small", new PlaceholderSpec(PrimitiveType.Sphere, new Color(1f, 0.9f, 0.2f), new Vector3(0.4f, 0.4f, 0.4f), 0.4f) },
                { "entity.key_boss", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.9f, 0.2f, 0.2f), new Vector3(0.5f, 0.5f, 0.5f), 0.4f) },
                // 구분(M4.1 §4.3): 잠긴 문은 짙은 빨강의 얇고 높은 모양, 스위치 문은 청록, 밀기 블록은 밝은 돌 회색, 폭탄 벽은 갈색 기운의 낮은 벽.
                { "entity.door_locked", new PlaceholderSpec(cube, new Color(0.65f, 0.1f, 0.1f), new Vector3(0.9f, 1.3f, 0.5f), 0.65f) },
                { "entity.switch", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.2f, 0.9f, 0.4f), new Vector3(0.6f, 0.05f, 0.6f), 0.05f) },
                { "entity.door_switch", new PlaceholderSpec(cube, new Color(0.1f, 0.7f, 0.7f), new Vector3(0.9f, 1.3f, 0.5f), 0.65f) },
                { "entity.push_block", new PlaceholderSpec(cube, new Color(0.82f, 0.82f, 0.85f), new Vector3(0.9f, 0.9f, 0.9f), 0.45f) },
                { "entity.bomb_wall", new PlaceholderSpec(cube, new Color(0.65f, 0.5f, 0.3f), new Vector3(0.95f, 0.8f, 0.95f), 0.4f) },
                { "entity.item_bomb", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.1f, 0.1f, 0.1f), new Vector3(0.45f, 0.45f, 0.45f), 0.3f) },
                { "entity.hook_point", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.7f, 0.7f, 0.7f), new Vector3(0.3f, 0.5f, 0.3f), 0.5f) },
                // 밀기 블록 리셋 기둥(docs/specs/_archive/m4-1-play-ux.md §4.2): 눈에 띄는 밝은 주황 기둥.
                { "entity.block_reset", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.55f, 0.1f), new Vector3(0.55f, 0.6f, 0.55f), 0.6f) },
                { "entity.enemy_basic", new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.85f, 0.25f, 0.25f), new Vector3(0.5f, 0.4f, 0.5f), 0.4f) },
                { "entity.boss", new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.6f, 0.1f, 0.5f), new Vector3(0.9f, 0.7f, 0.9f), 0.7f) },
                // 방 컨셉(docs/specs/_archive/combat-and-look.md §4.4) [임시]: 아트가 없을 때의 색 상자.
                { TileFloorStoneB, new PlaceholderSpec(cube, new Color(0.58f, 0.55f, 0.48f), new Vector3(1f, 0.1f, 1f), -0.05f) },
                { TileFloorStoneC, new PlaceholderSpec(cube, new Color(0.56f, 0.6f, 0.48f), new Vector3(1f, 0.1f, 1f), -0.05f) },
                { TileFloorForest, new PlaceholderSpec(cube, new Color(0.35f, 0.6f, 0.3f), new Vector3(1f, 0.1f, 1f), -0.05f) },
                { TileWallForest, new PlaceholderSpec(cube, new Color(0.45f, 0.33f, 0.2f), new Vector3(1f, 1f, 1f), 0.5f) },
                { TilePitForest, new PlaceholderSpec(cube, new Color(0.15f, 0.1f, 0.06f), new Vector3(1f, 0.1f, 1f), -0.35f) },
                { TileFloorWater, new PlaceholderSpec(cube, new Color(0.76f, 0.7f, 0.5f), new Vector3(1f, 0.1f, 1f), -0.05f) },
                { TileWallWater, new PlaceholderSpec(cube, new Color(0.25f, 0.3f, 0.38f), new Vector3(1f, 1f, 1f), 0.5f) },
                { TilePitWater, new PlaceholderSpec(cube, new Color(0.15f, 0.35f, 0.7f), new Vector3(1f, 0.1f, 1f), -0.25f) },
                { "decor.stone.barrel", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.5f, 0.32f, 0.18f), new Vector3(0.5f, 0.35f, 0.5f), 0.35f) },
                { "decor.stone.banner", new PlaceholderSpec(cube, new Color(0.7f, 0.15f, 0.15f), new Vector3(0.5f, 1f, 0.08f), 0.5f) },
                { "decor.stone.torch", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(1f, 0.6f, 0.2f), new Vector3(0.12f, 0.4f, 0.12f), 0.4f) },
                { "decor.stone.rubble", new PlaceholderSpec(cube, new Color(0.45f, 0.43f, 0.42f), new Vector3(0.7f, 0.3f, 0.6f), 0.15f) },
                { "decor.stone.candle", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.95f, 0.9f, 0.7f), new Vector3(0.08f, 0.1f, 0.08f), 0.1f) },
                { "decor.forest.tree", new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.3f, 0.5f, 0.25f), new Vector3(0.6f, 0.7f, 0.6f), 0.7f) },
                { "decor.forest.rock", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.5f, 0.5f, 0.48f), new Vector3(0.6f, 0.4f, 0.6f), 0.2f) },
                { "decor.forest.bush", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.25f, 0.55f, 0.22f), new Vector3(0.6f, 0.5f, 0.6f), 0.25f) },
                { "decor.forest.grass", new PlaceholderSpec(cube, new Color(0.4f, 0.7f, 0.3f), new Vector3(0.2f, 0.15f, 0.2f), 0.075f) },
                { "decor.forest.pebble", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.55f, 0.55f, 0.52f), new Vector3(0.18f, 0.1f, 0.18f), 0.05f) },
                { "decor.water.rock", new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.4f, 0.45f, 0.5f), new Vector3(0.7f, 0.3f, 0.7f), 0.15f) },
                { "decor.water.plant", new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.2f, 0.55f, 0.45f), new Vector3(0.25f, 0.4f, 0.25f), 0.4f) },
                { "decor.water.lily", new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.3f, 0.65f, 0.35f), new Vector3(0.4f, 0.01f, 0.4f), 0.02f) },
                { "decor.water.plant_small", new PlaceholderSpec(PrimitiveType.Capsule, new Color(0.25f, 0.6f, 0.45f), new Vector3(0.12f, 0.12f, 0.12f), 0.12f) },
                // 마을(docs/specs/_archive/village-3d.md §4.3) [임시]. 지면은 원기둥(두께 1, 층으로 쌓는다)이고 윗면이 y = 0이다.
                { VillageGround, new PlaceholderSpec(PrimitiveType.Cylinder, new Color(0.42f, 0.66f, 0.32f), new Vector3(1.96f, 0.5f, 1.96f), -0.5f) },
                { VillageLumberYard, new PlaceholderSpec(cube, new Color(0.55f, 0.35f, 0.18f), new Vector3(1.2f, 1f, 1.2f), 0.5f) },
                { VillageQuarry, new PlaceholderSpec(cube, new Color(0.5f, 0.52f, 0.56f), new Vector3(1.2f, 1f, 1.2f), 0.5f) },
                { VillageHome, new PlaceholderSpec(cube, new Color(0.92f, 0.85f, 0.65f), new Vector3(0.9f, 0.8f, 0.9f), 0.4f) },
                { VillageStockWood, new PlaceholderSpec(cube, new Color(0.7f, 0.5f, 0.28f), new Vector3(0.5f, 0.3f, 0.5f), 0.15f) },
                { VillageStockStone, new PlaceholderSpec(cube, new Color(0.7f, 0.72f, 0.76f), new Vector3(0.5f, 0.3f, 0.5f), 0.15f) },
                // 미건설 빈 터 [임시]: 납작한 흙색 판(docs/specs/_archive/village-economy.md §4.5).
                { VillagePlot, new PlaceholderSpec(cube, new Color(0.55f, 0.42f, 0.28f), new Vector3(1.3f, 0.08f, 1.3f), 0.04f) },
                // 미수령 아이콘 [임시]: 목재는 갈색 구, 석재는 회색 구(docs/specs/_archive/village-feedback.md §4.2).
                { VillagePendingWood, new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.72f, 0.45f, 0.18f), new Vector3(1.2f, 1.2f, 1.2f), 0.6f) },
                { VillagePendingStone, new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.62f, 0.64f, 0.7f), new Vector3(1.2f, 1.2f, 1.2f), 0.6f) },
                // 건설 진행 막대 [임시]: 어두운 바탕 위에 조금 두꺼운 초록 채움(길이는 VillageView가 정한다). 완료 아이콘은 초록 구.
                { VillageBuildBarBack, new PlaceholderSpec(cube, new Color(0.15f, 0.14f, 0.16f), new Vector3(3f, 0.35f, 0.2f), 0f) },
                { VillageBuildBarFill, new PlaceholderSpec(cube, new Color(0.35f, 0.85f, 0.3f), new Vector3(3f, 0.45f, 0.3f), 0f) },
                { VillageReady, new PlaceholderSpec(PrimitiveType.Sphere, new Color(0.35f, 0.9f, 0.35f), new Vector3(1.2f, 1.2f, 1.2f), 0.6f) },
            };
            AddVillageBackground(d);
            // 지형과 배경을 담은 프리팹(docs/specs/_archive/village-terrain.md §4.1). 카탈로그에 없으면 VillageView가 데이터로 직접 만든다.
            Box(d, VillageBackdropId, new Color(0.42f, 0.66f, 0.32f), 1f, 1f, 1f);
            return d;
        }

        /// <summary>마을 배경의 플레이스홀더 [임시]. 크기는 배치 배율 1 기준의 대략값이다.</summary>
        private static void AddVillageBackground(Dictionary<string, PlaceholderSpec> d)
        {
            var wall = new Color(0.85f, 0.78f, 0.62f);
            var stone = new Color(0.55f, 0.58f, 0.64f);
            var wood = new Color(0.6f, 0.42f, 0.25f);
            var hill = new Color(0.5f, 0.6f, 0.35f);
            var leaf = new Color(0.35f, 0.65f, 0.3f);

            Box(d, BgCastle, stone, 2f, 3.8f, 2.2f);
            Box(d, BgChurch, wall, 1.3f, 1.6f, 1.4f);
            Box(d, BgTavern, wall, 1.2f, 1.4f, 1.3f);
            Box(d, BgHomeA, wall, 0.9f, 0.9f, 0.9f);
            Box(d, BgHomeB, wall, 1.1f, 1.2f, 1.2f);
            Box(d, BgMarket, wall, 1.8f, 1f, 1.4f);
            Box(d, BgBlacksmith, stone, 1.3f, 1f, 1.3f);
            Box(d, BgWindmill, wall, 1f, 1.4f, 1f);
            Box(d, BgWell, stone, 0.6f, 0.7f, 0.7f);
            Box(d, BgTower, stone, 1.2f, 2.2f, 1.2f);
            Box(d, BgArcheryRange, wall, 1.8f, 1.7f, 1.8f);
            Box(d, BgBarracks, stone, 1.8f, 1.6f, 1.8f);
            Box(d, BgHillTreesA, hill, 1.7f, 1.2f, 1.7f);
            Box(d, BgHillTreesB, hill, 1.5f, 1.3f, 1.6f);
            Box(d, BgHillTreesC, hill, 1.7f, 1.2f, 1.8f);
            Box(d, BgHillA, hill, 1.3f, 0.3f, 1.2f);
            Box(d, BgHillB, hill, 1.4f, 0.4f, 1.6f);
            Tree(d, BgTree1A, leaf, 2f, 4f);
            Tree(d, BgTree1B, leaf, 2.5f, 4.8f);
            Tree(d, BgTree1C, leaf, 4f, 7.8f);
            Tree(d, BgTree2A, leaf, 2f, 4.6f);
            Tree(d, BgTree2B, leaf, 2.2f, 6f);
            Tree(d, BgTree2C, leaf, 3f, 7f);
            Tree(d, BgTree3A, leaf, 2.5f, 3.5f);
            Tree(d, BgTree4A, leaf, 2f, 5.2f);
            Box(d, BgBarrel, wood, 0.2f, 0.22f, 0.2f);
            Box(d, BgCrateBig, wood, 0.26f, 0.22f, 0.26f);
            Box(d, BgCrateLong, wood, 0.26f, 0.15f, 0.42f);
            Box(d, BgSack, wall, 0.2f, 0.12f, 0.2f);
            Box(d, BgTent, wall, 0.7f, 0.5f, 0.7f);
            Box(d, BgWheelbarrow, wood, 0.48f, 0.2f, 0.55f);
            Box(d, BgWeaponRack, wood, 0.22f, 0.24f, 0.24f);
            Box(d, BgFlag, stone, 0.08f, 0.28f, 0.26f);
        }

        private static void Box(Dictionary<string, PlaceholderSpec> d, string id, Color color, float width, float height, float depth)
        {
            d.Add(id, new PlaceholderSpec(PrimitiveType.Cube, color, new Vector3(width, height, depth), height * 0.5f));
        }

        private static void Tree(Dictionary<string, PlaceholderSpec> d, string id, Color color, float width, float height)
        {
            d.Add(id, new PlaceholderSpec(PrimitiveType.Capsule, color, new Vector3(width, height * 0.5f, width), height * 0.5f));
        }

        // ---- 방 컨셉 (docs/specs/_archive/combat-and-look.md §4.4) ----

        public const string TileFloorStoneB = "tile.floor.stone_b";
        public const string TileFloorStoneC = "tile.floor.stone_c";
        public const string TileFloorForest = "tile.floor.forest";
        public const string TileWallForest = "tile.wall.forest";
        public const string TilePitForest = "tile.pit.forest";
        public const string TileFloorWater = "tile.floor.water";
        public const string TileWallWater = "tile.wall.water";
        public const string TilePitWater = "tile.pit.water";

        /// <summary>컨셉 하나의 바닥/벽/구덩이/장식 ID와 빛. 장식은 키 큰 것(방 바깥)과 낮은 것(바닥)으로 나눈다.</summary>
        public sealed class ThemeLook
        {
            public string Theme;
            public string Floor;
            /// <summary>바닥 변형(좌표에서 결정적으로 고른다). 없으면 빈 배열.</summary>
            public string[] FloorVariants;
            public string Wall;
            public string Pit;
            public string[] TallDecor;
            public string[] LowDecor;
            public Color Ambient;
            public Color Background;
            public Color LightColor;
            public float LightIntensity;
        }

        private static readonly ThemeLook StoneLook = new ThemeLook
        {
            Theme = RoomTheme.Stone, Floor = TileFloor, FloorVariants = new[] { TileFloorStoneB, TileFloorStoneC }, Wall = TileWall, Pit = TilePit,
            TallDecor = new[] { "decor.stone.barrel", "decor.stone.banner", "decor.stone.torch", "decor.stone.rubble" },
            LowDecor = new[] { "decor.stone.candle" },
            Ambient = new Color(0.42f, 0.4f, 0.4f), Background = new Color(0.08f, 0.08f, 0.1f),
            LightColor = new Color(1f, 0.93f, 0.8f), LightIntensity = 1.1f
        };

        private static readonly ThemeLook ForestLook = new ThemeLook
        {
            Theme = RoomTheme.Forest, Floor = TileFloorForest, FloorVariants = new string[0], Wall = TileWallForest, Pit = TilePitForest,
            TallDecor = new[] { "decor.forest.tree", "decor.forest.rock", "decor.forest.bush" },
            LowDecor = new[] { "decor.forest.grass", "decor.forest.pebble" },
            Ambient = new Color(0.42f, 0.52f, 0.38f), Background = new Color(0.1f, 0.17f, 0.1f),
            LightColor = new Color(1f, 0.97f, 0.82f), LightIntensity = 1.2f
        };

        private static readonly ThemeLook WaterLook = new ThemeLook
        {
            Theme = RoomTheme.Water, Floor = TileFloorWater, FloorVariants = new string[0], Wall = TileWallWater, Pit = TilePitWater,
            TallDecor = new[] { "decor.water.rock", "decor.water.plant" },
            LowDecor = new[] { "decor.water.lily", "decor.water.plant_small" },
            Ambient = new Color(0.28f, 0.42f, 0.62f), Background = new Color(0.04f, 0.1f, 0.2f),
            LightColor = new Color(0.6f, 0.8f, 1f), LightIntensity = 0.95f
        };

        /// <summary>방 컨셉의 모양(null과 모르는 값은 석조).</summary>
        public static ThemeLook LookFor(string theme)
        {
            switch (RoomTheme.Resolve(theme))
            {
                case RoomTheme.Forest: return ForestLook;
                case RoomTheme.Water: return WaterLook;
                default: return StoneLook;
            }
        }

        /// <summary>컨셉과 칸 좌표를 본 타일 ID(바닥 변형은 좌표에서 결정적으로). 모르는 문자는 null.</summary>
        public static string IdForTile(char tile, string theme, int x, int y)
        {
            ThemeLook look = LookFor(theme);
            switch (tile)
            {
                case TileLegend.Floor:
                    int h = RoomDecor.Hash(x, y, 7);
                    if (look.FloorVariants.Length > 0 && h % 9 == 0)
                    {
                        return look.FloorVariants[(h / 9) % look.FloorVariants.Length];
                    }

                    return look.Floor;
                case TileLegend.Wall: return look.Wall;
                case TileLegend.Pit: return look.Pit;
                default: return null;
            }
        }

        public static IReadOnlyCollection<string> AllIds
        {
            get { return Specs.Keys; }
        }

        public static bool TryGet(string id, out PlaceholderSpec spec)
        {
            return Specs.TryGetValue(id, out spec);
        }

        /// <summary>타일 문자(TileLegend)의 ID. 모르는 문자는 null.</summary>
        public static string IdForTile(char tile)
        {
            switch (tile)
            {
                case TileLegend.Floor: return TileFloor;
                case TileLegend.Wall: return TileWall;
                case TileLegend.Pit: return TilePit;
                default: return null;
            }
        }

        /// <summary>엔티티 종류의 ID. Unknown은 null.</summary>
        public static string IdForEntity(EntityType type)
        {
            switch (type)
            {
                case EntityType.KeySmall: return "entity.key_small";
                case EntityType.KeyBoss: return "entity.key_boss";
                case EntityType.DoorLocked: return "entity.door_locked";
                case EntityType.Switch: return "entity.switch";
                case EntityType.DoorSwitch: return "entity.door_switch";
                case EntityType.PushBlock: return "entity.push_block";
                case EntityType.BombWall: return "entity.bomb_wall";
                case EntityType.HookPoint: return "entity.hook_point";
                case EntityType.EnemyBasic: return "entity.enemy_basic";
                case EntityType.Boss: return "entity.boss";
                case EntityType.ItemBomb: return "entity.item_bomb";
                case EntityType.BlockReset: return "entity.block_reset";
                default: return null;
            }
        }

        // ---- 프리셋 썸네일 색 (docs/specs/_archive/m5-3-room-preset.md §4.7). 모두 [임시]. 3D 오브젝트가 아니라 칸 색이라 Specs와 따로 둔다.

        private static readonly Dictionary<ThumbCell, string> ThumbIds = new Dictionary<ThumbCell, string>
        {
            { ThumbCell.Floor, "thumb.floor" },
            { ThumbCell.Wall, "thumb.wall" },
            { ThumbCell.Pit, "thumb.pit" },
            { ThumbCell.Key, "thumb.key" },
            { ThumbCell.Door, "thumb.door" },
            { ThumbCell.Switch, "thumb.switch" },
            { ThumbCell.Block, "thumb.block" },
            { ThumbCell.Reset, "thumb.reset" },
            { ThumbCell.Enemy, "thumb.enemy" },
            { ThumbCell.Boss, "thumb.boss" },
            { ThumbCell.Other, "thumb.other" }
        };

        // 같은 종류의 3D 플레이스홀더 색과 맞춘다(바닥/벽/구덩이/열쇠/문/스위치/블록/리셋/적/보스).
        private static readonly Dictionary<string, Color> ThumbColors = new Dictionary<string, Color>
        {
            { "thumb.floor", new Color(0.62f, 0.58f, 0.5f) },
            { "thumb.wall", new Color(0.25f, 0.24f, 0.3f) },
            { "thumb.pit", new Color(0.05f, 0.05f, 0.07f) },
            { "thumb.key", new Color(1f, 0.9f, 0.2f) },
            { "thumb.door", new Color(0.65f, 0.1f, 0.1f) },
            { "thumb.switch", new Color(0.2f, 0.9f, 0.4f) },
            { "thumb.block", new Color(0.9f, 0.9f, 0.95f) },
            { "thumb.reset", new Color(1f, 0.55f, 0.1f) },
            { "thumb.enemy", new Color(0.85f, 0.25f, 0.25f) },
            { "thumb.boss", new Color(0.6f, 0.1f, 0.5f) },
            { "thumb.other", new Color(0.65f, 0.5f, 0.3f) }
        };

        public static IReadOnlyCollection<string> ThumbIdList
        {
            get { return ThumbColors.Keys; }
        }

        public static string ThumbId(ThumbCell cell)
        {
            string id;
            return ThumbIds.TryGetValue(cell, out id) ? id : "thumb.other";
        }

        public static bool TryThumbColor(string id, out Color color)
        {
            return ThumbColors.TryGetValue(id ?? string.Empty, out color);
        }

        // ---- 프리팹 카탈로그 (docs/specs/_archive/m6-3-ui-art.md §4.4) ----

        private const string CatalogResourcePath = "ArtCatalog";
        private static ArtCatalog _catalog;
        private static bool _catalogLoaded;

        // ---- 캐릭터 동작 (docs/specs/_archive/combat-and-look.md §4.5, Rig_Medium_*) ----
        public const string AnimIdle = "anim.idle";
        public const string AnimWalk = "anim.walk";
        public const string AnimAttack = "anim.attack";
        public const string AnimHit = "anim.hit";
        public const string AnimDeath = "anim.death";

        /// <summary>동작 클립 ID 전부(카탈로그 누락 시험이 쓴다).</summary>
        public static readonly string[] AllClipIds = { AnimIdle, AnimWalk, AnimAttack, AnimHit, AnimDeath };

        /// <summary>카탈로그의 동작 클립. 없으면 null(그때는 코드 효과로 대신한다).</summary>
        public static AnimationClip Clip(string id)
        {
            AnimationClip clip;
            ArtCatalog catalog = Catalog;
            return catalog != null && catalog.TryGetClip(id, out clip) ? clip : null;
        }

        // ---- UI 스킨 (docs/specs/_archive/combat-and-look.md §4.6, Kenney UI Pack Grey) ----
        public const string UiButton = "ui.button";
        public const string UiButtonFlat = "ui.button_flat";
        public const string UiPanel = "ui.panel";
        public const string UiFrame = "ui.frame";
        public const string UiBarBack = "ui.bar_back";
        public const string UiBarFill = "ui.bar_fill";
        public const string UiDivider = "ui.divider";
        public const string UiIconCheck = "ui.icon_check";
        public const string UiIconCross = "ui.icon_cross";

        // ---- 교체용 UI 그림 (docs/specs/m6-8-ui-skin.md §4.5). 파일은 Assets/Art/Ui/, 지금은 임시 그림이다. ----
        public const string UiSkinPanel = "ui.skin.panel";
        public const string UiSkinButton = "ui.skin.button";
        public const string UiSkinButtonPrimary = "ui.skin.button_primary";
        public const string UiSkinTitleTab = "ui.skin.title_tab";
        public const string UiSkinPill = "ui.skin.pill";
        public const string UiSkinBubble = "ui.skin.bubble";
        public const string UiSkinIconWood = "ui.skin.icon_wood";
        public const string UiSkinIconStone = "ui.skin.icon_stone";
        public const string UiSkinIconGold = "ui.skin.icon_gold";
        public const string UiSkinIconBuild = "ui.skin.icon_build";
        public const string UiSkinIconMine = "ui.skin.icon_mine";
        public const string UiSkinIconImported = "ui.skin.icon_imported";

        /// <summary>UI 스프라이트 ID 전부(카탈로그 누락 시험이 쓴다).</summary>
        public static readonly string[] AllSpriteIds = { UiButton, UiButtonFlat, UiPanel, UiFrame, UiBarBack, UiBarFill, UiDivider, UiIconCheck, UiIconCross,
            UiSkinPanel, UiSkinButton, UiSkinButtonPrimary, UiSkinTitleTab, UiSkinPill, UiSkinBubble,
            UiSkinIconWood, UiSkinIconStone, UiSkinIconGold, UiSkinIconBuild, UiSkinIconMine, UiSkinIconImported };

        /// <summary>카탈로그의 UI 스프라이트. 없으면 null(그때는 단색 사각형으로 남는다).</summary>
        public static Sprite UiSprite(string id)
        {
            Sprite sprite;
            ArtCatalog catalog = Catalog;
            return catalog != null && catalog.TryGetSprite(id, out sprite) ? sprite : null;
        }

        /// <summary>Resources의 ArtCatalog 에셋(없으면 null). 처음 부를 때 한 번만 읽는다.</summary>
        public static ArtCatalog Catalog
        {
            get
            {
                if (!_catalogLoaded)
                {
                    _catalog = Resources.Load<ArtCatalog>(CatalogResourcePath);
                    _catalogLoaded = true;
                }

                return _catalog;
            }
        }

        /// <summary>카탈로그에 이 ID의 프리팹이 있는지.</summary>
        public static bool HasPrefab(string id)
        {
            ArtCatalog catalog = Catalog;
            ArtCatalog.Entry entry;
            return catalog != null && catalog.TryGet(id, out entry) && entry.Prefab != null;
        }

        /// <summary>시험용: 카탈로그를 바꿔 끼운다(null이면 전부 플레이스홀더).</summary>
        public static void SetCatalogForTests(ArtCatalog catalog)
        {
            _catalog = catalog;
            _catalogLoaded = true;
        }

        /// <summary>시험용: 다음 접근에서 Resources를 다시 읽게 한다.</summary>
        public static void ResetCatalogForTests()
        {
            _catalog = null;
            _catalogLoaded = false;
        }

        /// <summary>Create가 만든 벽 오브젝트의 높이를 바꾼다(바닥 기준 유지: 중심 y = 높이/2).</summary>
        /// <summary>프리팹 모델의 회전을 카탈로그 기본 회전에 더해 정한다(플레이스홀더는 그대로 둔다).</summary>
        public static void AddYaw(GameObject go, float degrees)
        {
            if (degrees != 0f && go.GetComponent<ArtPrefabInstance>() != null)
            {
                go.transform.localRotation = go.transform.localRotation * Quaternion.Euler(0f, degrees, 0f);
            }
        }

        public static bool IsPanel(string artId)
        {
            return artId == "entity.door_locked" || artId == "entity.door_switch" || artId == "entity.bomb_wall";
        }

        public static void SetHeight(GameObject go, float height)
        {
            ArtPrefabInstance prefabInstance = go.GetComponent<ArtPrefabInstance>();
            if (prefabInstance != null)
            {
                prefabInstance.ApplyHeight(height);
                return;
            }

            Vector3 s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x, height, s.z);
            Vector3 p = go.transform.localPosition;
            go.transform.localPosition = new Vector3(p.x, height * 0.5f, p.z);
        }

        /// <summary>오브젝트의 현재 색(속성 블록)에 밝기 배율을 곱한다. 에디터가 활성/비활성 방을 구분할 때만 쓴다.</summary>
        public static void ScaleColor(GameObject go, float factor)
        {
            MultiplyColor(go, new Color(factor, factor, factor, 1f));
        }

        /// <summary>
        /// 오브젝트의 현재 색(속성 블록, 없으면 재질)에 색을 곱한다. 인스턴스 속성만 바꾸고 재질 에셋은 건드리지 않는다.
        /// 투명하게 만들지 않는다(알파는 그대로). 한 번 만든 오브젝트에 처음 한 번만 부른다(부를 때마다 곱해진다).
        /// </summary>
        public static void MultiplyColor(GameObject go, Color factor)
        {
            // 플레이스홀더는 렌더러 하나에 속성 블록 색이 있고, 프리팹은 렌더러가 여럿이며 색이 재질에 있다.
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                Color c;
                if (block.HasColor(BaseColorId))
                {
                    c = block.GetColor(BaseColorId);
                }
                else if (renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(BaseColorId))
                {
                    c = renderer.sharedMaterial.GetColor(BaseColorId);
                }
                else
                {
                    continue; // 이 셰이더는 _BaseColor가 없어 어둡게 할 수 없다.
                }

                c = new Color(c.r * factor.r, c.g * factor.g, c.b * factor.b, c.a);
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                renderer.SetPropertyBlock(block);
            }
        }

        /// <summary>플레이스홀더의 색을 정한다(곱하지 않는다). 코드 효과용이라 그림자는 끈다.</summary>
        public static void SetColor(GameObject go, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            block.SetColor(ColorId, color);
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                renderer.SetPropertyBlock(block);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>고리 메시의 굵기 단계 수(0이 가장 굵다).</summary>
        public const int RingSteps = 6;

        private static readonly Mesh[] Rings = new Mesh[RingSteps];

        /// <summary>바닥에 눕힌 바깥 반지름 1의 고리. 단계가 올라갈수록 얇다. 한 번 만들어 다시 쓴다.</summary>
        public static Mesh RingMesh(int step)
        {
            if (Rings[step] != null)
            {
                return Rings[step];
            }

            const int segments = 40;
            float inner = 1f - Mathf.Lerp(0.3f, 0.05f, step / (RingSteps - 1f));
            var vertices = new Vector3[segments * 2];
            var normals = new Vector3[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * 2f * Mathf.PI / segments;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = dir;
                vertices[i * 2 + 1] = dir * inner;
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;
                int next = (i + 1) % segments * 2;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = i * 2 + 1;
                triangles[t + 2] = next;
                triangles[t + 3] = next;
                triangles[t + 4] = i * 2 + 1;
                triangles[t + 5] = next + 1;
            }

            var mesh = new Mesh { name = "DBV Ring " + step, vertices = vertices, normals = normals, triangles = triangles };
            Rings[step] = mesh;
            return mesh;
        }

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static bool _warnedPreviewMaterial;

        /// <summary>
        /// 커서 미리보기 모양(docs/specs/_archive/preview-dither.md §4.5): 모든 렌더러의 재질 칸을 같은 텍스처의 디더 재질로 바꾸고 그림자를 끈다.
        /// 원래 재질의 _BaseColor는 속성 블록으로 옮겨 색을 유지한다. 재질 에셋은 읽기만 한다. 대응하는 디더 재질이 없는 칸은
        /// 그대로 두고 경고를 한 번 남긴다. 카탈로그나 디더 재질이 없으면 아무것도 하지 않는다(불투명 미리보기).
        /// 틴트(MultiplyColor)보다 먼저 부른다.
        /// </summary>
        public static void ApplyPreviewLook(GameObject go)
        {
            ArtCatalog catalog = Catalog;
            if (catalog == null || catalog.PreviewMaterials.Count == 0)
            {
                return;
            }

            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                if (slots.Length == 0)
                {
                    continue;
                }

                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                Material first = slots[0];
                if (!block.HasColor(BaseColorId) && first != null && first.HasProperty(BaseColorId))
                {
                    Color c = first.GetColor(BaseColorId);
                    block.SetColor(BaseColorId, c);
                    block.SetColor(ColorId, c);
                    renderer.SetPropertyBlock(block);
                }

                for (int i = 0; i < slots.Length; i++)
                {
                    Material original = slots[i];
                    Texture baseMap = original != null && original.HasProperty(BaseMapId) ? original.GetTexture(BaseMapId) : null;
                    Material preview;
                    if (catalog.TryGetPreviewMaterial(baseMap, out preview))
                    {
                        slots[i] = preview;
                    }
                    else if (!_warnedPreviewMaterial)
                    {
                        _warnedPreviewMaterial = true;
                        Debug.LogWarning("DBV: no preview material for texture '" + (baseMap != null ? baseMap.name : "none") + "' on " + go.name +
                                         " (run DBV/Art/Build Preview Materials, docs/specs/_archive/preview-dither.md §4.3)");
                    }
                }

                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// ID의 플레이스홀더를 parent 아래 basePos(바닥 기준 위치)에 만든다. 콜라이더는 쓰지 않으므로 제거한다.
        /// heightOverride가 양수이면 높이를 그 값으로 바꾼다(벽 높이 조절용).
        /// </summary>
        public static GameObject Create(string id, string objectName, Transform parent, Vector3 basePos, float heightOverride = -1f)
        {
            PlaceholderSpec spec;
            if (!Specs.TryGetValue(id, out spec))
            {
                throw new ArgumentException("unknown art id: " + id);
            }

            ArtCatalog catalog = Catalog;
            ArtCatalog.Entry entry;
            if (catalog != null && catalog.TryGet(id, out entry))
            {
                return CreateFromPrefab(id, entry, spec, objectName, parent, basePos, heightOverride);
            }

            GameObject go = GameObject.CreatePrimitive(spec.Primitive);
            if (id == FxShockwave)
            {
                go.GetComponent<MeshFilter>().sharedMesh = RingMesh(0);
            }

            go.name = objectName;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                ViewObjects.Dispose(col);
            }

            Vector3 scale = spec.Scale;
            float centerY = spec.CenterY;
            if (heightOverride > 0f)
            {
                scale.y = heightOverride;
                centerY = heightOverride * 0.5f;
            }

            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.transform.localPosition = basePos + new Vector3(0f, centerY, 0f);

            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, spec.Color);
            block.SetColor(ColorId, spec.Color);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
            return go;
        }

        /// <summary>
        /// 카탈로그의 프리팹으로 만든다. 콜라이더는 모두 제거하고, 높이 배율은 플레이스홀더의 기준 높이(spec.Scale.y) 대비로
        /// 적용한다(모델이 기준 높이만큼 큰 단위 모델이라는 가정). 색은 프리팹 재질을 그대로 쓴다.
        /// </summary>
        private static GameObject CreateFromPrefab(string id, ArtCatalog.Entry entry, PlaceholderSpec spec, string objectName, Transform parent,
            Vector3 basePos, float heightOverride)
        {
            GameObject go = UnityEngine.Object.Instantiate(entry.Prefab);
            go.name = objectName;
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true))
            {
                ViewObjects.Dispose(col);
            }

            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0f, entry.YawDegrees, 0f);
            go.transform.localPosition = new Vector3(basePos.x + entry.Offset.x, 0f, basePos.z + entry.Offset.z);

            var info = go.AddComponent<ArtPrefabInstance>();
            info.Init(entry.Scale, entry.Offset, basePos.y, spec.CenterY, spec.Scale.y, entry.PivotAtBase);
            info.ApplyFactor(heightOverride > 0f ? heightOverride / spec.Scale.y : 1f);
            return go;
        }
    }
}
