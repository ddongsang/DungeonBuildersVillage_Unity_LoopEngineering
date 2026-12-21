using System;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>docs/specs/m6-7-combat-feel.md §11.2~§11.3: CSV 해석과 검사.</summary>
    public class CombatDataTableTests
    {
        private static CombatDataTable Parse(string attacks = null, string enemies = null, string characters = null)
        {
            return CombatDataTable.Parse(attacks ?? CombatTestData.Attacks, enemies ?? CombatTestData.Enemies, characters ?? CombatTestData.Characters);
        }

        private static CombatDataException Fails(string attacks = null, string enemies = null, string characters = null)
        {
            return Assert.Throws<CombatDataException>(() => Parse(attacks, enemies, characters));
        }

        [Test]
        public void Parse_ReadsTheValuesAndLooksThemUpById()
        {
            CombatDataTable t = Parse();
            Assert.AreEqual(600, t.GetAttack("boss_slash").KnockbackUnits);
            Assert.AreEqual(150, t.GetAttack("boss_slam").KnockbackPerTick);
            Assert.IsFalse(t.GetEnemy("boss").Pushable);
            Assert.IsTrue(t.GetEnemy("enemy_basic").Pushable);
            Assert.IsFalse(t.GetEnemy("enemy_basic").HasSlam);
            Assert.IsTrue(t.GetEnemy("boss").HasSlam);
            Assert.AreEqual("player_basic", t.GetCharacter("player").BasicAttackId);
            Assert.AreEqual(500, t.PlayerBasicAttack.KnockbackUnits);
            Assert.AreEqual(1200, t.SlamOf(t.GetEnemy("boss")).KnockbackUnits);
        }

        [Test]
        public void Parse_IgnoresCommentsBlankLinesAndWindowsLineEnds()
        {
            string attacks = "# 설명\r\n\r\nId,KnockbackUnits,KnockbackTicks\r\nenemy_slash, 500 ,4\r\n# 중간 설명\r\nboss_slash,600,4\r\nboss_slam,1200,8\r\nplayer_basic,500,4";
            Assert.AreEqual(500, Parse(attacks).GetAttack("enemy_slash").KnockbackUnits);
        }

        [Test]
        public void Parse_AllowsAZeroDistanceAttack()
        {
            CombatDataTable t = Parse("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,0,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
            Assert.AreEqual(0, t.GetAttack("enemy_slash").KnockbackPerTick);
        }

        [Test]
        public void Parse_RejectsAKnockbackThatCannotBeatMovement()
        {
            // 틱당 100은 플레이어 최대 이동(80)의 125%라 모자란다(150% = 120 필요).
            CombatDataException e = Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,400,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
            StringAssert.Contains(CombatDataTable.AttackFile + ":2", e.Message);
        }

        [Test]
        public void Parse_ErrorsNameTheFileAndLine()
        {
            CombatDataException e = Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,abc,4\n");
            StringAssert.Contains("AttackData.csv:2", e.Message);
            StringAssert.Contains("KnockbackUnits", e.Message);
        }

        [Test]
        public void Parse_RejectsABadFirstColumn()
        {
            Fails("KnockbackUnits,Id,KnockbackTicks\n500,enemy_slash,4\n");
        }

        [Test]
        public void Parse_RejectsAMissingColumn()
        {
            Fails("Id,KnockbackUnits\nenemy_slash,500\n");
        }

        [Test]
        public void Parse_RejectsADuplicateOrEmptyId()
        {
            Fails(CombatTestData.Attacks + "boss_slam,1200,8\n");
            Fails("Id,KnockbackUnits,KnockbackTicks\n,500,4\n");
        }

        [Test]
        public void Parse_RejectsWrongCellCountNegativeAndZeroTicks()
        {
            Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,500\n");
            Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,-5,4\n");
            Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,500,0\n");
        }

        [Test]
        public void Parse_RejectsAnUnknownAttackReference()
        {
            Fails(null, "Id,Pushable,SlashAttackId,SlamAttackId\nenemy_basic,true,nope,None\nboss,false,boss_slash,boss_slam\n");
            Fails(null, null, "Id,BasicAttackId\nplayer,nope\n");
        }

        [Test]
        public void Parse_RejectsABadBoolean()
        {
            Fails(null, "Id,Pushable,SlashAttackId,SlamAttackId\nenemy_basic,yes,enemy_slash,None\nboss,false,boss_slash,boss_slam\n");
        }

        [Test]
        public void Parse_RequiresTheBuiltInTypesAndThePlayer()
        {
            Fails(null, "Id,Pushable,SlashAttackId,SlamAttackId\nenemy_basic,true,enemy_slash,None\n");
            Fails(null, null, "Id,BasicAttackId\nhero,player_basic\n");
        }

        [Test]
        public void Parse_RejectsMissingContent()
        {
            Assert.Throws<CombatDataException>(() => CombatDataTable.Parse(null, CombatTestData.Enemies, CombatTestData.Characters));
            Fails("# 헤더 없음\n");
        }

        [Test]
        public void Parse_TheShippedBossIsNotPushable()
        {
            CombatDataTable t = Parse();
            Assert.IsFalse(t.GetEnemy("boss").Pushable);
            Assert.AreEqual("boss_slam", t.GetEnemy("boss").SlamAttackId);
        }

        [Test]
        public void Parse_RejectsBadEnemyAndCharacterRows()
        {
            string head = "Id,Pushable,SlashAttackId,SlamAttackId\n";
            string boss = "boss,false,boss_slash,boss_slam\n";
            Fails(null, head + "enemy_basic,true,enemy_slash,nope\n" + boss);
            Fails(null, head + "enemy_basic,true,,\n" + boss);
            Fails(null, head + "enemy_basic,true,enemy_slash,None\n" + "enemy_basic,true,enemy_slash,None\n" + boss);
            Fails(null, null, "Id,BasicAttackId\nplayer,player_basic\nplayer,player_basic\n");
            Fails(null, null, "Id,BasicAttackId\nplayer,\n");
        }

        [Test]
        public void Parse_HugeValuesDoNotOverflowTheKnockbackCheck()
        {
            // 곱셈이 int 범위를 넘어 래핑돼도 검사를 통과하지 않는다. 큰 값은 통과해야 하고 작은 값은 걸려야 한다.
            Assert.DoesNotThrow(() => Parse("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,2000000000,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n"));
            Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,100000000,2147483647\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
        }

        [Test]
        public void Parse_AcceptsAUtf8ByteOrderMark()
        {
            Assert.AreEqual(500, Parse("\uFEFF" + CombatTestData.Attacks).GetAttack("enemy_slash").KnockbackUnits);
        }

        [Test]
        public void Parse_RejectsAnEmptyCellInEveryFile()
        {
            string head = "Id,Pushable,SlashAttackId,SlamAttackId\n";
            string boss = "boss,false,boss_slash,boss_slam\n";
            StringAssert.Contains("SlamAttackId", Fails(null, head + "enemy_basic,true,enemy_slash,\n" + boss).Message);
            Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,500,\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
            Fails(null, null, "Id,BasicAttackId\nplayer,\n");
        }

        [Test]
        public void Parse_NoneIsReservedAndOnlyTheSlamColumnMayUseIt()
        {
            string head = "Id,Pushable,SlashAttackId,SlamAttackId\n";
            string boss = "boss,false,boss_slash,boss_slam\n";
            Assert.DoesNotThrow(() => Parse(null, head + "enemy_basic,true,enemy_slash,None\n" + boss));
            Fails(null, head + "enemy_basic,true,None,None\n" + boss);
            Fails(null, null, "Id,BasicAttackId\nplayer,None\n");
            Fails("Id,KnockbackUnits,KnockbackTicks\nNone,500,4\nenemy_slash,500,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
        }

        [Test]
        public void Enemy_HasSlamFollowsTheNoneValue()
        {
            CombatDataTable t = Parse();
            Assert.IsFalse(t.GetEnemy("enemy_basic").HasSlam);
            Assert.IsTrue(t.GetEnemy("boss").HasSlam);
            Assert.Throws<CombatDataException>(() => t.SlamOf(t.GetEnemy("enemy_basic")));
        }

        [Test]
        public void Parse_RequiresTheDistanceToDivideEvenlyIntoTicks()
        {
            // 500/3은 틱당 166.67이라 정수로 밀면 498만 밀린다. 표의 값과 실제 거리가 어긋나므로 거부한다.
            CombatDataException e = Fails("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,500,3\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
            StringAssert.Contains("divisible", e.Message);
            StringAssert.Contains("AttackData.csv:2", e.Message);
            CombatDataTable t = Parse("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,480,3\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n");
            Assert.AreEqual(480, t.GetAttack("enemy_slash").KnockbackPerTick * t.GetAttack("enemy_slash").KnockbackTicks);
        }

        [Test]
        public void Parse_RejectsADuplicateOrEmptyColumnName()
        {
            CombatDataException e = Fails("Id,KnockbackUnits,KnockbackUnits,KnockbackTicks\nenemy_slash,500,999,4\nboss_slash,600,600,4\nboss_slam,1200,1200,8\nplayer_basic,500,500,4\n");
            StringAssert.Contains("duplicate column 'KnockbackUnits'", e.Message);
            StringAssert.Contains("AttackData.csv:1", e.Message);
            Fails(null, "Id,Pushable,SlashAttackId,,SlamAttackId\nenemy_basic,true,enemy_slash,x,None\nboss,false,boss_slash,x,boss_slam\n");
        }

        [Test]
        public void Get_UnknownIdThrows()
        {
            Assert.Throws<CombatDataException>(() => Parse().GetAttack("nope"));
            Assert.Throws<CombatDataException>(() => Parse().GetEnemy(null));
        }
    }
}
