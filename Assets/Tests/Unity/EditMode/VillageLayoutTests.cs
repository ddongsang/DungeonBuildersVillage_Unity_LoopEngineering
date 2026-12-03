using System.Collections.Generic;
using System.Linq;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/village-3d.md §6 불변식 1~3.</summary>
    public class VillageLayoutTests
    {
        [Test]
        public void EveryPlacement_UsesAKnownArtId()
        {
            PlaceholderSpec spec;
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.VillageGround, out spec));
            foreach (VillagePlacement p in VillageLayout.Objects)
            {
                Assert.IsTrue(ArtManifest.TryGet(p.ArtId, out spec), p.ArtId);
            }
        }

        [Test]
        public void Ground_Has19UniqueCells()
        {
            List<Vector2Int> cells = VillageLayout.GroundCells().ToList();
            Assert.AreEqual(19, cells.Count);
            Assert.AreEqual(19, cells.Distinct().Count());
        }

        [Test]
        public void Buildings_AreOneEach_OnDifferentCells_AndNothingIsOffTheGround()
        {
            var ground = new HashSet<Vector2Int>(VillageLayout.GroundCells());
            foreach (VillagePlacement p in VillageLayout.Objects)
            {
                Assert.IsTrue(ground.Contains(new Vector2Int(p.Q, p.R)), p.ArtId + " " + p.Q + "," + p.R);
            }

            VillagePlacement lumber = VillageLayout.Objects.Single(p => p.ArtId == ArtManifest.VillageLumberYard);
            VillagePlacement quarry = VillageLayout.Objects.Single(p => p.ArtId == ArtManifest.VillageQuarry);
            Assert.AreNotEqual(new Vector2Int(lumber.Q, lumber.R), new Vector2Int(quarry.Q, quarry.R));
        }
    }
}
