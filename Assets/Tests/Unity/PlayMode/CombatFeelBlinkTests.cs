using System.Collections;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §4.2: 무적 깜빡임 토글.</summary>
    public partial class CombatFeelTests
    {
        /// <summary>일반 적에게 맞을 때까지 서 있다가, 무적 시간 동안 플레이어가 한 번이라도 사라졌는지 돌려준다.</summary>
        private static bool BlinksAfterBeingHurt(PlayBootstrap b)
        {
            for (int t = 0; t < 600 && !b.Combat.Invulnerable; t++)
            {
                b.Tick(0, 0, false);
                b.Pump(0.02f);
            }

            Assert.IsTrue(b.Combat.Invulnerable);
            bool hidden = !b.PlayerVisible;
            while (b.Combat.Invulnerable)
            {
                b.Tick(0, 0, false);
                b.Pump(0.02f);
                hidden |= !b.PlayerVisible;
            }

            return hidden;
        }

        [UnityTest]
        public IEnumerator Blink_IsOnByDefault()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Assert.IsTrue(BlinksAfterBeingHurt(b));
        }

        [UnityTest]
        public IEnumerator Blink_CanBeSwitchedOff_AndExistsOnlyForHurtRows()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Assert.IsFalse(b.FeelToggles.CellEnabled(FeelSituation.HitNormal, FeelEffect.Blink));
            Assert.IsFalse(b.FeelToggles.CellEnabled(FeelSituation.HitBoss, FeelEffect.Blink));
            b.FeelToggles.InvokeCell(FeelSituation.HurtByNormal, FeelEffect.Blink);
            Assert.IsFalse(BlinksAfterBeingHurt(b));
        }
    }
}
