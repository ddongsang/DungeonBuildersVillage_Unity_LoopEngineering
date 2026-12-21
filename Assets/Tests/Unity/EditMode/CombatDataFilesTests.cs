using DBV.Core.Dungeon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/m6-7-combat-feel.md §11.5: 실제 CSV 파일이 Parse(불변식 포함)를 통과한다.</summary>
    public class CombatDataFilesTests
    {
        [SetUp]
        public void SetUp()
        {
            CombatDataLoader.Reset();
        }

        [Test]
        public void TheCsvFilesParse()
        {
            CombatDataTable t = CombatDataLoader.Load();
            Assert.IsNotNull(t);
            Assert.IsNotNull(t.GetEnemy("enemy_basic"));
            Assert.IsNotNull(t.GetEnemy("boss"));
            Assert.IsNotNull(t.GetCharacter("player"));
        }

        [Test]
        public void TheFirstColumnOfEveryFileIsId()
        {
            foreach (string name in new[] { "AttackData", "EnemyData", "CharacterData" })
            {
                TextAsset a = Resources.Load<TextAsset>("Data/Combat/" + name);
                Assert.IsNotNull(a, name);
                bool sawHeader = false;
                foreach (string raw in a.text.Replace("\r", "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }

                    Assert.IsTrue(line.StartsWith("Id,"), name + " header: " + line);
                    sawHeader = true;
                    break;
                }

                Assert.IsTrue(sawHeader, name);
            }
        }

        [Test]
        public void TheShippedValuesAreTheSpecValues()
        {
            CombatDataTable t = CombatDataLoader.Load();
            Assert.AreEqual(500, t.GetAttack("enemy_slash").KnockbackUnits);
            Assert.AreEqual(600, t.GetAttack("boss_slash").KnockbackUnits);
            Assert.AreEqual(1200, t.GetAttack("boss_slam").KnockbackUnits);
            Assert.AreEqual(8, t.GetAttack("boss_slam").KnockbackTicks);
            Assert.AreEqual(500, t.PlayerBasicAttack.KnockbackUnits);
            Assert.IsFalse(t.GetEnemy("boss").Pushable);
        }
    }
}
