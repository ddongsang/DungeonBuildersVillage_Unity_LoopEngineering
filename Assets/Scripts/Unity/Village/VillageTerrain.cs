using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 마을 지형 (docs/specs/_archive/village-terrain.md §4.2). 좌표만으로 정해지는 순수 함수이고 무작위는 쓰지 않는다. 경계와 높이는 모두 [임시].
    /// 칸은 (col, row): x = HexWidth * col + (홀수 줄이면 1), z = RowDepth * row. 뾰족한 꼭짓점이 ±z 방향이다.
    /// </summary>
    public static class VillageTerrain
    {
        /// <summary>육각 타일의 폭(평평한 변 사이, 월드). hex_grass 측정값.</summary>
        public const float HexWidth = 2f;

        /// <summary>타일 두께(월드). hex_grass 측정값.</summary>
        public const float TileThickness = 1f;

        public const float RowDepth = 1.7320508f;

        /// <summary>타일 윗면 가장자리가 깎여 내려간 깊이(월드). hex_grass 측정값.</summary>
        public const float RimDrop = 0.05f;

        private const int FirstRow = -5;
        private const int LastRow = 26;
        private const float HalfWidth = 32f;

        private static Dictionary<Vector2Int, float> _heights;

        public static IEnumerable<Vector2Int> Cells()
        {
            for (int row = FirstRow; row <= LastRow; row++)
            {
                for (int col = -17; col <= 17; col++)
                {
                    var cell = new Vector2Int(col, row);
                    if (Mathf.Abs(Center(cell).x) <= HalfWidth)
                    {
                        yield return cell;
                    }
                }
            }
        }

        /// <summary>칸 중심(y = 0).</summary>
        public static Vector3 Center(Vector2Int cell)
        {
            return new Vector3(HexWidth * cell.x + (cell.y & 1), 0f, RowDepth * cell.y);
        }

        public static IEnumerable<Vector2Int> Neighbors(Vector2Int cell)
        {
            int shift = cell.y & 1;
            yield return new Vector2Int(cell.x - 1, cell.y);
            yield return new Vector2Int(cell.x + 1, cell.y);
            for (int dr = -1; dr <= 1; dr += 2)
            {
                yield return new Vector2Int(cell.x + shift - 1, cell.y + dr);
                yield return new Vector2Int(cell.x + shift, cell.y + dr);
            }
        }

        /// <summary>월드 (x, z)에 가장 가까운 칸(지면 밖이어도 격자 좌표를 돌려준다).</summary>
        public static Vector2Int NearestCell(float x, float z)
        {
            int low = Mathf.FloorToInt(z / RowDepth);
            Vector2Int best = default(Vector2Int);
            float bestDistance = float.MaxValue;
            for (int row = low; row <= low + 1; row++)
            {
                var cell = new Vector2Int(Mathf.RoundToInt((x - (row & 1)) / HexWidth), row);
                Vector3 c = Center(cell);
                float d = (c.x - x) * (c.x - x) + (c.z - z) * (c.z - z);
                if (d < bestDistance)
                {
                    best = cell;
                    bestDistance = d;
                }
            }

            return best;
        }

        /// <summary>칸 윗면의 높이. 지면 밖 칸은 0.</summary>
        public static float Height(Vector2Int cell)
        {
            if (_heights == null)
            {
                _heights = BuildHeights();
            }

            float h;
            return _heights.TryGetValue(cell, out h) ? h : 0f;
        }

        /// <summary>월드 (x, z)에 놓는 것의 바닥 높이.</summary>
        public static float HeightAt(float x, float z)
        {
            return Height(NearestCell(x, z));
        }

        /// <summary>칸에 그려야 하는 타일들의 윗면 높이(위부터). 가장 낮은 이웃까지 옆면이 비지 않을 만큼만 쌓는다.</summary>
        public static IEnumerable<float> Layers(Vector2Int cell)
        {
            float y = Height(cell);
            float lowest = y;
            foreach (Vector2Int n in Neighbors(cell))
            {
                lowest = Mathf.Min(lowest, Height(n));
            }

            yield return y;
            while (y - TileThickness > lowest - RimDrop)
            {
                y -= TileThickness;
                yield return y;
            }
        }

        private static float Steps(float x, float z)
        {
            float h = 0f;
            if (z > 15f) h = 0.5f;
            if (z > 23f) h = 1.5f;
            if (z > 33f) h = 2.5f;
            if (z > 40f) h = 3.5f;
            float side = Mathf.Abs(x);
            if (z > 0f)
            {
                if (side > 17f) h = Mathf.Max(h, 1f);
                if (side > 23f) h = Mathf.Max(h, 2f);
                if (side > 29f) h = Mathf.Max(h, 3f);
            }
            else if (side > 20f)
            {
                h = 0.5f;
            }

            return h;
        }

        // 건물과 언덕 아래(PadRadius 안)는 그 중심의 계단 높이로 평평하게 한다. 겹치면 먼저 나온 것을 따른다.
        private static Dictionary<Vector2Int, float> BuildHeights()
        {
            var result = new Dictionary<Vector2Int, float>();
            foreach (Vector2Int cell in Cells())
            {
                Vector3 c = Center(cell);
                float h = Steps(c.x, c.z);
                foreach (VillagePlacement p in VillageLayout.Objects)
                {
                    if (p.PadRadius > 0f && new Vector2(c.x - p.X, c.z - p.Z).magnitude <= p.PadRadius)
                    {
                        h = Steps(p.X, p.Z);
                        break;
                    }
                }

                result[cell] = h;
            }

            return result;
        }
    }
}
