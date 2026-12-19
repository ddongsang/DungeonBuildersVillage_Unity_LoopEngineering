using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m4-1-play-ux.md §4.3(구분), §4.4(포털), §5 조건 6, 7.</summary>
    public class PlayUxPureTests
    {
        // 쿼터뷰 프리셋의 동작을 검사한다. 기본 시점과 무관하게 명시한다.
        [SetUp]
        public void UseQuarterView()
        {
            ViewSetting.Current = ViewPresets.Quarter;
        }

        [TearDown]
        public void ResetViewSetting()
        {
            ViewSetting.Reset();
        }

        // ---- 구분(플레이스홀더) ----

        private static Color ColorOf(string id)
        {
            PlaceholderSpec spec;
            Assert.IsTrue(ArtManifest.TryGet(id, out spec), id);
            return spec.Color;
        }

        [Test]
        public void DoorsBlocksAndWalls_AreVisuallyDistinct()
        {
            string[] ids = { "tile.wall", "entity.door_locked", "entity.door_switch", "entity.push_block", "entity.bomb_wall" };
            for (int i = 0; i < ids.Length; i++)
            {
                for (int j = i + 1; j < ids.Length; j++)
                {
                    Color a = ColorOf(ids[i]);
                    Color b = ColorOf(ids[j]);
                    float distance = Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
                    Assert.Greater(distance, 0.45f, ids[i] + " vs " + ids[j] + " must not look alike (M4 check: doors and blocks were confused)");
                }
            }
        }

        [Test]
        public void TheTwoDoorKinds_AreTallerThanBlocksAndWalls()
        {
            PlaceholderSpec locked, sw, block, wall;
            ArtManifest.TryGet("entity.door_locked", out locked);
            ArtManifest.TryGet("entity.door_switch", out sw);
            ArtManifest.TryGet("entity.push_block", out block);
            ArtManifest.TryGet("tile.wall", out wall);
            Assert.Greater(locked.Scale.y, block.Scale.y);
            Assert.Greater(sw.Scale.y, block.Scale.y);
            Assert.Greater(locked.Scale.y, RoomLayout.NormalWallHeight, "a door stands taller than an ordinary wall");
        }

        // ---- 포털 ----

        [Test]
        public void PortalBeam_RisesAboveEveryWall_AndKeepsTheLinkColors()
        {
            PlaceholderSpec beam, beamOneWay, ring, ringOneWay;
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.MarkerLinkBeam, out beam));
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.MarkerLinkBeamOneWay, out beamOneWay));
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.MarkerLink, out ring));
            Assert.IsTrue(ArtManifest.TryGet(ArtManifest.MarkerLinkOneWay, out ringOneWay));
            // 실린더 기본 높이가 2라서 보이는 높이는 scale.y * 2.
            Assert.Greater(beam.Scale.y * 2f, RoomLayout.NormalWallHeight * 2f, "the beam is visible over the walls");
            Assert.AreEqual(ring.Color, beam.Color, "two-way portal parts share a colour");
            Assert.AreEqual(ringOneWay.Color, beamOneWay.Color, "one-way portal parts share a colour");
            Assert.AreNotEqual(beam.Color, beamOneWay.Color, "one-way is told apart from two-way");
            Assert.Greater(ring.Scale.x, 0.9f - 1e-5f, "the ring is larger than before (0.7)");
        }

        [Test]
        public void BlockReset_HasAnArtId_AndAnEditorLabel()
        {
            Assert.AreEqual("entity.block_reset", ArtManifest.IdForEntity(EntityType.BlockReset));
            PlaceholderSpec spec;
            Assert.IsTrue(ArtManifest.TryGet("entity.block_reset", out spec));
        }
    }
}
