using System.Collections;
using DBV.Core.Dungeon.Combat;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §6: 토글, 흔들림, 쇼크웨이브, 반짝임과 눌림, 히트 스톱, 정리.</summary>
    public partial class CombatFeelTests
    {
        private sealed class FakeInput : IPlayerInput
        {
            public int X;
            public int Y;
            public bool Attack;

            public void ReadMove(out int x, out int y)
            {
                x = X;
                y = Y;
            }

            public bool ConsumeRestart() { return false; }

            public bool ConsumeInteract() { return false; }

            public bool ConsumeAttack()
            {
                bool a = Attack;
                Attack = false;
                return a;
            }

            public void Enable() { }

            public void Disable() { }
        }

        [SetUp]
        public void ResetFeel()
        {
            FeelSetting.Reset();
        }

        private static void Emit(PlayBootstrap b, CombatEventType type, string id)
        {
            b.ApplyFeel(new[] { new CombatEvent { Type = type, EnemyId = id, Amount = 1 } });
        }

        private static void Hurt(PlayBootstrap b, string id, EnemyAttack attack)
        {
            b.Combat.Find(id).Attack = attack;
            Emit(b, CombatEventType.PlayerHurt, id);
        }

        [UnityTest]
        public IEnumerator Toggles_DefaultToTheAgreedTable()
        {
            PlayBootstrap b = Boot();
            yield return null;
            for (int s = 0; s < FeelSetting.SituationCount; s++)
            {
                var situation = (FeelSituation)s;
                bool slam = situation == FeelSituation.HurtByBossSlam;
                bool hit = situation == FeelSituation.HitNormal || situation == FeelSituation.HitBoss;
                Assert.IsTrue(FeelSetting.Get(situation, FeelEffect.HitStop));
                Assert.AreEqual(hit, FeelSetting.Get(situation, FeelEffect.Flash), "flash on the hit rows only: it hides the blink");
                Assert.AreEqual(situation != FeelSituation.HitBoss, FeelSetting.Get(situation, FeelEffect.Knockback));
                Assert.AreEqual(slam, FeelSetting.Get(situation, FeelEffect.Shake));
                Assert.IsFalse(FeelSetting.Get(situation, FeelEffect.Shockwave), "shockwave is kept for a future skill effect");
                Assert.AreEqual(!hit, FeelSetting.Get(situation, FeelEffect.Blink));
            }

            Assert.IsFalse(FeelSetting.GetMarker(FeelMarker.NormalSlash));
            Assert.IsFalse(FeelSetting.GetMarker(FeelMarker.BossSlash));
            Assert.IsTrue(FeelSetting.GetMarker(FeelMarker.BossSlam));
            Assert.AreEqual(1, FeelSetting.HitStopScale);

            Assert.IsNotNull(b.FeelToggles, "the panel exists in the editor");
            Assert.IsFalse(b.FeelToggles.CellEnabled(FeelSituation.HitBoss, FeelEffect.Knockback));
            b.FeelToggles.InvokeCell(FeelSituation.HitNormal, FeelEffect.Flash);
            Assert.IsFalse(FeelSetting.Get(FeelSituation.HitNormal, FeelEffect.Flash));
            Assert.IsTrue(FeelSetting.Get(FeelSituation.HitBoss, FeelEffect.Flash), "other rows are untouched");
            Emit(b, CombatEventType.EnemyHit, "e1");
            Assert.AreEqual(0, b.Feel.FlashCount, "a switched off effect does nothing");
            Assert.AreEqual(1, b.Feel.SquashCount);
            FeelSetting.Reset();
        }

        [UnityTest]
        public IEnumerator Shake_OnlyForTheBossSlam_AndShockwaveStaysOffByDefault()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Emit(b, CombatEventType.EnemyHit, "b1");
            Hurt(b, "e1", EnemyAttack.Slash);
            Hurt(b, "b1", EnemyAttack.Slash);
            Assert.AreEqual(Vector2.zero, b.Feel.ShakeOffset);
            Assert.AreEqual(0, b.Feel.ShockwaveCount);
            b.Pump(0.001f);
            Vector3 still = b.ViewCamera.transform.position;
            Hurt(b, "b1", EnemyAttack.Slam);
            Assert.AreNotEqual(Vector2.zero, b.Feel.ShakeOffset);
            Assert.AreEqual(0, b.Feel.ShockwaveCount, "off by default");
            b.Pump(0.01f);
            Assert.AreNotEqual(still, b.ViewCamera.transform.position);
            b.Pump(FeelTuning.ShockwaveSeconds);
            Assert.AreEqual(Vector2.zero, b.Feel.ShakeOffset);
            Assert.AreEqual(0f, Vector3.Distance(still, b.ViewCamera.transform.position), 1e-3f, "the follow focus was not disturbed");

            // 켜면 여전히 나온다(나중에 스킬 이펙트로 쓴다).
            FeelSetting.Set(FeelSituation.HurtByBossSlam, FeelEffect.Shockwave, true);
            Hurt(b, "b1", EnemyAttack.Slam);
            Assert.AreEqual(1, b.Feel.ShockwaveCount);
            b.Pump(FeelTuning.ShockwaveSeconds + 0.01f);
            Assert.AreEqual(0, b.Feel.ShockwaveCount);
        }

        [UnityTest]
        public IEnumerator FlashAndSquash_RestoreWhatTheyChanged()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Pump(0.001f);
            GameObject go = b.Room.EntityObject("e1");
            Renderer renderer = go.GetComponentInChildren<Renderer>(true);
            var before = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(before);
            Vector3 scale = go.transform.localScale;
            Emit(b, CombatEventType.EnemyHit, "e1");
            b.Pump(0.001f);
            Assert.AreNotEqual(scale, go.transform.localScale);
            b.Pump(FeelTuning.FlashSeconds + FeelTuning.SquashSeconds);
            Assert.AreEqual(scale, go.transform.localScale);
            var after = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(after);
            Assert.AreEqual(before.isEmpty, after.isEmpty);
            Assert.AreEqual(before.GetColor("_BaseColor"), after.GetColor("_BaseColor"));
            Assert.AreEqual(0, b.Feel.FlashCount);
        }

        /// <summary>적을 향해 휘둘러 첫 적중까지 입력 경로로 돌린다.</summary>
        private static CombatEnemy HitThroughInput(PlayBootstrap b, FakeInput input)
        {
            CombatEnemy e = b.Combat.Find("e1");
            for (int t = 0; t < 600 && e.Hp == e.MaxHp; t++)
            {
                input.X = System.Math.Sign(e.X - b.Motion.X);
                input.Y = System.Math.Sign(e.Y - b.Motion.Y);
                input.Attack = true;
                b.Tick();
            }

            Assert.Less(e.Hp, e.MaxHp);
            return e;
        }

        [UnityTest]
        public IEnumerator HitStop_FreezesTheInputPath_AndKeepsThePressedAttack()
        {
            var input = new FakeInput();
            PlayBootstrap b = Boot(input);
            yield return null;
            CombatEnemy e = HitThroughInput(b, input);
            Assert.AreEqual(FeelTuning.HitStopHit, b.Feel.HitStopTicks);
            int ex = e.X, px = b.Motion.X;
            input.Attack = true;
            for (int t = 0; t < FeelTuning.HitStopHit; t++)
            {
                b.Tick();
                Assert.AreEqual(ex, e.X);
                Assert.AreEqual(px, b.Motion.X);
            }

            Assert.IsTrue(input.Attack, "the press is still waiting");
            b.Tick();
            Assert.IsFalse(input.Attack, "consumed by the first tick after the stop");
        }

        [UnityTest]
        public IEnumerator HitStop_DoesNotApplyToDirectTicks()
        {
            PlayBootstrap b = Boot();
            yield return null;
            CombatEnemy e = b.Combat.Find("e1");
            for (int t = 0; t < 600 && e.Hp == e.MaxHp; t++)
            {
                b.Tick(System.Math.Sign(e.X - b.Motion.X), System.Math.Sign(e.Y - b.Motion.Y), true);
            }

            Assert.Less(e.Hp, e.MaxHp);
            Assert.AreEqual(0, b.Feel.HitStopTicks);
        }

        [UnityTest]
        public IEnumerator Effects_AreDroppedOnRestart_AndAbsentWhenPeaceful()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Hurt(b, "b1", EnemyAttack.Slam);
            Emit(b, CombatEventType.EnemyHit, "e1");
            b.Restart();
            Assert.AreEqual(0, b.Feel.FlashCount + b.Feel.SquashCount + b.Feel.ShockwaveCount);
            Assert.AreEqual(Vector2.zero, b.Feel.ShakeOffset);
            b.Peaceful = true;
            Hurt(b, "b1", EnemyAttack.Slam);
            Assert.AreEqual(0, b.Feel.FlashCount + b.Feel.ShockwaveCount);
        }
    }
}
