using DBV.Core.Dungeon.Combat;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>
    /// 시험용 전투 데이터 문자열. Assets/Resources/Data/Combat/*.csv와 같은 값이다(실제 파일은 Unity EditMode 시험이 따로 검사한다).
    /// Core는 파일을 읽지 않으므로 시험은 문자열을 Parse에 넣는다.
    /// </summary>
    public static class CombatTestData
    {
        public const string Attacks =
            "Id,KnockbackUnits,KnockbackTicks\n" +
            "enemy_slash,500,12\n" +
            "boss_slash,600,12\n" +
            "boss_slam,1200,20\n" +
            "player_basic,500,10\n";

        public const string Enemies =
            "Id,Pushable,SlashAttackId,SlamAttackId\n" +
            "enemy_basic,true,enemy_slash,None\n" +
            "boss,false,boss_slash,boss_slam\n";

        public const string Terrains =
            "Id,TractionPermille,FrictionPermille\n" +
            "floor,400,1000\n" +
            "ice,150,300\n";

        public const string Characters =
            "Id,BasicAttackId\n" +
            "player,player_basic\n";

        public static CombatDataTable Table()
        {
            return CombatDataTable.Parse(Attacks, Enemies, Characters, Terrains);
        }
    }
}
