using System.Collections;
using DBV.Core.Dungeon.Combat;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §6: 피해 숫자, 처치 연출, 방을 다시 그릴 때의 정리.</summary>
    public partial class CombatFeelTests
    {
        [UnityTest]
        public IEnumerator Hit_ShowsOneNumberWithTheAmount()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.ApplyFeel(new[] { new CombatEvent { Type = CombatEventType.EnemyHit, EnemyId = "e1", Amount = 2 } });
            Assert.AreEqual(1, b.Feel.NumberCount);
            Assert.AreEqual("2", b.Feel.NumberAt(0));
            Assert.AreEqual(0, b.Feel.ShardCount, "no shards while alive");
            b.Pump(FeelTuning.NumberSeconds + 0.01f);
            Assert.AreEqual(0, b.Feel.NumberCount);
        }

        [UnityTest]
        public IEnumerator Kill_ScattersShards_SinksTheModel_AndLeavesNothing()
        {
            PlayBootstrap b = Boot();
            yield return null;
            GameObject go = b.Room.EntityObject("e1");
            Vector3 scale = go.transform.localScale;
            b.Combat.DamageForTest("e1", CombatTuning.EnemyHp);
            Emit(b, CombatEventType.EnemyHit, "e1");
            Assert.AreEqual(FeelTuning.ShardsNormal, b.Feel.ShardCount);
            for (int t = 0; t < PlayBootstrap.EnemyFadeTicks - 2; t++)
            {
                b.Tick(0, 0, false);
            }

            Assert.Less(go.transform.localScale.magnitude, scale.magnitude, "shrinking");
            b.Tick(0, 0, false);
            b.Tick(0, 0, false);
            b.Pump(FeelTuning.ShardSeconds + 0.01f);
            Assert.IsFalse(go.activeSelf);
            Assert.AreEqual(0, b.Feel.ShardCount);
        }

        [UnityTest]
        public IEnumerator Restart_DropsNumbersAndShards()
        {
            PlayBootstrap b = Boot();
            yield return null;
            b.Combat.DamageForTest("b1", CombatTuning.BossHp);
            Emit(b, CombatEventType.EnemyHit, "b1");
            Assert.AreEqual(FeelTuning.ShardsBoss, b.Feel.ShardCount);
            b.Restart();
            Assert.AreEqual(0, b.Feel.ShardCount + b.Feel.NumberCount);
        }
    }
}
