using System.Collections;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-knockback-slide.md §4.5: 임시 "지면" 토글(바닥/얼음).</summary>
    public partial class CombatFeelTests
    {
        [UnityTest]
        public IEnumerator GroundToggle_SwitchesTheTerrainLookupToIceAndBack()
        {
            var input = new FakeInput();
            PlayBootstrap b = Boot(input);
            yield return null;
            Assert.IsFalse(FeelSetting.IceGround);
            string room = b.Session.RoomId;
            b.Tick(0, 0);
            Assert.AreEqual("floor", b.Combat.TerrainOf(room, b.Motion.CenterCellX, b.Motion.CenterCellY));

            b.FeelToggles.InvokeGround();
            Assert.IsTrue(FeelSetting.IceGround);
            b.Tick(0, 0);
            Assert.AreEqual("ice", b.Combat.TerrainOf(room, b.Motion.CenterCellX, b.Motion.CenterCellY));

            b.FeelToggles.InvokeGround();
            Assert.IsFalse(FeelSetting.IceGround);
            b.Tick(0, 0);
            Assert.AreEqual("floor", b.Combat.TerrainOf(room, b.Motion.CenterCellX, b.Motion.CenterCellY));
        }

        [UnityTest]
        public IEnumerator GroundToggle_ResetPutsTheGroundBackToFloor()
        {
            var input = new FakeInput();
            PlayBootstrap b = Boot(input);
            yield return null;
            b.FeelToggles.InvokeGround();
            Assert.IsTrue(FeelSetting.IceGround);
            FeelSetting.Reset();
            Assert.IsFalse(FeelSetting.IceGround);
        }
    }
}
