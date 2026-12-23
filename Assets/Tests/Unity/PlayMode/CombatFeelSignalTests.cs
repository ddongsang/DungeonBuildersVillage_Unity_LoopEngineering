using System.Collections;
using DBV.Core.Dungeon.Combat;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §4.1: 예고의 몸 신호와 바닥 표시 토글.</summary>
    public partial class CombatFeelTests
    {
        private static Color BodyColor(GameObject go)
        {
            var block = new MaterialPropertyBlock();
            go.GetComponentInChildren<Renderer>(true).GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        [UnityTest]
        public IEnumerator BodySignal_TintsTheBodyWhileTelegraphing_AndRestoresAfter()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Pump(0.001f);
            GameObject go = b.Room.EntityObject("e1");
            Renderer renderer = go.GetComponentInChildren<Renderer>(true);
            var before = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(before);
            Color baseColor = BodyColor(go);

            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, 20);
            Assert.AreEqual(1, b.Feel.BodySignalCount);
            bool tinted = false;
            for (int i = 0; i < 20 && !tinted; i++)
            {
                b.Pump(0.02f);
                tinted = BodyColor(go) != baseColor;
            }

            Assert.IsTrue(tinted, "the body pulses red during the telegraph");

            Pose(b, "e1", EnemyState.Stagger, EnemyAttack.None, 10);
            b.Pump(0.02f);
            Assert.AreEqual(0, b.Feel.BodySignalCount);
            var after = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(after);
            Assert.AreEqual(before.isEmpty, after.isEmpty);
            Assert.AreEqual(baseColor, BodyColor(go));
        }

        [UnityTest]
        public IEnumerator BodySignal_AndFlash_ShareOneRestore()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Pump(0.001f);
            GameObject go = b.Room.EntityObject("e1");
            Color baseColor = BodyColor(go);
            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, 20);
            Emit(b, CombatEventType.EnemyHit, "e1"); // 예고 중에 맞아 예고가 끊기는 순서를 흉내 낸다
            Pose(b, "e1", EnemyState.Stagger, EnemyAttack.None, 10);
            b.Pump(FeelTuning.FlashSeconds + 0.05f);
            Assert.AreEqual(0, b.Feel.FlashCount + b.Feel.BodySignalCount);
            Assert.AreEqual(baseColor, BodyColor(go), "the original color came back, not the tinted one");
        }

        [UnityTest]
        public IEnumerator FloorMarker_FollowsTheToggles()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, 10);
            Assert.AreEqual(0, b.CombatFx.TelegraphCount, "no floor marker for a monster slash by default");
            b.FeelToggles.InvokeMarker(FeelMarker.NormalSlash);
            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, 10);
            Assert.AreEqual(1, b.CombatFx.TelegraphCount);

            Pose(b, "b1", EnemyState.Telegraph, EnemyAttack.Slash, 10);
            Assert.AreEqual(1, b.CombatFx.TelegraphCount, "the boss slash has none (only the monster's)");
            Pose(b, "b1", EnemyState.Telegraph, EnemyAttack.Slam, 10);
            Assert.AreEqual(2, b.CombatFx.TelegraphCount, "the boss slam is drawn");
        }
    }
}
