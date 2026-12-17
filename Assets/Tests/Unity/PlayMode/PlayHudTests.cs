using System.Collections;
using DBV.Core.Dungeon.Combat;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/combat-and-look.md §4.6: 플레이 HUD가 uGUI로 체력 막대, 열쇠/이동, 조작 안내, 클리어/사망 화면을 보인다.</summary>
    public class PlayHudTests
    {
        private const string Room = "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                                    "{\"id\":\"r1\",\"size\":{\"w\":9,\"h\":5},\"tiles\":[\"#########\",\"#.......#\",\"#.......#\",\"#.......#\",\"#########\"]," +
                                    "\"entities\":[{\"id\":\"e1\",\"type\":\"enemy_basic\",\"pos\":[3,2]}]}]," +
                                    "\"links\":[],\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r1\",\"pos\":[7,3],\"type\":\"exit\"}}";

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
            _root = new GameObject("TestHud");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            Assert.IsTrue(b.Initialize(Room, null));
            return b;
        }

        [UnityTest]
        public IEnumerator Hud_ShowsHpKeysAndControls_WithoutOnGui()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Assert.IsNotNull(b.Hud);
            Assert.AreEqual(1f, b.Hud.HpFill, 1e-4f);
            Assert.AreEqual(UiText.Format("play.hud.hp", 6, 6), b.Hud.HpText);
            StringAssert.Contains(UiText.Format("play.hud.keys", 0), b.Hud.StatusText);
            Assert.AreEqual(UiText.Get("play.hud.controls"), b.Hud.ControlsText);
            Assert.IsFalse(b.Hud.OverlayVisible);
            Assert.IsFalse(b.Hud.PromptVisible);

            b.Combat.SetPlayerHpForTest(3);
            b.Tick(0, 0, true); // 휘두름 이벤트가 HUD를 다시 그린다
            Assert.AreEqual(0.5f, b.Hud.HpFill, 1e-4f, "the bar follows the health");
        }

        [UnityTest]
        public IEnumerator Hud_ShowsTheDeathScreen_ThenClearsIt()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Combat.SetPlayerHpForTest(1);
            for (int t = 0; t < 600 && !b.Combat.PlayerDead; t++)
            {
                b.Tick(0, 0, false);
            }

            Assert.IsTrue(b.Hud.OverlayVisible);
            Assert.AreEqual(UiText.Get("play.hud.dead"), b.Hud.OverlayText);
            for (int t = 0; t < CombatTuning.DeathTicks + 2 && b.Combat.PlayerDead; t++)
            {
                b.Tick(0, 0, false);
            }

            Assert.IsFalse(b.Hud.OverlayVisible, "gone after the restart");
            Assert.AreEqual(1f, b.Hud.HpFill, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsTheClearScreen()
        {
            PlayBootstrap b = Boot();
            b.Combat.DamageForTest("e1", CombatTuning.EnemyHp);
            yield return null;
            for (int t = 0; t < 400 && !b.ClearedShown; t++)
            {
                b.Tick(b.Session.X < 7 ? 1 : 0, b.Session.Y < 3 ? 1 : 0, false);
            }

            Assert.IsTrue(b.ClearedShown);
            Assert.IsTrue(b.Hud.OverlayVisible);
            Assert.AreEqual(UiText.Get("play.hud.cleared"), b.Hud.OverlayText);
        }
    }
}
