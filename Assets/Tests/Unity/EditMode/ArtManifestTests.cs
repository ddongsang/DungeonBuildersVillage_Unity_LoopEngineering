using System;
using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m4-unity-view.md §5 조건 9: ArtManifest는 EntityType 값과 타일 문자를 빠짐없이 덮는다.</summary>
    public class ArtManifestTests
    {
        [Test]
        public void EveryKnownEntityType_HasAnId_WithASpec()
        {
            foreach (EntityType t in Enum.GetValues(typeof(EntityType)))
            {
                string id = ArtManifest.IdForEntity(t);
                if (t == EntityType.Unknown)
                {
                    Assert.IsNull(id);
                    continue;
                }

                Assert.IsNotNull(id, "no art id for " + t);
                PlaceholderSpec spec;
                Assert.IsTrue(ArtManifest.TryGet(id, out spec), "no spec for " + id);
            }
        }

        [Test]
        public void EveryTileChar_HasAnId_WithASpec()
        {
            foreach (char c in new[] { TileLegend.Floor, TileLegend.Wall, TileLegend.Pit })
            {
                Assert.IsTrue(TileLegend.IsKnown(c));
                string id = ArtManifest.IdForTile(c);
                Assert.IsNotNull(id, "no art id for tile " + c);
                PlaceholderSpec spec;
                Assert.IsTrue(ArtManifest.TryGet(id, out spec), "no spec for " + id);
            }

            Assert.IsNull(ArtManifest.IdForTile('?'));
        }

        [Test]
        public void RequiredIds_Exist()
        {
            foreach (string id in new[]
            {
                "tile.floor", "tile.wall", "tile.pit", "entity.key_small", "entity.key_boss", "entity.door_locked",
                "entity.switch", "entity.door_switch", "entity.push_block", "entity.bomb_wall", "entity.item_bomb",
                "entity.hook_point", "entity.block_reset", "entity.enemy_basic", "entity.boss", "marker.goal", "marker.start", "player",
                "marker.link", "marker.link_oneway", "marker.cursor", "marker.pending"
            })
            {
                PlaceholderSpec spec;
                Assert.IsTrue(ArtManifest.TryGet(id, out spec), "missing " + id);
            }
        }

        [Test]
        public void EverySpec_IsUsable()
        {
            foreach (string id in ArtManifest.AllIds)
            {
                PlaceholderSpec spec;
                Assert.IsTrue(ArtManifest.TryGet(id, out spec));
                Assert.Greater(spec.Scale.x, 0f, id);
                Assert.Greater(spec.Scale.y, 0f, id);
                Assert.Greater(spec.Scale.z, 0f, id);
                Assert.AreEqual(1f, spec.Color.a, 0.0001f, id);
            }

            PlaceholderSpec none;
            Assert.IsFalse(ArtManifest.TryGet("nope", out none));
        }
    }
}
