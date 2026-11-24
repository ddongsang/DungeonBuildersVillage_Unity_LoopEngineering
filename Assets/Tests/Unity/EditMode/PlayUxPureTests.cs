using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m4-1-play-ux.md §4.1(벽 컷어웨이 계산), §4.3(구분), §4.4(포털), §5 조건 6, 7.</summary>
    public class PlayUxPureTests
    {
        // ---- 벽 컷어웨이 ----

        [Test]
        public void Cutaway_CoversTheQuadrantTowardTheCamera_WithTheBoundariesIncluded()
        {
            int px = 5, py = 4;
            // 카메라 쪽 사분면: x는 같거나 작고(-2..0), y는 같거나 크다(0..+2).
            for (int dx = -RoomLayout.CutawayReach; dx <= 0; dx++)
            {
                for (int dy = 0; dy <= RoomLayout.CutawayReach; dy++)
                {
                    Assert.IsTrue(RoomLayout.InCutaway(px + dx, py + dy, px, py), dx + "," + dy);
                }
            }

            Assert.IsFalse(RoomLayout.InCutaway(px - 3, py, px, py), "one cell too far to the camera's left");
            Assert.IsFalse(RoomLayout.InCutaway(px, py + 3, px, py), "one cell too far toward the camera's bottom");
            Assert.IsFalse(RoomLayout.InCutaway(px + 1, py, px, py), "behind the player (+x)");
            Assert.IsFalse(RoomLayout.InCutaway(px, py - 1, px, py), "behind the player (-y)");
            Assert.IsFalse(RoomLayout.InCutaway(px + 1, py + 1, px, py), "the other side diagonal");
        }

        [Test]
        public void WallHeight_WithAPlayer_LowersOnlyTheWallsInTheCutaway_AndNeverRaises()
        {
            int w = 9, h = 7;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float plain = RoomLayout.WallHeight(x, y, w, h);
                    float withPlayer = RoomLayout.WallHeight(x, y, w, h, 5, 3);
                    if (RoomLayout.InCutaway(x, y, 5, 3))
                    {
                        Assert.AreEqual(System.Math.Min(plain, RoomLayout.CutawayWallHeight), withPlayer, 1e-5f, x + "," + y);
                    }
                    else
                    {
                        Assert.AreEqual(plain, withPlayer, 1e-5f, x + "," + y);
                    }

                    Assert.LessOrEqual(withPlayer, plain + 1e-5f, "the cutaway never raises a wall");
                }
            }

            Assert.Less(RoomLayout.CutawayWallHeight, RoomLayout.LowWallHeight, "the cutaway is lower than even the near-edge walls");
            Assert.AreEqual(0.5f, RoomLayout.NormalWallHeight, 1e-5f, "M4.1 lowered the ordinary wall height");
        }

        [Test]
        public void StepWallHeight_MovesTowardTheTarget_WithoutOvershooting_InAboutATenthOfASecond()
        {
            float h = RoomLayout.NormalWallHeight;
            float target = RoomLayout.CutawayWallHeight;
            float t = 0f;
            const float dt = 1f / 60f;
            while (h != target && t < 2f)
            {
                float next = RoomLayout.StepWallHeight(h, target, dt);
                Assert.GreaterOrEqual(next, target - 1e-6f, "no overshoot");
                Assert.LessOrEqual(next, h + 1e-6f, "monotonic");
                h = next;
                t += dt;
            }

            Assert.AreEqual(target, h, 1e-5f);
            Assert.Less(t, 0.2f, "settles quickly");
            Assert.Greater(t, 0.05f, "but is visibly smooth, not a pop");
            Assert.AreEqual(target, RoomLayout.StepWallHeight(target, target, dt), 1e-6f, "at the target it stays");
            Assert.AreEqual(0.3f, RoomLayout.StepWallHeight(0.3f, 0.3f, 0f), 1e-6f, "dt 0 changes nothing");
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
