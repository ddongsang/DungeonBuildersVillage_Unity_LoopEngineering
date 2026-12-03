using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>마을에 놓는 것 하나: 아트 ID, 육각 좌표(axial q/r), 칸 중심에서의 오프셋(월드), 회전(도).</summary>
    public struct VillagePlacement
    {
        public string ArtId;
        public int Q;
        public int R;
        public Vector3 Offset;
        public float Yaw;

        public VillagePlacement(string artId, int q, int r, float offsetX = 0f, float offsetZ = 0f, float yaw = 0f)
        {
            ArtId = artId;
            Q = q;
            R = r;
            Offset = new Vector3(offsetX, 0f, offsetZ);
            Yaw = yaw;
        }

        public Vector3 World
        {
            get { return VillageLayout.HexToWorld(Q, R) + Offset; }
        }
    }

    /// <summary>
    /// 마을 배치 데이터 (docs/specs/_archive/village-3d.md §4.2). 전부 [임시]. 카메라 요가 45도라 화면 왼쪽은 월드 (-x, +z) 방향이다.
    /// 건물은 레벨과 무관하게 항상 지어진 모습이다(VillageModel은 아직 연결하지 않는다).
    /// </summary>
    public static class VillageLayout
    {
        /// <summary>지면 반지름(칸) [임시]. 2면 19칸.</summary>
        public const int GroundRadius = 2;

        /// <summary>육각 타일의 폭(평평한 변 사이, 월드). hex_grass 측정값. 뾰족한 꼭짓점이 ±z 방향.</summary>
        public const float HexWidth = 2f;

        private const float HalfSqrt3 = 0.8660254f;

        /// <summary>건물의 문이 마을 카메라를 보는 회전(도). KayKit 건물 3종 공통.</summary>
        private const float Front = 240f;

        public static Vector3 HexToWorld(int q, int r)
        {
            return new Vector3(HexWidth * (q + r * 0.5f), 0f, -HexWidth * HalfSqrt3 * r);
        }

        public static IEnumerable<Vector2Int> GroundCells()
        {
            for (int q = -GroundRadius; q <= GroundRadius; q++)
            {
                for (int r = -GroundRadius; r <= GroundRadius; r++)
                {
                    if (Mathf.Abs(q + r) <= GroundRadius)
                    {
                        yield return new Vector2Int(q, r);
                    }
                }
            }
        }

        /// <summary>지면을 뺀 건물과 꾸밈.</summary>
        public static readonly IReadOnlyList<VillagePlacement> Objects = new[]
        {
            new VillagePlacement(ArtManifest.VillageLumberYard, 0, -1, yaw: Front),
            new VillagePlacement(ArtManifest.VillageStockWood, 0, -1, 0.25f, -0.85f),
            new VillagePlacement(ArtManifest.VillageQuarry, 0, 1, yaw: Front),
            new VillagePlacement(ArtManifest.VillageStockStone, 0, 1, -0.05f, -1.2f),
            new VillagePlacement(ArtManifest.VillageHome, 1, -1, yaw: Front),
            new VillagePlacement(ArtManifest.VillageTree, -1, -1),
            new VillagePlacement(ArtManifest.VillageTree, 0, -2),
            new VillagePlacement(ArtManifest.VillageTree, -1, 0, -0.3f, 0.3f),
            new VillagePlacement(ArtManifest.VillageRock, 1, 1),
            new VillagePlacement(ArtManifest.VillageRock, -1, 2, 0.3f, 0.2f),
            new VillagePlacement(ArtManifest.VillageRock, 0, 2, -0.2f, -0.2f),
        };
    }
}
