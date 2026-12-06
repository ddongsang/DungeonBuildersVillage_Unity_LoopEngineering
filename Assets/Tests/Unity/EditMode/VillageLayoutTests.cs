using System.Collections.Generic;
using System.Linq;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/village-terrain.md §6 불변식 1~5, 9, 10.</summary>
    public class VillageLayoutTests
    {
        /// <summary>그려지는 타일 수 상한 [임시] (§7).</summary>
        private const int MaxTiles = 2000;

        private static readonly string[] GameBuildings =
        {
            ArtManifest.VillageLumberYard, ArtManifest.VillageQuarry, ArtManifest.VillageHome,
        };

        private static IEnumerable<Vector2Int> CellsWithin(VillagePlacement p)
        {
            return VillageTerrain.Cells().Where(c =>
            {
                Vector3 center = VillageTerrain.Center(c);
                return new Vector2(center.x - p.X, center.z - p.Z).magnitude <= p.PadRadius;
            });
        }

        [Test]
        public void EveryPlacement_UsesAKnownArtId_AndStandsOnTheGround()
        {
            PlaceholderSpec spec;
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.VillageGround, out spec));
            var ground = new HashSet<Vector2Int>(VillageTerrain.Cells());
            foreach (VillagePlacement p in VillageLayout.Objects)
            {
                Assert.IsTrue(ArtManifest.TryGet(p.ArtId, out spec), p.ArtId);
                Assert.IsTrue(ground.Contains(VillageTerrain.NearestCell(p.X, p.Z)), p.ArtId);
                Assert.Greater(p.Scale, 0f, p.ArtId);
            }
        }

        [Test]
        public void Ground_HasUniqueCells_AndHeightsAreHalfSteps()
        {
            List<Vector2Int> cells = VillageTerrain.Cells().ToList();
            Assert.AreEqual(cells.Count, cells.Distinct().Count());
            foreach (Vector2Int cell in cells)
            {
                float h = VillageTerrain.Height(cell);
                Assert.GreaterOrEqual(h, 0f);
                Assert.AreEqual(Mathf.Round(h * 2f), h * 2f, 0.0001f);
            }

            Assert.Greater(cells.Max(c => VillageTerrain.Height(c)), 0f);
        }

        [Test]
        public void NearestCell_OfACenter_IsThatCell()
        {
            foreach (Vector2Int cell in VillageTerrain.Cells())
            {
                Vector3 c = VillageTerrain.Center(cell);
                Assert.AreEqual(cell, VillageTerrain.NearestCell(c.x + 0.4f, c.z - 0.4f));
            }
        }

        [Test]
        public void GameBuildings_AreOneEach_OnLevelGroundAtZero()
        {
            foreach (string id in GameBuildings)
            {
                VillagePlacement p = VillageLayout.Objects.Single(o => o.ArtId == id);
                Assert.Greater(p.PadRadius, 0f, id);
                foreach (Vector2Int cell in CellsWithin(p))
                {
                    Assert.AreEqual(0f, VillageTerrain.Height(cell), id);
                }
            }
        }

        [Test]
        public void EveryPad_IsFlat_AtTheObjectHeight()
        {
            foreach (VillagePlacement p in VillageLayout.Objects)
            {
                foreach (Vector2Int cell in CellsWithin(p))
                {
                    Assert.AreEqual(p.World.y, VillageTerrain.Height(cell), p.ArtId + " " + cell);
                }
            }
        }

        [Test]
        public void Backdrop_HasTheTilesAndTheDecor_ButNoGameObjects()
        {
            var root = new GameObject("backdrop test");
            try
            {
                var ids = new List<string>();
                int count = VillageBackdrop.Build(root.transform, (id, name, parent, basePos) =>
                {
                    ids.Add(id);
                    var go = new GameObject(name);
                    go.transform.SetParent(parent, false);
                    return go;
                });

                int expected = VillageTerrain.Cells().Sum(c => VillageTerrain.Layers(c).Count()) + VillageLayout.Background.Count;
                Assert.AreEqual(expected, count);
                Assert.AreEqual(expected, ids.Count);
                foreach (VillagePlacement p in VillageLayout.Game)
                {
                    Assert.That(ids, Has.None.EqualTo(p.ArtId));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void SavedCatalog_HasTheBackdropPrefab()
        {
            var catalog = Resources.Load<ArtCatalog>("ArtCatalog");
            Assert.IsNotNull(catalog);
            ArtCatalog.Entry entry;
            Assert.IsTrue(catalog.TryGet(ArtManifest.VillageBackdropId, out entry));
            Assert.IsNotNull(entry.Prefab);
            Assert.Greater(entry.Prefab.GetComponentsInChildren<Renderer>(true).Length, 0);
        }

        [Test]
        public void Layers_LeaveNoGapDownToTheLowestNeighbor_AndStayUnderTheLimit()
        {
            int total = 0;
            foreach (Vector2Int cell in VillageTerrain.Cells())
            {
                List<float> layers = VillageTerrain.Layers(cell).ToList();
                total += layers.Count;
                Assert.AreEqual(VillageTerrain.Height(cell), layers[0]);
                for (int i = 1; i < layers.Count; i++)
                {
                    Assert.AreEqual(VillageTerrain.TileThickness, layers[i - 1] - layers[i], 0.0001f);
                }

                float lowest = VillageTerrain.Neighbors(cell).Min(n => VillageTerrain.Height(n));
                Assert.LessOrEqual(layers[layers.Count - 1] - VillageTerrain.TileThickness, lowest - VillageTerrain.RimDrop, cell.ToString());
            }

            Assert.LessOrEqual(total, MaxTiles);
        }
    }
}
