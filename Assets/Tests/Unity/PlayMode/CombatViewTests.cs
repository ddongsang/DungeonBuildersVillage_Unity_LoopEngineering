using System.Collections;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/combat-and-look.md §4.2~§4.5, §5 조건 5: 전투 계층이 화면에 배선됐는가. AutoTick=false, 입력은 Tick(x, y, attack)로 직접 넣는다.
    /// </summary>
    public class CombatViewTests
    {
        // 9x5 방: 시작 (1,2), 기본 적 (3,2), 보스 (7,2)는 멀리(감지 밖), 목표 (7,1)은 보스 목표.
        private const string Arena = @"{
  ""schemaVersion"": 1, ""id"": ""arena"", ""name"": ""arena"", ""author"": { ""id"": ""u"", ""name"": ""u"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 12, ""h"": 5 },
    ""tiles"": [ ""############"", ""#..........#"", ""#..........#"", ""#..........#"", ""############"" ],
    ""entities"": [
      { ""id"": ""e1"", ""type"": ""enemy_basic"", ""pos"": [3, 2] },
      { ""id"": ""b1"", ""type"": ""boss"", ""pos"": [10, 2] }
    ] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 2] },
  ""goal"": { ""room"": ""r1"", ""pos"": [10, 1], ""type"": ""boss"" }
}";

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private PlayBootstrap Boot()
        {
            _root = new GameObject("TestCombat");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            Assert.IsTrue(b.Initialize(Arena, null));
            return b;
        }

        private static void Run(PlayBootstrap b, int ticks, int x = 0, int y = 0, bool attack = false)
        {
            for (int i = 0; i < ticks; i++)
            {
                b.Tick(x, y, attack);
            }

            b.Pump(0.02f);
        }

        [UnityTest]
        public IEnumerator EnemyObject_FollowsTheCombatPosition()
        {
            PlayBootstrap b = Boot();
            yield return null;
            GameObject go = b.Room.EntityObject("e1");
            Assert.IsNotNull(go);
            Vector3 spawn = go.transform.localPosition;
            Run(b, 20); // 기본 적은 감지 거리 안이라 다가온다
            CombatEnemy e = b.Combat.Find("e1");
            Assert.AreNotEqual(PlayTuning.CenterOf(3), e.X, "the enemy moved");
            Vector3 expected = PlayBootstrap.UnitsToWorld(e.X, e.Y);
            Vector3 now = go.transform.localPosition;
            Assert.AreEqual(expected.x + (spawn.x - 3f), now.x, 1e-3f);
            Assert.AreEqual(expected.z + (spawn.z + 2f), now.z, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Telegraph_ShowsARangeOnTheFloor()
        {
            PlayBootstrap b = Boot();
            yield return null;
            FeelSetting.SetMarker(FeelMarker.NormalSlash, true); // 일반 평타의 바닥 표시는 기본이 꺼짐(M6.7 사람 결정)
            bool seen = false;
            for (int t = 0; t < 200 && !seen; t++)
            {
                b.Tick(0, 0, false);
                b.Pump(0.02f);
                seen = b.Combat.Find("e1").State == EnemyState.Telegraph;
                if (seen)
                {
                    Assert.AreEqual(1, b.CombatFx.TelegraphCount, "the telegraph range is drawn");
                }
            }

            FeelSetting.Reset();
            Assert.IsTrue(seen);
        }

        [UnityTest]
        public IEnumerator KilledEnemy_DisappearsFromTheRoom_ButWalkingThroughItsSpawnDoesNot()
        {
            PlayBootstrap b = Boot();
            yield return null;
            GameObject go = b.Room.EntityObject("e1");
            b.Combat.DamageForTest("e1", 1);
            Run(b, 1);
            Assert.IsTrue(go.activeSelf, "alive with 2 HP");
            b.Combat.DamageForTest("e1", CombatTuning.EnemyHp);
            Run(b, 1);
            Assert.IsTrue(go.activeSelf, "the fall-down is shown first");
            Run(b, PlayBootstrap.EnemyFadeTicks);
            Assert.IsFalse(go.activeSelf, "the combat kill hides the enemy");
            Assert.IsTrue(b.View.Gone.Contains("e1"));
            RoomData room = b.Session.Dungeon.Rooms[0];
            Assert.AreEqual(RoomView.ExpectedObjectCount(b.Session.Dungeon, room, b.View), b.Room.ObjectCount);
        }

        [UnityTest]
        public IEnumerator PuzzleEnemyRemoval_IsIgnoredOnScreen()
        {
            PlayBootstrap b = Boot();
            yield return null;
            GameObject go = b.Room.EntityObject("e1");
            // 칸 규칙상 적 칸 (3,2)에 들어가면 적이 "처치"되지만 전투 계층의 적은 살아 있다(§4.3).
            // 몸 충돌이 있어 적이 출현 칸에 서 있으면 들어갈 수 없으므로, 시험 동안 적을 다른 자리에 붙잡아 둔다.
            CombatEnemy enemy = b.Combat.Find("e1");
            for (int t = 0; t < 300 && b.Session.X < 3; t++)
            {
                enemy.X = PlayTuning.CenterOf(8);
                enemy.Y = PlayTuning.CenterOf(1);
                b.Tick(1, 0, false);
            }

            Assert.IsTrue(b.Session.IsEntityGone("e1"), "the rule layer counts it as cleared");
            Assert.IsTrue(b.Combat.Find("e1").Alive);
            Assert.IsTrue(go.activeSelf, "the living enemy stays on screen");
            Assert.IsFalse(b.View.Gone.Contains("e1"));
        }

        [UnityTest]
        public IEnumerator BossToken_AppearsWhenTheBossFalls_AndGoesWhenSteppedOn()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Combat.DamageForTest("e1", CombatTuning.EnemyHp);
            b.Combat.DamageForTest("b1", CombatTuning.BossHp);
            Run(b, 1);
            Assert.AreEqual(1, b.CombatFx.TokenCount, "a token at the boss spawn");
            GameObject token = b.CombatFx.TokenObject("b1");
            Vector3 cell = RoomLayout.CellToWorld(10, 2);
            Assert.AreEqual(cell.x, token.transform.localPosition.x, 0.2f);
            for (int t = 0; t < 400 && b.Combat.Find("b1").TokenVisible; t++)
            {
                b.Tick(1, 0, false);
            }

            b.Pump(0.02f);
            Assert.IsFalse(b.Combat.Find("b1").TokenVisible);
            Assert.AreEqual(0, b.CombatFx.TokenCount);
        }

        [UnityTest]
        public IEnumerator Death_ShowsTheMessage_ThenRestartsTheDungeon()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Run(b, 10, 1, 0);
            b.Combat.SetPlayerHpForTest(1);
            for (int t = 0; t < 600 && !b.Combat.PlayerDead; t++)
            {
                b.Tick(0, 0, false);
            }

            Assert.IsTrue(b.Combat.PlayerDead);
            StringAssert.Contains(UiText.Get("play.hud.dead"), b.HudText);
            for (int t = 0; t < CombatTuning.DeathTicks + 2 && b.Combat.PlayerDead; t++)
            {
                b.Tick(0, 0, false);
            }

            Assert.IsFalse(b.Combat.PlayerDead);
            Assert.AreEqual(CombatTuning.PlayerHp, b.Combat.PlayerHp);
            Assert.AreEqual(0, b.Session.MoveCount);
            Assert.IsNull(b.ClearedProof);
            StringAssert.DoesNotContain(UiText.Get("play.hud.dead"), b.HudText);
            Assert.IsTrue(b.Room.EntityObject("e1").activeSelf);
        }

        [UnityTest]
        public IEnumerator Attack_HitsTheEnemyInFront_AndTheHudShowsHp()
        {
            PlayBootstrap b = Boot();
            yield return null;
            StringAssert.Contains(UiText.Format("play.hud.hp", CombatTuning.PlayerHp, CombatTuning.PlayerHp), b.HudText);
            int hits = 0;
            for (int t = 0; t < 300 && b.Combat.Find("e1").Alive && !b.Combat.PlayerDead; t++)
            {
                CombatEnemy e = b.Combat.Find("e1");
                int dx = System.Math.Sign(e.X - b.Motion.X);
                int dy = System.Math.Sign(e.Y - b.Motion.Y);
                int hpBefore = e.Hp;
                b.Tick(dx, dy, true);
                if (e.Hp < hpBefore)
                {
                    hits++;
                }
            }

            Assert.Greater(hits, 0, "swinging toward the enemy lands hits");
        }
    }
}
