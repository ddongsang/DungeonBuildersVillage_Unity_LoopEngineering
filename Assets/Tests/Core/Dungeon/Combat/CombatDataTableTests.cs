using System;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §11.2와 docs/specs/_archive/m6-7-knockback-slide.md §4.4~4.5: CSV 해석과 검사.</summary>
    public class CombatDataTableTests
    {
        private const string AttackHead = "Id,KnockbackUnits,KnockbackTicks\n";
        private const string EnemyHead = "Id,Pushable,SlashAttackId,SlamAttackId\n";
        private const string Boss = "boss,false,boss_slash,boss_slam\n";
        private const string RestOfAttacks = "boss_slash,600,12\nboss_slam,1200,20\nplayer_basic,500,10\n";

        private static CombatDataTable Parse(string attacks = null, string enemies = null, string characters = null, string terrains = null)
        {
            return CombatDataTable.Parse(attacks ?? CombatTestData.Attacks, enemies ?? CombatTestData.Enemies,
                characters ?? CombatTestData.Characters, terrains ?? CombatTestData.Terrains);
        }

        private static CombatDataException Fails(string attacks = null, string enemies = null, string characters = null, string terrains = null)
        {
            return Assert.Throws<CombatDataException>(() => Parse(attacks, enemies, characters, terrains));
        }

        private static string Attacks(string slashRow)
        {
            return AttackHead + slashRow + "\n" + RestOfAttacks;
        }

        [Test]
        public void Parse_ReadsTheValuesAndLooksThemUpById()
        {
            CombatDataTable t = Parse();
            Assert.AreEqual(600, t.GetAttack("boss_slash").KnockbackUnits);
            Assert.AreEqual(20, t.GetAttack("boss_slam").KnockbackTicks);
            Assert.AreEqual(2L * 1200 * 1000 / 21, t.GetAttack("boss_slam").InitialSpeedMilli);
            Assert.IsFalse(t.GetEnemy("boss").Pushable);
            Assert.IsTrue(t.GetEnemy("enemy_basic").Pushable);
            Assert.IsFalse(t.GetEnemy("enemy_basic").HasSlam);
            Assert.IsTrue(t.GetEnemy("boss").HasSlam);
            Assert.AreEqual("player_basic", t.GetCharacter("player").BasicAttackId);
            Assert.AreEqual(500, t.PlayerBasicAttack.KnockbackUnits);
            Assert.AreEqual(1200, t.SlamOf(t.GetEnemy("boss")).KnockbackUnits);
            Assert.AreEqual(400, t.GetTerrain("floor").TractionPermille);
            Assert.AreEqual(300, t.GetTerrain("ice").FrictionPermille);
        }

        [Test]
        public void Parse_IgnoresCommentsBlankLinesAndWindowsLineEnds()
        {
            string attacks = "# 설명\r\n\r\nId,KnockbackUnits,KnockbackTicks\r\nenemy_slash, 500 ,12\r\n# 중간 설명\r\nboss_slash,600,12\r\nboss_slam,1200,20\r\nplayer_basic,500,10";
            Assert.AreEqual(500, Parse(attacks).GetAttack("enemy_slash").KnockbackUnits);
        }

        [Test]
        public void Parse_AllowsAZeroDistanceAttackAndDistancesThatDoNotDivideEvenly()
        {
            Assert.AreEqual(0, Parse(Attacks("enemy_slash,0,12")).GetAttack("enemy_slash").InitialSpeedMilli);
            Assert.AreEqual(500, Parse(Attacks("enemy_slash,500,7")).GetAttack("enemy_slash").KnockbackUnits);
        }

        [Test]
        public void Parse_ErrorsNameTheFileAndLine()
        {
            CombatDataException e = Fails(AttackHead + "enemy_slash,abc,12\n");
            StringAssert.Contains("AttackData.csv:2", e.Message);
            StringAssert.Contains("KnockbackUnits", e.Message);
        }

        [Test]
        public void Parse_RejectsABadFirstColumnOrAMissingColumn()
        {
            Fails("KnockbackUnits,Id,KnockbackTicks\n500,enemy_slash,12\n");
            Fails("Id,KnockbackUnits\nenemy_slash,500\n");
        }

        [Test]
        public void Parse_RejectsADuplicateOrEmptyId()
        {
            Fails(CombatTestData.Attacks + "boss_slam,1200,20\n");
            Fails(AttackHead + ",500,12\n");
        }

        [Test]
        public void Parse_RejectsWrongCellCountNegativeAndZeroTicks()
        {
            Fails(AttackHead + "enemy_slash,500\n");
            Fails(AttackHead + "enemy_slash,-5,12\n");
            Fails(AttackHead + "enemy_slash,500,0\n");
        }

        [Test]
        public void Parse_RejectsAnUnknownAttackReference()
        {
            Fails(null, EnemyHead + "enemy_basic,true,nope,None\n" + Boss);
            Fails(null, null, "Id,BasicAttackId\nplayer,nope\n");
        }

        [Test]
        public void Parse_RejectsABadBoolean()
        {
            Fails(null, EnemyHead + "enemy_basic,yes,enemy_slash,None\n" + Boss);
        }

        [Test]
        public void Parse_RequiresTheBuiltInTypesAndThePlayer()
        {
            Fails(null, EnemyHead + "enemy_basic,true,enemy_slash,None\n");
            Fails(null, null, "Id,BasicAttackId\nhero,player_basic\n");
        }

        [Test]
        public void Parse_RejectsMissingContent()
        {
            Assert.Throws<CombatDataException>(() => CombatDataTable.Parse(null, CombatTestData.Enemies, CombatTestData.Characters, CombatTestData.Terrains));
            Assert.Throws<CombatDataException>(() => CombatDataTable.Parse(CombatTestData.Attacks, CombatTestData.Enemies, CombatTestData.Characters, null));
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
            Fails(null, EnemyHead + "enemy_basic,true,enemy_slash,nope\n" + Boss);
            Fails(null, EnemyHead + "enemy_basic,true,,\n" + Boss);
            Fails(null, EnemyHead + "enemy_basic,true,enemy_slash,None\n" + "enemy_basic,true,enemy_slash,None\n" + Boss);
            Fails(null, null, "Id,BasicAttackId\nplayer,player_basic\nplayer,player_basic\n");
            Fails(null, null, "Id,BasicAttackId\nplayer,\n");
        }

        [Test]
        public void Parse_AcceptsAUtf8ByteOrderMark()
        {
            Assert.AreEqual(500, Parse("\uFEFF" + CombatTestData.Attacks).GetAttack("enemy_slash").KnockbackUnits);
        }

        [Test]
        public void Parse_RejectsAnEmptyCellInEveryFile()
        {
            StringAssert.Contains("SlamAttackId", Fails(null, EnemyHead + "enemy_basic,true,enemy_slash,\n" + Boss).Message);
            Fails(AttackHead + "enemy_slash,500,\n" + RestOfAttacks);
            Fails(null, null, "Id,BasicAttackId\nplayer,\n");
            Fails(null, null, null, "Id,TractionPermille,FrictionPermille\nfloor,400,\n");
        }

        [Test]
        public void Parse_NoneIsReservedAndOnlyTheSlamColumnMayUseIt()
        {
            Assert.DoesNotThrow(() => Parse(null, EnemyHead + "enemy_basic,true,enemy_slash,None\n" + Boss));
            Fails(null, EnemyHead + "enemy_basic,true,None,None\n" + Boss);
            Fails(null, null, "Id,BasicAttackId\nplayer,None\n");
            Fails(AttackHead + "None,500,12\nenemy_slash,500,12\n" + RestOfAttacks);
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
        public void Parse_RejectsADuplicateOrEmptyColumnName()
        {
            CombatDataException e = Fails("Id,KnockbackUnits,KnockbackUnits,KnockbackTicks\nenemy_slash,500,999,12\nboss_slash,600,600,12\nboss_slam,1200,1200,20\nplayer_basic,500,500,10\n");
            StringAssert.Contains("duplicate column 'KnockbackUnits'", e.Message);
            StringAssert.Contains("AttackData.csv:1", e.Message);
            Fails(null, "Id,Pushable,SlashAttackId,,SlamAttackId\nenemy_basic,true,enemy_slash,x,None\nboss,false,boss_slash,x,boss_slam\n");
        }

        [Test]
        public void Get_UnknownIdThrows()
        {
            Assert.Throws<CombatDataException>(() => Parse().GetAttack("nope"));
            Assert.Throws<CombatDataException>(() => Parse().GetEnemy(null));
            Assert.Throws<CombatDataException>(() => Parse().GetTerrain("lava"));
        }

        // ---- docs/specs/_archive/m6-7-knockback-slide.md §4.4: 범위와 첫 틱 보장과 시간 상한, 지형 CSV ----

        [Test]
        public void Parse_RejectsValuesOutsideTheAllowedRanges()
        {
            Fails(Attacks("enemy_slash,20001,12"));
            Fails(Attacks("enemy_slash,500,201"));
            Assert.DoesNotThrow(() => Parse(Attacks("enemy_slash,20000,100")));
        }

        [Test]
        public void Parse_RejectsAKnockbackWhoseFirstTickCannotBeatTheTraction()
        {
            // 100 단위를 200틱에 걸치면 처음 속도가 너무 작아 접지력 이동량(바닥 32)도 못 이긴다.
            CombatDataException e = Fails(Attacks("enemy_slash,100,200"));
            StringAssert.Contains("AttackData.csv:2", e.Message);
            StringAssert.Contains("first tick", e.Message);
        }

        [Test]
        public void Parse_RejectsASlideThatWouldLastTooLongOnASlipperyTerrain()
        {
            // 200틱 / 마찰 100‰ = 2000틱 > 600틱(마찰 300‰도 667틱).
            string slippery = "Id,TractionPermille,FrictionPermille\nfloor,400,1000\nice,150,100\n";
            // 처음 속도는 크게(20000 단위) 두어 첫 틱 검사가 아니라 시간 상한 검사만 걸리게 한다.
            StringAssert.Contains("longer than", Fails(Attacks("enemy_slash,20000,200"), null, null, slippery).Message);
            StringAssert.Contains("longer than", Fails(Attacks("enemy_slash,20000,200")).Message); // 기본 얼음(300‰)에서도 600틱을 넘는다
            Assert.DoesNotThrow(() => Parse(Attacks("enemy_slash,500,12"), null, null, slippery));
        }

        [Test]
        public void Parse_TerrainRules()
        {
            string head = "Id,TractionPermille,FrictionPermille\n";
            Fails(null, null, null, head + "ice,150,300\n");
            Fails(null, null, null, head + "floor,400,900\n");
            Fails(null, null, null, head + "floor,0,1000\n");
            Fails(null, null, null, head + "floor,1001,1000\n");
            Fails(null, null, null, head + "floor,400,1000\nice,150,99\n");
            Fails(null, null, null, head + "floor,400,1000\nice,150,3001\n");
            Fails(null, null, null, head + "floor,400,1000\nfloor,400,1000\n");
            Fails(null, null, null, head + "None,400,1000\nfloor,400,1000\n");
            Assert.DoesNotThrow(() => Parse(null, null, null, head + "floor,400,1000\nmud,700,2000\n"));
        }

        [Test]
        public void TileLegend_EveryStandableTileHasATerrainThatTheTableKnows()
        {
            CombatDataTable t = Parse();
            foreach (char tile in TileLegend.StandableTiles)
            {
                Assert.DoesNotThrow(() => t.GetTerrain(TileLegend.TerrainIdOf(tile)), "tile '" + tile + "'");
            }
        }

        [Test]
        public void TileLegend_WallsAndPitsHaveNoTerrain()
        {
            Assert.Throws<ArgumentException>(() => TileLegend.TerrainIdOf(TileLegend.Wall));
            Assert.Throws<ArgumentException>(() => TileLegend.TerrainIdOf(TileLegend.Pit));
        }

        [Test]
        public void EveryAttackInTheTableBeatsTheWalkingSpeedOnEveryTerrain()
        {
            CombatDataTable t = Parse();
            foreach (AttackData a in t.Attacks)
            {
                if (a.KnockbackUnits == 0)
                {
                    continue;
                }

                foreach (TerrainData g in t.Terrains)
                {
                    Assert.Greater(a.InitialSpeedMilli, (long)PlayTuning.PlayerSpeed * g.TractionPermille, a.Id + " on " + g.Id);
                }
            }
        }
    }
}
