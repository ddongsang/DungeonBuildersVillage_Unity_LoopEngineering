using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>
    /// docs/specs/_archive/m6-7-knockback-slide.md §4.2, §5의 3~4: 슬라이드가 링크, 방 전환, 사망, 축과 대각선, 벽과 만나는 경우.
    /// 플레이어를 직접 때리는 시험 훅(HurtPlayerForTest)으로 방향과 시작 위치를 정해 결정적으로 본다.
    /// </summary>
    public partial class CombatTests
    {
        // r1(7x5): 링크 r1(1,3) <-> r2(1,1). 적 e1은 r1의 (1,1)에 있고 플레이어는 (1,2)에서 시작한다.
        private const string TwoRoomsWithAnEnemy = @"{
  ""schemaVersion"": 1, ""id"": ""d-2r"", ""name"": ""two rooms"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [
    { ""id"": ""r1"", ""size"": { ""w"": 7, ""h"": 5 }, ""tiles"": [ ""#######"", ""#.....#"", ""#.....#"", ""#.....#"", ""#######"" ],
      ""entities"": [ { ""id"": ""e1"", ""type"": ""enemy_basic"", ""pos"": [1, 1] } ] },
    { ""id"": ""r2"", ""size"": { ""w"": 5, ""h"": 5 }, ""tiles"": [ ""#####"", ""#...#"", ""#...#"", ""#...#"", ""#####"" ],
      ""entities"": [] } ],
  ""links"": [ { ""from"": { ""room"": ""r1"", ""pos"": [1, 3] }, ""to"": { ""room"": ""r2"", ""pos"": [1, 1] } } ],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 2] },
  ""goal"": { ""room"": ""r2"", ""pos"": [3, 3], ""type"": ""exit"" }
}";

        /// <summary>열린 방(9x5)에서 플레이어(px,py)를 적(ex,ey)이 지금 자리에서 때린 직후. 적의 위치가 미끄러지는 방향을 정한다.</summary>
        private static Rig HurtFrom(int px, int py, int ex, int ey)
        {
            Rig r = Make(Build(Open, px, py, 7, 1, "exit", E("e1", "enemy_basic", ex, ey)), 1, Table());
            r.C.HurtPlayerForTest("e1", 1);
            Assert.IsTrue(r.C.KnockedBack, "the hit starts a slide");
            return r;
        }

        /// <summary>입력 없이 미끄러짐이 끝날 때까지 돌리고 움직인 거리(x, y)를 돌려준다.</summary>
        private static int[] SlideFreely(Rig r)
        {
            int x = r.M.X, y = r.M.Y, guard = 0;
            while (r.C.KnockedBack && guard++ < 200)
            {
                r.Tick(0, 0);
            }

            return new[] { r.M.X - x, r.M.Y - y };
        }

        /// <summary>미끄러지는 동안 계속 (inX, inY)를 누른다. 매 틱 슬라이드 방향 순이동이 0 이상인지 확인하고 움직인 거리를 돌려준다.</summary>
        private static int[] SlideHolding(Rig r, int inX, int inY, int dirX, int dirY)
        {
            int x = r.M.X, y = r.M.Y, guard = 0;
            while (r.C.KnockedBack && guard++ < 200)
            {
                int bx = r.M.X, by = r.M.Y;
                r.Tick(inX, inY);
                if (dirX != 0)
                {
                    Assert.GreaterOrEqual(dirX * (r.M.X - bx), 0, "never pulled back along x");
                }

                if (dirY != 0)
                {
                    Assert.GreaterOrEqual(dirY * (r.M.Y - by), 0, "never pulled back along y");
                }
            }

            return new[] { r.M.X - x, r.M.Y - y };
        }

        [Test]
        public void Slide_ALinkTeleportEndsTheSlideAndAddsNoShove()
        {
            Rig r = Make(Load(TwoRoomsWithAnEnemy), 1, Table());
            r.C.Find("e1").Slide.Stop();
            // 링크 칸 (1,3) 바로 앞(중심 y 2980)까지 걸어 간다. 적은 가만히 두고 시험 훅으로 남쪽으로 밀리게 한다.
            for (int i = 0; i < 6; i++)
            {
                r.Tick(0, 1);
            }

            Assert.AreEqual("r1", r.S.RoomId);
            Assert.AreEqual(PlayTuning.CenterOf(2) + 6 * PlayTuning.PlayerSpeed, r.M.Y);
            r.C.HurtPlayerForTest("e1", 1); // 적이 북쪽에 있으므로 남쪽(링크 쪽)으로 미끄러진다
            Assert.IsTrue(r.C.KnockedBack);

            r.Tick(0, 1); // 미끄러지는 중 접지력만큼 아래로 걸어 링크 칸에 들어간다
            Assert.AreEqual("r2", r.S.RoomId, "the link carried the player over");
            Assert.AreEqual(PlayTuning.CenterOf(1), r.M.X, "placed at the arrival cell center");
            Assert.AreEqual(PlayTuning.CenterOf(1), r.M.Y, "no extra shove after the teleport");
            Assert.IsFalse(r.C.KnockedBack, "the slide ended with the teleport");

            // 새 방에서 전투가 계속 문제없이 돌고(불변식은 매 틱 확인된다) 입력은 다시 100%다.
            int y = r.M.Y;
            r.Tick(0, 1);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed, r.M.Y);
            r.Run(30);
        }

        [Test]
        public void Slide_ALethalHitLeavesNoSlideBehindEvenAfterTheRestart()
        {
            Rig r = HurtFrom(4, 2, 3, 2);
            SlideFreely(r);
            r.Run(CombatTuning.InvulnerableTicks + 1);
            r.C.HurtPlayerForTest("e1", r.C.PlayerHp);
            Assert.IsTrue(r.C.PlayerDead);
            Assert.IsFalse(r.C.KnockedBack, "dying stops the slide");
            int x = r.M.X;
            r.Run(3);
            Assert.AreEqual(x, r.M.X, "the dead player does not drift");
            int guard = 0;
            while (r.C.PlayerDead && guard++ < CombatTuning.DeathTicks + 20)
            {
                r.Tick(0, 0);
            }

            Assert.IsFalse(r.C.PlayerDead, "restarted");
            Assert.IsFalse(r.C.KnockedBack, "no slide survives the restart");
            Assert.AreEqual(CombatTuning.PlayerHp, r.C.PlayerHp);
        }

        [Test]
        public void Slide_ReverseInputAlongYPushesLessAndNeverPullsBack()
        {
            // 적이 북쪽(4,1)에서 때리면 남쪽으로 미끄러진다. 반대(북쪽, -y)로 계속 누른다.
            int[] free = SlideFreely(HurtFrom(4, 2, 4, 1));
            Assert.Greater(free[1], 0);
            Assert.AreEqual(0, free[0], "straight south");

            int[] held = SlideHolding(HurtFrom(4, 2, 4, 1), 0, -1, 0, 1);
            Assert.Greater(held[1], 0, "still pushed");
            Assert.Less(held[1], free[1], "pushed less than without input");
        }

        [Test]
        public void Slide_ReverseInputOnADiagonalPushesLessOnBothAxesAndNeverPullsBack()
        {
            // 적이 북서쪽(3,1)에서 때리면 남동쪽(+x,+y)으로 미끄러진다. 반대(-x,-y)로 계속 누른다.
            int[] free = SlideFreely(HurtFrom(4, 2, 3, 1));
            Assert.Greater(free[0], 0);
            Assert.Greater(free[1], 0, "a diagonal slide moves on both axes");

            int[] held = SlideHolding(HurtFrom(4, 2, 3, 1), -1, -1, 1, 1);
            Assert.Greater(held[0], 0);
            Assert.Greater(held[1], 0);
            Assert.Less(held[0], free[0]);
            Assert.Less(held[1], free[1]);
        }

        [Test]
        public void Slide_ReverseInputWithAWallBehindNeverPullsBack()
        {
            // 플레이어가 동쪽 벽 앞(7,2)에 서 있고 적이 서쪽(6,2)에서 때린다: 밀려도 벽에 막힌다. 서쪽으로 계속 눌러 본다.
            Rig r = HurtFrom(7, 2, 6, 2);
            int start = r.M.X;
            int guard = 0;
            while (r.C.KnockedBack && guard++ < 50)
            {
                int before = r.M.X;
                r.Tick(-1, 0);
                Assert.GreaterOrEqual(r.M.X, before, "not pulled toward the attacker");
            }

            Assert.IsFalse(r.C.KnockedBack, "the wall stops the slide");
            Assert.GreaterOrEqual(r.M.X, start);
        }

        [Test]
        public void Slide_SidewaysInputWhileSlidingMovesAtTheTractionShare()
        {
            Rig r = HurtFrom(4, 2, 3, 2); // 동쪽으로 미끄러진다
            int y = r.M.Y;
            r.Tick(0, 1);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed * 400 / 1000, r.M.Y, "only the traction share of the walk");
            r.Tick(0, -1);
            Assert.AreEqual(y, r.M.Y, "and back by the same share");
        }
    }
}
