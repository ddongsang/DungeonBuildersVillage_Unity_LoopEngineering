using System.Collections;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §4.4: 히트 스톱 길이 버튼.</summary>
    public partial class CombatFeelTests
    {
        [UnityTest]
        public IEnumerator StopScaleButton_CyclesAndMultipliesTheHitStop()
        {
            var input = new FakeInput();
            PlayBootstrap b = Boot(input);
            yield return null;
            Assert.AreEqual(1, FeelSetting.HitStopScale);
            b.FeelToggles.InvokeStopScale();
            b.FeelToggles.InvokeStopScale();
            Assert.AreEqual(4, FeelSetting.HitStopScale);
            HitThroughInput(b, input);
            Assert.AreEqual(FeelTuning.HitStopHit * 4, b.Feel.HitStopTicks);
            b.FeelToggles.InvokeStopScale();
            Assert.AreEqual(1, FeelSetting.HitStopScale);
        }
    }
}
