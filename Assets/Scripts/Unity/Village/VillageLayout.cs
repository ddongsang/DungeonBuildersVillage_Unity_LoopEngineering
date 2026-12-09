using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>마을에 놓는 것 하나: 아트 ID, 월드 (x, z), 회전(도), 배율, 아래를 평평하게 할 반경(0이면 없음). 높이는 VillageTerrain이 정한다.</summary>
    public struct VillagePlacement
    {
        public string ArtId;
        public float X;
        public float Z;
        public float Yaw;
        public float Scale;
        public float PadRadius;

        public VillagePlacement(string artId, float x, float z, float yaw, float scale, float padRadius = 0f)
        {
            ArtId = artId;
            X = x;
            Z = z;
            Yaw = yaw;
            Scale = scale;
            PadRadius = padRadius;
        }

        /// <summary>지형 위의 월드 위치.</summary>
        public Vector3 World
        {
            get { return new Vector3(X, VillageTerrain.HeightAt(X, Z), Z); }
        }
    }

    /// <summary>
    /// 마을 배치 데이터 (docs/specs/_archive/village-terrain.md §4.3). 전부 [임시]. 카메라는 +z를 보고, 건물의 문은 요 180도에서 카메라를 본다.
    /// 레벨 0인 게임 건물은 VillageView가 모델 대신 빈 터(village.plot)를 보인다(docs/specs/_archive/village-economy.md §4.5). 배경 좌표는 참고 자료에서 옮겼다.
    /// </summary>
    public static class VillageLayout
    {
        /// <summary>게임 건물과 자원 더미의 배율.</summary>
        private const float GameScale = 2.4f;

        private const float GamePad = 3f;
        private const float BuildingPad = 2.5f;
        private const float CastlePad = 6f;
        private const float HillPad = 3.5f;
        private const float PropScale = 1.6f;

        /// <summary>코드가 만드는 것: 게임 건물과 자원 더미(나중에 레벨에 따라 바뀐다).</summary>
        public static readonly IReadOnlyList<VillagePlacement> Game = new[]
        {
            // 게임 건물
            new VillagePlacement(ArtManifest.VillageLumberYard, -7f, 5f, 165f, GameScale, GamePad),
            new VillagePlacement(ArtManifest.VillageQuarry, 7f, 5f, 195f, GameScale, GamePad),
            new VillagePlacement(ArtManifest.VillageHome, 0f, 9f, 180f, GameScale, GamePad),
            new VillagePlacement(ArtManifest.VillageStockWood, -6f, 1.5f, 20f, GameScale),
            new VillagePlacement(ArtManifest.VillageStockStone, 5.5f, 1.2f, -15f, GameScale),
        };

        /// <summary>배경 장식. 배경 프리팹을 처음 만들 때의 값이다(그 뒤에는 프리팹이 기준).</summary>
        public static readonly IReadOnlyList<VillagePlacement> Background = new[]
        {
            // 배경 건물
            new VillagePlacement(ArtManifest.BgCastle, 0f, 30.1f, 178f, 2.7f, CastlePad),
            new VillagePlacement(ArtManifest.BgMarket, 0.1f, 18.4f, 175f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgTavern, -5.1f, 19.2f, 183f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgHomeA, -9.8f, 18f, 163f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgChurch, -14.5f, 21.2f, 196f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgBlacksmith, 5.2f, 19.1f, 177f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgHomeB, 9.4f, 18.1f, 198f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgWindmill, 14.9f, 22f, 164f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgWell, 2.6f, 15.8f, 177f, 1.44f),
            new VillagePlacement(ArtManifest.BgTower, -12.2f, 10.9f, 145f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgArcheryRange, -13.8f, 3.8f, 117f, 1.8f, BuildingPad),
            new VillagePlacement(ArtManifest.BgBarracks, 13.4f, 4.8f, 237f, 1.8f, BuildingPad),

            // 언덕
            new VillagePlacement(ArtManifest.BgHillTreesA, -17.7f, 34.1f, 357f, 3f, HillPad),
            new VillagePlacement(ArtManifest.BgHillTreesB, -0.2f, 41.8f, 1f, 3.5f, HillPad),
            new VillagePlacement(ArtManifest.BgHillTreesC, 17.8f, 34.8f, 358f, 3f, HillPad),
            new VillagePlacement(ArtManifest.BgHillA, -26.1f, 26.2f, 28f, 3f, HillPad),
            new VillagePlacement(ArtManifest.BgHillB, 26f, 26.8f, 335f, 3f, HillPad),

            // 나무
            new VillagePlacement(ArtManifest.BgTree1A, -8.2f, 13.7f, 358f, 0.8f),
            new VillagePlacement(ArtManifest.BgTree2A, 8.2f, 14.7f, 37f, 0.8f),
            new VillagePlacement(ArtManifest.BgTree1B, -17.3f, 8.8f, 76f, 0.9f),
            new VillagePlacement(ArtManifest.BgTree2B, 16.8f, 10.2f, 115f, 0.9f),
            new VillagePlacement(ArtManifest.BgTree3A, -11.2f, 25.2f, 11f, 1f),
            new VillagePlacement(ArtManifest.BgTree4A, 11.1f, 25.2f, 203f, 1f),
            new VillagePlacement(ArtManifest.BgTree1C, -20.9f, 14.9f, 63f, 1f),
            new VillagePlacement(ArtManifest.BgTree2C, 21.1f, 16.1f, 303f, 1f),

            // 소품
            new VillagePlacement(ArtManifest.BgBarrel, -8f, 0.9f, 0f, PropScale),
            new VillagePlacement(ArtManifest.BgCrateBig, -8.8f, 2.7f, 16f, PropScale),
            new VillagePlacement(ArtManifest.BgSack, -7.2f, 3.1f, 41f, PropScale),
            new VillagePlacement(ArtManifest.BgTent, -10.8f, -1.3f, 56f, PropScale),
            new VillagePlacement(ArtManifest.BgWheelbarrow, 8.7f, 1.5f, 326f, PropScale),
            new VillagePlacement(ArtManifest.BgCrateLong, 9.3f, 3.3f, 81f, PropScale),
            new VillagePlacement(ArtManifest.BgWeaponRack, 9.8f, -0.6f, 299f, PropScale),
            new VillagePlacement(ArtManifest.BgFlag, 7.7f, 5f, 359f, PropScale),
        };

        /// <summary>지형을 뺀 모든 것(게임 오브젝트 + 배경 장식).</summary>
        public static readonly IReadOnlyList<VillagePlacement> Objects = Game.Concat(Background).ToArray();
    }
}
