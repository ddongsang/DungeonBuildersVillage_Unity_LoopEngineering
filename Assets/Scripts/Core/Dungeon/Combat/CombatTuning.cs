using DBV.Core.Dungeon.Play;

namespace DBV.Core.Dungeon.Combat
{
    /// <summary>
    /// 전투 수치 (docs/specs/_archive/combat-and-look.md §4.2, §7). 시간은 고정 틱(PlayTuning.TicksPerSecond), 길이는 정수(1칸 = 1000).
    /// 표에 있는 값과 표에 없는 보조 값 모두 [임시].
    /// </summary>
    public static class CombatTuning
    {
        // --- 플레이어 ---
        public const int PlayerHp = 6;
        public const int PlayerDamage = 1;

        /// <summary>앞 1.1칸.</summary>
        public const int PlayerReach = 1100;

        /// <summary>[임시] 휘두름 판정의 옆 폭(반).</summary>
        public const int PlayerSwingHalfWidth = 500;

        public static readonly int SwingTicks = PlayTuning.Ticks(150);

        /// <summary>휘두르기 시작부터 다음 공격까지(쿨다운 0.35초).</summary>
        public static readonly int AttackCooldownTicks = PlayTuning.Ticks(350);

        public static readonly int InvulnerableTicks = PlayTuning.Ticks(800);

        // 넉백 거리와 시간은 공격별 값이라 여기 없다: CombatDataTable(AttackData.csv), docs/specs/m6-7-combat-feel.md §11.

        /// <summary>[임시] 넉백의 틱당 이동량은 플레이어 최대 이동량의 이 퍼센트 이상이어야 한다(반대로 입력해도 밀리도록, §11.3).</summary>
        public const int KnockbackMinPercentOfPlayerSpeed = 150;

        /// <summary>[임시] 사망 화면을 보여 주고 처음부터 다시 시작할 때까지.</summary>
        public static readonly int DeathTicks = PlayTuning.Ticks(1500);

        // --- 기본 적 ---
        public const int EnemyHp = 3;
        public const int EnemyRadius = 300;

        /// <summary>2칸/초.</summary>
        public const int EnemySpeed = 2 * PlayTuning.CellUnits / PlayTuning.TicksPerSecond;

        /// <summary>감지 거리 5칸.</summary>
        public const int EnemyDetect = 5 * PlayTuning.CellUnits;

        public static readonly int EnemyTelegraphTicks = PlayTuning.Ticks(500);
        public const int EnemyDamage = 1;

        /// <summary>[임시] 예고를 시작하는 거리(중심 사이, 축별 최대값).</summary>
        public const int EnemyAttackStart = 1000;

        /// <summary>[임시] 타격 범위: 앞으로, 옆 폭(반).</summary>
        public const int EnemyStrikeReach = 1100;

        public const int EnemyStrikeHalfWidth = 450;

        /// <summary>[임시] 타격 판정이 살아 있는 틱 수(한 번 맞으면 끝).</summary>
        public static readonly int StrikeTicks = PlayTuning.Ticks(100);

        /// <summary>[임시] 타격 뒤 쉼.</summary>
        public static readonly int EnemyRestTicks = PlayTuning.Ticks(600);

        /// <summary>[임시] 맞고 경직되는 시간(예고가 끊긴 경우 포함).</summary>
        public static readonly int EnemyStaggerTicks = PlayTuning.Ticks(300);

        // --- 보스 ---
        public const int BossHp = 15;
        public const int BossRadius = 400;

        /// <summary>[임시] 1.5칸/초.</summary>
        public const int BossSpeed = 3 * PlayTuning.CellUnits / 2 / PlayTuning.TicksPerSecond;

        public static readonly int BossSlashTelegraphTicks = PlayTuning.Ticks(700); // [임시] 0.45초는 피하기 어려움(사람 점검 2026-12-17)
        public static readonly int BossSlamTelegraphTicks = PlayTuning.Ticks(1200);
        public const int BossSlashDamage = 1;
        public const int BossSlamDamage = 2;

        /// <summary>[임시] 공격을 고르는 거리(중심 사이, 축별 최대값).</summary>
        public const int BossAttackStart = 1800;

        /// <summary>[임시] 앞 베기 범위.</summary>
        public const int BossSlashReach = 1500;

        public const int BossSlashHalfWidth = 600;

        /// <summary>[임시] 주변 내려찍기 반지름(넓음).</summary>
        public const int BossSlamRadius = 2000;

        /// <summary>[임시] 보스 공격 뒤 쉼.</summary>
        public static readonly int BossRestTicks = PlayTuning.Ticks(1200);

        /// <summary>[임시] 적중 깜빡임 표시 틱.</summary>
        public static readonly int HitFlashTicks = PlayTuning.Ticks(150);
    }
}
