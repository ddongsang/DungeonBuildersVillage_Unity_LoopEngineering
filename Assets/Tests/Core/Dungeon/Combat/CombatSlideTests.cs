using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>docs/specs/_archive/m6-7-knockback-slide.md §4.1~4.5: 마찰로 줄어드는 슬라이드, 접지력, 지형.</summary>
    public partial class CombatTests
    {
        /// <summary>미끄러지는 동안 틱마다 이동한 거리. frictions[i]는 i번째 틱의 마찰(‰), 모자라면 마지막 값을 쓴다.</summary>
        private static List<int> SlideSteps(AttackData a, int fx, int fy, params int[] frictions)
        {
            var s = new Slide();
            s.Start(a, fx, fy);
            var steps = new List<int>();
            for (int i = 0; s.Active && i < 5000; i++)
            {
                steps.Add(s.Step(frictions[Math.Min(i, frictions.Length - 1)]));
            }

            Assert.IsFalse(s.Active, "the slide ends");
            return steps;
        }

        [TestCase(500, 12)]
        [TestCase(480, 3)]
        [TestCase(500, 3)]
        [TestCase(1200, 20)]
        [TestCase(1, 1)]
        [TestCase(500, 7)]
        public void Slide_OnTheFloorTheTotalIsTheBaseDistance(int distance, int ticks)
        {
            List<int> steps = SlideSteps(new AttackData("t", distance, ticks), 1, 0, 1000);
            Assert.IsTrue(steps.All(v => v >= 0), "never negative");
            Assert.LessOrEqual(Math.Abs(distance - steps.Sum()), Math.Max(2, distance / 100), "total " + steps.Sum());
            Assert.GreaterOrEqual(steps[0], steps.Max() - 1, "starts at the fastest");
            Assert.LessOrEqual(steps.Count, ticks + 2, "ends about when the base time is up");
        }

        [Test]
        public void Slide_TheSpeedOnlyEverDrops()
        {
            var s = new Slide();
            s.Start(new AttackData("t", 500, 12), 1, 0);
            long last = s.SpeedMilli;
            while (s.Active)
            {
                s.Step(1000);
                Assert.Less(s.SpeedMilli, last);
                last = s.SpeedMilli;
            }
        }

        [Test]
        public void Slide_AMoreSlipperyGroundGoesFartherAndLongerSteps()
        {
            var a = new AttackData("t", 500, 12);
            int floor = SlideSteps(a, 1, 0, 1000).Sum();
            int ice = SlideSteps(a, 1, 0, 300).Sum();
            Assert.GreaterOrEqual(ice, floor * 3 * 9 / 10, "about D / 0.3");
            Assert.Greater(SlideSteps(a, 1, 0, 300).Count, SlideSteps(a, 1, 0, 1000).Count);
        }

        [Test]
        public void Slide_EnteringASlipperyGroundMidSlideExtendsIt()
        {
            var a = new AttackData("t", 500, 12);
            int floor = SlideSteps(a, 1, 0, 1000).Sum();
            int ice = SlideSteps(a, 1, 0, 300).Sum();
            int mixed = SlideSteps(a, 1, 0, 1000, 1000, 1000, 1000, 300).Sum();
            Assert.Greater(mixed, floor);
            Assert.Less(mixed, ice);
        }

        [Test]
        public void Slide_ZeroDistanceAndNoDirectionDoNothing()
        {
            var s = new Slide();
            s.Start(new AttackData("t", 0, 12), 1, 0);
            Assert.IsFalse(s.Active);
            s.Start(new AttackData("t", 500, 12), 0, 0);
            Assert.IsFalse(s.Active);
        }

        [Test]
        public void Slide_DiagonalSpreadsTheDistanceOverBothAxes()
        {
            List<int> straight = SlideSteps(new AttackData("t", 500, 12), 1, 0, 1000);
            List<int> diagonal = SlideSteps(new AttackData("t", 500, 12), 1, 1, 1000);
            // 한 축당 약 70.7%라서 대각선 길이가 D와 비슷하다.
            Assert.LessOrEqual(Math.Abs(diagonal.Sum() - straight.Sum() * 707 / 1000), 4);
        }

        // ---- 전투 안에서 ----

        [Test]
        public void Slide_ReverseInputPushesLessButNeverPullsBack()
        {
            Rig free = RunUntilHurt(Table());
            int freeStart = free.M.X;
            while (free.C.KnockedBack)
            {
                free.Tick(0, 0);
            }

            int freeDistance = free.M.X - freeStart;

            Rig held = RunUntilHurt(Table());
            int start = held.M.X;
            int safety = 0;
            while (held.C.KnockedBack && safety++ < 100)
            {
                int before = held.M.X;
                held.Tick(-1, 0); // 적 쪽(서쪽)으로 최대 입력
                Assert.GreaterOrEqual(held.M.X, before, "never pulled back toward the attacker");
            }

            int heldDistance = held.M.X - start;
            Assert.Greater(heldDistance, 0, "still pushed");
            Assert.Less(heldDistance, freeDistance, "pushed less than without input");
        }

        [Test]
        public void Slide_TheFirstTickAlwaysPushesEvenWhenHoldingBack()
        {
            Rig r = RunUntilHurt(Table());
            int x = r.M.X;
            r.Tick(-1, 0);
            Assert.Greater(r.M.X, x);
        }

        [Test]
        public void Slide_OnIceThePlayerSlidesFartherAndHasLessGrip()
        {
            Rig floor = RunUntilHurt(Table());
            int floorStart = floor.M.X;
            while (floor.C.KnockedBack)
            {
                floor.Tick(0, 0);
            }

            Rig ice = RunUntilHurt(Table());
            ice.C.TerrainOf = (room, cx, cy) => "ice";
            int iceStart = ice.M.X;
            int y = ice.M.Y;
            ice.Tick(0, 1); // 얼음에서는 입력이 150‰만 먹는다
            Assert.AreEqual(y + PlayTuning.PlayerSpeed * 150 / 1000, ice.M.Y);
            int guard = 0;
            while (ice.C.KnockedBack && guard++ < 200)
            {
                ice.Tick(0, 0);
            }

            Assert.Greater(ice.M.X - iceStart, (floor.M.X - floorStart) * 2, "farther on ice");
        }

        [Test]
        public void Slide_InputIsFullAgainWhenTheSlideEnds()
        {
            Rig r = RunUntilHurt(Table());
            int guard = 0;
            while (r.C.KnockedBack && guard++ < 200)
            {
                r.Tick(0, 0);
            }

            Assert.IsFalse(r.C.KnockedBack);
            int y = r.M.Y;
            r.Tick(0, 1);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed, r.M.Y);
        }

        [Test]
        public void Slide_TheTerrainIsReadEveryTickNotOnlyWhenHit()
        {
            Rig floor = RunUntilHurt(Table());
            int floorStart = floor.M.X;
            while (floor.C.KnockedBack)
            {
                floor.Tick(0, 0);
            }

            Rig mixed = RunUntilHurt(Table());
            int calls = 0;
            mixed.C.TerrainOf = (room, cx, cy) => ++calls <= 3 ? "floor" : "ice"; // 바닥에서 맞고 얼음으로 미끄러져 들어간다
            int mixedStart = mixed.M.X;
            int guard = 0;
            while (mixed.C.KnockedBack && guard++ < 200)
            {
                mixed.Tick(0, 0);
            }

            Assert.Greater(mixed.M.X - mixedStart, floor.M.X - floorStart);
            Assert.Greater(calls, 3);
        }

        [Test]
        public void Slide_StopsAtAWall()
        {
            // 플레이어가 동쪽 벽 앞(7,2)에 서 있고 적이 서쪽에서 때린다.
            Rig r = Make(Build(Open, 7, 2, 7, 1, "exit", E("e1", "enemy_basic", 6, 2)), 1, Table());
            bool hurt = false;
            for (int t = 0; t < 600 && !hurt; t++)
            {
                hurt = r.Tick(0, 0).Any(v => v.Type == CombatEventType.PlayerHurt);
            }

            Assert.IsTrue(hurt);
            int guard = 0;
            while (r.C.KnockedBack && guard++ < 50)
            {
                r.Tick(0, 0);
            }

            Assert.IsFalse(r.C.KnockedBack, "the wall stops the slide");
        }

        [Test]
        public void Slide_AMonsterSlidesTheSameWay()
        {
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", "enemy_basic", 4, 2)), 1, Table());
            CombatEnemy e = r.C.Find("e1");
            int x = e.X;
            r.C.DamageForTest("e1", 1);
            Assert.IsTrue(e.Slide.Active);
            int guard = 0;
            while (e.Slide.Active && guard++ < 100)
            {
                r.Tick(0, 0);
            }

            Assert.LessOrEqual(Math.Abs(500 - (e.X - x)), 5, "player_basic slides the monster its floor distance");
        }

        [Test]
        public void Slide_TheSwitchOffMeansNoSlide()
        {
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", "enemy_basic", 4, 2)), 1, Table());
            r.C.EnemyKnockback = false;
            r.C.DamageForTest("e1", 1);
            Assert.IsFalse(r.C.Find("e1").Slide.Active);
        }

        [Test]
        public void Slide_PlayerMotionScalesTheInputSpeed()
        {
            Rig r = Make(Build(Open, 4, 2, 7, 1, "exit"), 1, Table());
            int y = r.M.Y;
            r.M.Tick(0, 1, 500);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed / 2, r.M.Y);
            y = r.M.Y;
            r.M.Tick(0, 1, 1);
            Assert.AreEqual(y + 1, r.M.Y, "a tiny share still moves a little");
            y = r.M.Y;
            r.M.Tick(0, 1);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed, r.M.Y, "the plain overload is unchanged");
        }

        [Test]
        public void Slide_ADefaultTerrainLookupUsesTheDungeonTiles()
        {
            Rig r = Make(Build(Open, 4, 2, 7, 1, "exit"), 1, Table());
            Assert.AreEqual("floor", r.C.TerrainOf("r1", 4, 2));
            Assert.Throws<ArgumentException>(() => r.C.TerrainOf("r1", 0, 0)); // 벽
        }
    }
}
