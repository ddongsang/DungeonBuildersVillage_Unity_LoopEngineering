namespace DBV.Core.Dungeon.Combat
{
    public enum EnemyState
    {
        /// <summary>감지 전, 출현 위치에서 기다린다.</summary>
        Idle,
        /// <summary>칸 BFS로 플레이어에게 다가간다.</summary>
        Chase,
        /// <summary>멈춰서 공격을 예고한다(바닥에 범위 표시).</summary>
        Telegraph,
        /// <summary>타격 판정이 살아 있다.</summary>
        Strike,
        /// <summary>타격 뒤 쉰다.</summary>
        Rest,
        /// <summary>맞고 경직(예고가 끊긴 경우 포함).</summary>
        Stagger,
        /// <summary>쓰러졌다.</summary>
        Dead
    }

    public enum EnemyAttack
    {
        None,
        /// <summary>앞 베기(기본 적과 보스).</summary>
        Slash,
        /// <summary>보스의 주변 내려찍기.</summary>
        Slam
    }

    /// <summary>전투 계층이 가진 적 하나. 좌표는 그 방 기준 정수(1칸 = 1000).</summary>
    public sealed class CombatEnemy
    {
        public string Id;
        public bool IsBoss;
        /// <summary>데이터 표의 몬스터 종류(enemy_basic, boss).</summary>
        public EnemyData Data;
        public string RoomId;
        public int SpawnX;
        public int SpawnY;
        public int X;
        public int Y;
        public int Hp;
        public int MaxHp;
        public EnemyState State;
        /// <summary>지금 상태에 남은 틱(대기/추적은 0).</summary>
        public int StateTicks;
        /// <summary>바라보는 방향(-1..1). 예고를 시작할 때 고정된다.</summary>
        public int FaceX;
        public int FaceY = 1;
        public EnemyAttack Attack;
        /// <summary>이번 타격이 이미 맞혔는가(한 번 타격에 한 번).</summary>
        public bool StrikeLanded;
        /// <summary>맞아서 미끄러지는 중이면 Active(docs/specs/_archive/m6-7-knockback-slide.md).</summary>
        public readonly Slide Slide = new Slide();
        public int FlashTicks;
        /// <summary>보스가 쓰러진 뒤 출현 칸에 남은 징표가 보이는가(밟으면 사라진다).</summary>
        public bool TokenVisible;
        /// <summary>이번 틱에 움직였는가(걷기 동작용).</summary>
        public bool Walking;

        public bool Alive { get { return Hp > 0; } }

        public int Radius { get { return IsBoss ? CombatTuning.BossRadius : CombatTuning.EnemyRadius; } }
    }

    public enum CombatEventType
    {
        /// <summary>플레이어가 휘두르기 시작했다.</summary>
        Swing,
        /// <summary>플레이어가 적을 맞혔다(EnemyId).</summary>
        EnemyHit,
        /// <summary>적이 쓰러졌다(EnemyId). 보스면 징표가 생긴다.</summary>
        EnemyKilled,
        /// <summary>적이 예고를 시작했다(EnemyId, Attack).</summary>
        Telegraph,
        /// <summary>적이 타격했다(EnemyId, Attack). 맞았는지는 PlayerHurt로 따로 온다.</summary>
        Strike,
        /// <summary>플레이어가 맞았다(EnemyId, Amount).</summary>
        PlayerHurt,
        /// <summary>플레이어 체력이 0이 됐다(사망 화면 시작).</summary>
        PlayerDied,
        /// <summary>사망 뒤 던전 처음부터 다시 시작했다.</summary>
        Restarted,
        /// <summary>보스 징표를 밟아 사라졌다(EnemyId).</summary>
        TokenTaken,
        /// <summary>방이 바뀌어 그 방의 살아 있는 적이 출현 위치와 체력으로 돌아갔다(RoomId).</summary>
        RoomEntered
    }

    public sealed class CombatEvent
    {
        public CombatEventType Type;
        public string EnemyId;
        public string RoomId;
        public EnemyAttack Attack;
        public int Amount;
    }
}
