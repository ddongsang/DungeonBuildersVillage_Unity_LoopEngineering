using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon.Play;

namespace DBV.Core.Dungeon.Combat
{
    /// <summary>
    /// 실시간 전투 (docs/specs/_archive/combat-and-look.md §4.2, §4.3). 자유 이동(PlayerMotion)과 같은 틱에 돌고, 적의 생사는 여기서만 가진다.
    /// 결정적: 고정 틱, 정수 좌표, 난수는 IRandom만. 같은 시드와 입력열이면 같은 결과.
    /// 칸 규칙(DungeonSession)의 "적 칸에 들어가면 처치"는 그대로 두고 화면은 이 계층의 생사를 따른다.
    /// </summary>
    public sealed class CombatSession
    {
        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { -1, 0, 1, 0 };

        private readonly DungeonSession _session;
        private readonly PlayerMotion _motion;
        private readonly IRandom _random;
        private readonly CombatDataTable _data;
        private readonly List<CombatEnemy> _enemies = new List<CombatEnemy>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();
        private readonly HashSet<string> _hitThisSwing = new HashSet<string>();
        private readonly bool _goalIsBoss;
        private readonly string _goalRoom;
        private readonly int _goalX;
        private readonly int _goalY;
        private int[] _dist = new int[0];
        private readonly Queue<int> _queue = new Queue<int>();
        private string _lastRoom;
        private int _swingTicks;
        private int _cooldownTicks;
        private int _invulnerableTicks;
        private readonly Slide _slide = new Slide();
        private readonly Dictionary<string, string[]> _tilesByRoom = new Dictionary<string, string[]>();
        private int _deathTicks;

        public CombatSession(DungeonSession session, PlayerMotion motion, IRandom random, CombatDataTable data)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            if (motion == null)
            {
                throw new ArgumentNullException("motion");
            }

            if (data == null)
            {
                throw new ArgumentNullException("data");
            }

            if (random == null)
            {
                throw new ArgumentNullException("random");
            }

            _session = session;
            _motion = motion;
            _random = random;
            _data = data;
            DungeonData d = session.Dungeon;
            foreach (RoomData tileRoom in d.Rooms)
            {
                _tilesByRoom[tileRoom.Id] = tileRoom.Tiles.ToArray();
            }

            TerrainOf = DefaultTerrainOf;
            foreach (RoomData room in d.Rooms)
            {
                foreach (EntityData e in room.Entities)
                {
                    if (e.Type != EntityType.EnemyBasic && e.Type != EntityType.Boss)
                    {
                        continue;
                    }

                    bool boss = e.Type == EntityType.Boss;
                    _enemies.Add(new CombatEnemy
                    {
                        Id = e.Id,
                        IsBoss = boss,
                        Data = data.GetEnemy(boss ? CombatDataTable.BossId : CombatDataTable.EnemyBasicId),
                        RoomId = room.Id,
                        SpawnX = e.Pos.X,
                        SpawnY = e.Pos.Y,
                        MaxHp = boss ? CombatTuning.BossHp : CombatTuning.EnemyHp
                    });
                }
            }

            _goalIsBoss = d.Goal.Type == GoalType.Boss;
            _goalRoom = d.Goal.Room;
            _goalX = d.Goal.Pos.X;
            _goalY = d.Goal.Pos.Y;
            _motion.ExtraBlocked = GoalBlocked;
            _motion.BodyBlocked = PlayerBodyBlocked;
            ResetAll();
        }

        public int PlayerHp { get; private set; }

        public int PlayerMaxHp { get { return CombatTuning.PlayerHp; } }

        /// <summary>체력이 0이 되어 사망 화면 중이다. DeathTicksLeft가 0이 되면 던전 처음부터 다시 시작한다.</summary>
        public bool PlayerDead { get; private set; }

        public int DeathTicksLeft { get { return _deathTicks; } }

        public bool Invulnerable { get { return _invulnerableTicks > 0; } }

        public int InvulnerableTicksLeft { get { return _invulnerableTicks; } }

        /// <summary>휘두름 판정이 살아 있다.</summary>
        public bool Swinging { get { return _swingTicks > 0; } }

        /// <summary>휘두름에 남은 틱(동작 진행 표시용).</summary>
        public int SwingTicksLeft { get { return _swingTicks; } }

        public int SwingFaceX { get; private set; }

        public int SwingFaceY { get; private set; }

        /// <summary>넉백 중(입력은 그대로 받고 밀림이 더해진다, §11.3).</summary>
        public bool KnockedBack { get { return _slide.Active; } }

        /// <summary>
        /// 칸의 지형 id를 돌려주는 조회(docs/specs/_archive/m6-7-knockback-slide.md §4.5). 기본은 던전 타일과 TileLegend.TerrainIdOf이고, 시험과
        /// 임시 "지면" 토글이 바꿔 끼운다. 인자는 방 id와 칸 좌표.
        /// </summary>
        public Func<string, int, int, string> TerrainOf { get; set; }

        private string DefaultTerrainOf(string roomId, int cellX, int cellY)
        {
            return TileLegend.TerrainIdOf(_tilesByRoom[roomId][cellY][cellX]);
        }

        /// <summary>
        /// 비교용 넉백 스위치(docs/specs/_archive/m6-7-combat-feel.md §4.4). 기본은 모두 켜짐. 끄면 밀려나는 거리만 0이고
        /// 경직, 무적 틱은 그대로다.
        /// </summary>
        public bool EnemyKnockback { get; set; } = true;

        public bool PlayerKnockbackFromEnemy { get; set; } = true;

        public bool PlayerKnockbackFromBossSlash { get; set; } = true;

        public bool PlayerKnockbackFromBossSlam { get; set; } = true;

        /// <summary>모든 방의 적(방 id는 CombatEnemy.RoomId). 현재 방의 적만 움직인다.</summary>
        public IReadOnlyList<CombatEnemy> Enemies { get { return _enemies; } }

        /// <summary>살아 있는 보스가 있는가(목표가 보스면 그동안 목표 칸에 들어갈 수 없다).</summary>
        public bool AnyBossAlive
        {
            get
            {
                foreach (CombatEnemy e in _enemies)
                {
                    if (e.IsBoss && e.Alive)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public CombatEnemy Find(string id)
        {
            foreach (CombatEnemy e in _enemies)
            {
                if (e.Id == id)
                {
                    return e;
                }
            }

            return null;
        }

        /// <summary>
        /// 한 틱 진행: 공격 시작 → 이동(넉백 중이면 밀려남) → 방 변경 → 휘두름 적중 → 적 → 징표.
        /// 칸이 바뀐 결과는 PlayerMotion.Events에 있다. 반환 목록은 다음 Tick 때 재사용된다.
        /// </summary>
        public List<CombatEvent> Tick(int inputX, int inputY, bool attack)
        {
            _events.Clear();
            if (PlayerDead)
            {
                _motion.Tick(0, 0);
                _deathTicks--;
                if (_deathTicks <= 0)
                {
                    Restart();
                }

                return _events;
            }

            if (attack && _cooldownTicks == 0 && !_motion.IsFollowing)
            {
                _swingTicks = CombatTuning.SwingTicks;
                _cooldownTicks = CombatTuning.AttackCooldownTicks;
                SwingFaceX = _motion.FacingX;
                SwingFaceY = _motion.FacingY;
                _hitThisSwing.Clear();
                Emit(CombatEventType.Swing, null);
            }

            // 미끄러지는 동안(docs/specs/_archive/m6-7-knockback-slide.md §4.1, §4.2): 입력은 서 있는 칸의 접지력 비율만 먹고, 슬라이드는 같은 칸의
            // 마찰로 느려진다. 반대 입력은 그 틱의 슬라이드 이동량까지만 깎는다(끌려가지 않는다).
            TerrainData ground = null;
            if (_slide.Active)
            {
                ground = _data.GetTerrain(TerrainOf(_session.RoomId, _motion.CenterCellX, _motion.CenterCellY));
            }

            int beforeX = _motion.X, beforeY = _motion.Y;
            _motion.Tick(inputX, inputY, ground == null ? 1000 : ground.TractionPermille);
            if (ground != null)
            {
                int inputDx = _motion.X - beforeX, inputDy = _motion.Y - beforeY;
                if (Math.Abs(inputDx) > PlayTuning.PlayerSpeed || Math.Abs(inputDy) > PlayTuning.PlayerSpeed)
                {
                    _slide.Stop(); // 링크로 순간이동했다(입력 한 틱 이동보다 크게 움직임): 보정하지 않고 슬라이드를 끝낸다.
                }

                int step = _slide.Step(ground.FrictionPermille);
                int dx = _slide.DirX * step, dy = _slide.DirY * step;
                if (_slide.DirX != 0 && _slide.DirX * inputDx + step < 0)
                {
                    dx = _slide.DirX * (step - (_slide.DirX * inputDx + step));
                }

                if (_slide.DirY != 0 && _slide.DirY * inputDy + step < 0)
                {
                    dy = _slide.DirY * (step - (_slide.DirY * inputDy + step));
                }

                int slideFromX = _motion.X, slideFromY = _motion.Y;
                _motion.Displace(dx, dy);
                if (Math.Abs(_motion.X - slideFromX) < Math.Abs(dx) || Math.Abs(_motion.Y - slideFromY) < Math.Abs(dy))
                {
                    _slide.Stop(); // 벽에 막히면 그 자리에서 멈춘다.
                }
            }

            if (_session.RoomId != _lastRoom)
            {
                _lastRoom = _session.RoomId;
                ResetRoom(_lastRoom);
                _swingTicks = 0;
                _events.Add(new CombatEvent { Type = CombatEventType.RoomEntered, RoomId = _lastRoom });
            }

            if (_swingTicks > 0)
            {
                foreach (CombatEnemy e in _enemies)
                {
                    if (e.RoomId == _lastRoom && e.Alive && !_hitThisSwing.Contains(e.Id) &&
                        InBox(_motion.X, _motion.Y, SwingFaceX, SwingFaceY, e.X, e.Y, CombatTuning.PlayerReach, CombatTuning.PlayerSwingHalfWidth, e.Radius) &&
                        LineOfSight(_motion.X, _motion.Y, e.X, e.Y))
                    {
                        _hitThisSwing.Add(e.Id);
                        Damage(e, CombatTuning.PlayerDamage);
                    }
                }
            }

            BuildDistances();
            foreach (CombatEnemy e in _enemies)
            {
                if (e.RoomId == _lastRoom && e.Alive && !PlayerDead)
                {
                    UpdateEnemy(e);
                }
            }

            foreach (CombatEnemy e in _enemies)
            {
                if (e.RoomId == _lastRoom && e.Alive)
                {
                    Unstick(e);
                }
            }

            foreach (CombatEnemy e in _enemies)
            {
                if (e.IsBoss && e.TokenVisible && e.RoomId == _session.RoomId && _session.X == e.SpawnX && _session.Y == e.SpawnY)
                {
                    e.TokenVisible = false;
                    Emit(CombatEventType.TokenTaken, e.Id);
                }
            }

            if (_swingTicks > 0) _swingTicks--;
            if (_cooldownTicks > 0) _cooldownTicks--;
            if (_invulnerableTicks > 0) _invulnerableTicks--;
            return _events;
        }

        /// <summary>던전 처음부터 다시: 칸 규칙, 이동, 체력, 모든 적(죽은 적 포함)을 처음으로.</summary>
        public void Restart()
        {
            _session.Restart();
            _motion.Reset();
            ResetAll();
            Emit(CombatEventType.Restarted, null);
        }

        private void ResetAll()
        {
            PlayerHp = CombatTuning.PlayerHp;
            PlayerDead = false;
            _deathTicks = 0;
            _swingTicks = 0;
            _cooldownTicks = 0;
            _invulnerableTicks = 0;
            _slide.Stop();
            SwingFaceX = 0;
            SwingFaceY = 1;
            foreach (CombatEnemy e in _enemies)
            {
                e.Hp = e.MaxHp;
                e.TokenVisible = false;
                Respawn(e);
            }

            _lastRoom = _session.RoomId;
        }

        private void ResetRoom(string roomId)
        {
            foreach (CombatEnemy e in _enemies)
            {
                if (e.RoomId == roomId && e.Alive)
                {
                    e.Hp = e.MaxHp;
                    Respawn(e);
                }
            }
        }

        private void Respawn(CombatEnemy e)
        {
            e.X = PlayTuning.CenterOf(e.SpawnX);
            e.Y = PlayTuning.CenterOf(e.SpawnY);
            e.State = e.Alive ? EnemyState.Idle : EnemyState.Dead;
            e.StateTicks = 0;
            e.Attack = EnemyAttack.None;
            e.FaceX = 0;
            e.FaceY = 1;
            e.Slide.Stop();
            e.FlashTicks = 0;
            e.StrikeLanded = false;
            e.Walking = false;
        }

        private void Emit(CombatEventType type, string enemyId)
        {
            _events.Add(new CombatEvent { Type = type, EnemyId = enemyId });
        }

        private bool GoalBlocked(int x, int y)
        {
            return _goalIsBoss && x == _goalX && y == _goalY && _session.RoomId == _goalRoom && AnyBossAlive;
        }

        // ---- 적중 ----

        private void Damage(CombatEnemy e, int amount)
        {
            e.Hp = Math.Max(0, e.Hp - amount);
            e.FlashTicks = CombatTuning.HitFlashTicks;
            _events.Add(new CombatEvent { Type = CombatEventType.EnemyHit, EnemyId = e.Id, Amount = amount });
            if (!e.Alive)
            {
                e.State = EnemyState.Dead;
                e.Attack = EnemyAttack.None;
                e.Slide.Stop();
                e.Walking = false;
                if (e.IsBoss)
                {
                    e.TokenVisible = true;
                }

                Emit(CombatEventType.EnemyKilled, e.Id);
                return;
            }

            if (!e.Data.Pushable)
            {
                return; // 밀리지 않는 몬스터(보스)는 예고도 끊기지 않는다.
            }

            AttackData hit = _data.PlayerBasicAttack;
            int fx, fy;
            Facing8(e.X - _motion.X, e.Y - _motion.Y, out fx, out fy);
            if (EnemyKnockback)
            {
                e.Slide.Start(hit, fx, fy);
            }
            else
            {
                e.Slide.Stop();
            }

            e.State = EnemyState.Stagger; // 예고 중이었으면 여기서 끊긴다.
            e.StateTicks = CombatTuning.EnemyStaggerTicks;
            e.Attack = EnemyAttack.None;
        }

        private void HurtPlayer(CombatEnemy from, int amount)
        {
            if (PlayerDead || _invulnerableTicks > 0)
            {
                return;
            }

            PlayerHp = Math.Max(0, PlayerHp - amount);
            _invulnerableTicks = CombatTuning.InvulnerableTicks;
            int fx, fy;
            Facing8(_motion.X - from.X, _motion.Y - from.Y, out fx, out fy);
            if (fx == 0 && fy == 0)
            {
                fx = from.FaceX; // 같은 자리면 공격 방향으로 밀린다.
                fy = from.FaceY;
            }

            AttackData hit = from.Attack == EnemyAttack.Slam ? _data.SlamOf(from.Data) : _data.SlashOf(from.Data);
            bool knock = !from.IsBoss ? PlayerKnockbackFromEnemy
                : from.Attack == EnemyAttack.Slam ? PlayerKnockbackFromBossSlam : PlayerKnockbackFromBossSlash;
            if (knock)
            {
                _slide.Start(hit, fx, fy);
            }
            else
            {
                _slide.Stop();
            }

            _events.Add(new CombatEvent { Type = CombatEventType.PlayerHurt, EnemyId = from.Id, Amount = amount });
            if (PlayerHp == 0)
            {
                PlayerDead = true;
                _deathTicks = CombatTuning.DeathTicks;
                _swingTicks = 0;
                _slide.Stop();
                Emit(CombatEventType.PlayerDied, null);
            }
        }

        // ---- 적 상태기계: 대기 → 추적 → 예고 → 타격 → 쉼 ----

        private void UpdateEnemy(CombatEnemy e)
        {
            e.Walking = false;
            if (e.FlashTicks > 0)
            {
                e.FlashTicks--;
            }

            if (e.Slide.Active)
            {
                // 몬스터도 같은 곡선으로 미끄러진다. 서 있는 칸의 지형이 매 틱 감속을 정한다.
                TerrainData ground = _data.GetTerrain(TerrainOf(e.RoomId, PlayTuning.CellOf(e.X), PlayTuning.CellOf(e.Y)));
                int step = e.Slide.Step(ground.FrictionPermille);
                int dx = e.Slide.DirX * step, dy = e.Slide.DirY * step;
                int fromX = e.X, fromY = e.Y;
                MoveEnemy(e, dx, dy);
                if (Math.Abs(e.X - fromX) < Math.Abs(dx) || Math.Abs(e.Y - fromY) < Math.Abs(dy))
                {
                    e.Slide.Stop();
                }
            }

            switch (e.State)
            {
                case EnemyState.Idle:
                    if (Detects(e))
                    {
                        e.State = EnemyState.Chase;
                    }

                    break;
                case EnemyState.Chase:
                    if (CanStartAttack(e))
                    {
                        BeginTelegraph(e);
                    }
                    else
                    {
                        StepTowardPlayer(e);
                    }

                    break;
                case EnemyState.Telegraph:
                    e.StateTicks--;
                    if (e.StateTicks <= 0)
                    {
                        e.State = EnemyState.Strike;
                        e.StateTicks = CombatTuning.StrikeTicks;
                        e.StrikeLanded = false;
                        _events.Add(new CombatEvent { Type = CombatEventType.Strike, EnemyId = e.Id, Attack = e.Attack });
                        Strike(e);
                    }

                    break;
                case EnemyState.Strike:
                    Strike(e);
                    break;
                case EnemyState.Rest:
                case EnemyState.Stagger:
                    e.StateTicks--;
                    if (e.StateTicks <= 0)
                    {
                        e.State = EnemyState.Chase;
                        e.Attack = EnemyAttack.None;
                    }

                    break;
            }
        }

        private void Strike(CombatEnemy e)
        {
            if (!e.StrikeLanded && StrikeReaches(e))
            {
                e.StrikeLanded = true;
                HurtPlayer(e, e.Attack == EnemyAttack.Slam ? CombatTuning.BossSlamDamage : (e.IsBoss ? CombatTuning.BossSlashDamage : CombatTuning.EnemyDamage));
            }

            e.StateTicks--;
            if (e.StateTicks <= 0 && e.State == EnemyState.Strike)
            {
                e.State = EnemyState.Rest;
                e.StateTicks = e.IsBoss ? CombatTuning.BossRestTicks : CombatTuning.EnemyRestTicks;
            }
        }

        private bool StrikeReaches(CombatEnemy e)
        {
            int pr = PlayTuning.PlayerRadius;
            if (e.Attack == EnemyAttack.Slam)
            {
                long dx = _motion.X - e.X, dy = _motion.Y - e.Y;
                long r = CombatTuning.BossSlamRadius + pr;
                return dx * dx + dy * dy <= r * r && LineOfSight(e.X, e.Y, _motion.X, _motion.Y);
            }

            int reach = e.IsBoss ? CombatTuning.BossSlashReach : CombatTuning.EnemyStrikeReach;
            int half = e.IsBoss ? CombatTuning.BossSlashHalfWidth : CombatTuning.EnemyStrikeHalfWidth;
            return InBox(e.X, e.Y, e.FaceX, e.FaceY, _motion.X, _motion.Y, reach, half, pr) && LineOfSight(e.X, e.Y, _motion.X, _motion.Y);
        }

        private bool Detects(CombatEnemy e)
        {
            long dx = _motion.X - e.X, dy = _motion.Y - e.Y;
            long r = CombatTuning.EnemyDetect;
            return dx * dx + dy * dy <= r * r;
        }

        private bool CanStartAttack(CombatEnemy e)
        {
            int start = e.IsBoss ? CombatTuning.BossAttackStart : CombatTuning.EnemyAttackStart;
            return Math.Abs(_motion.X - e.X) <= start && Math.Abs(_motion.Y - e.Y) <= start && LineOfSight(e.X, e.Y, _motion.X, _motion.Y);
        }

        private void BeginTelegraph(CombatEnemy e)
        {
            int fx, fy;
            Facing8(_motion.X - e.X, _motion.Y - e.Y, out fx, out fy);
            if (fx != 0 || fy != 0)
            {
                e.FaceX = fx;
                e.FaceY = fy;
            }

            int ticks;
            if (e.IsBoss)
            {
                // 내려찍기는 데이터가 허용할 때만 고른다(SlamAttackId가 None이면 베기만, 난수도 쓰지 않는다).
                e.Attack = !e.Data.HasSlam || _random.NextInt(0, 2) == 0 ? EnemyAttack.Slash : EnemyAttack.Slam;
                ticks = e.Attack == EnemyAttack.Slam ? CombatTuning.BossSlamTelegraphTicks : CombatTuning.BossSlashTelegraphTicks;
            }
            else
            {
                e.Attack = EnemyAttack.Slash;
                ticks = CombatTuning.EnemyTelegraphTicks;
            }

            e.State = EnemyState.Telegraph;
            e.StateTicks = ticks;
            _events.Add(new CombatEvent { Type = CombatEventType.Telegraph, EnemyId = e.Id, Attack = e.Attack });
        }

        /// <summary>플레이어의 칸에서 시작한 칸 BFS 거리(현재 방, 적이 지나갈 수 있는 칸만, 이웃 순서 위/오른쪽/아래/왼쪽).</summary>
        private void BuildDistances()
        {
            int w = _session.RoomWidth, h = _session.RoomHeight;
            if (_dist.Length != w * h)
            {
                _dist = new int[w * h];
            }

            for (int i = 0; i < _dist.Length; i++)
            {
                _dist[i] = -1;
            }

            int start = _session.Y * w + _session.X;
            _dist[start] = 0;
            _queue.Clear();
            _queue.Enqueue(start);
            while (_queue.Count > 0)
            {
                int c = _queue.Dequeue();
                int cx = c % w, cy = c / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + Dx[d], ny = cy + Dy[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || _dist[ny * w + nx] >= 0 || !EnemyOpen(nx, ny))
                    {
                        continue;
                    }

                    _dist[ny * w + nx] = _dist[c] + 1;
                    _queue.Enqueue(ny * w + nx);
                }
            }
        }

        private void StepTowardPlayer(CombatEnemy e)
        {
            int speed = e.IsBoss ? CombatTuning.BossSpeed : CombatTuning.EnemySpeed;
            int w = _session.RoomWidth;
            int ex = PlayTuning.CellOf(e.X), ey = PlayTuning.CellOf(e.Y);
            int tx, ty;
            int here = ex >= 0 && ey >= 0 && ex < w && ey < _session.RoomHeight ? _dist[ey * w + ex] : -1;
            if (here < 0)
            {
                return; // 닿을 길이 없다.
            }

            if (here <= 1)
            {
                tx = _motion.X;
                ty = _motion.Y;
            }
            else
            {
                tx = e.X;
                ty = e.Y;
                for (int d = 0; d < 4; d++)
                {
                    int nx = ex + Dx[d], ny = ey + Dy[d];
                    if (nx >= 0 && ny >= 0 && nx < w && ny < _session.RoomHeight && _dist[ny * w + nx] == here - 1)
                    {
                        tx = PlayTuning.CenterOf(nx);
                        ty = PlayTuning.CenterOf(ny);
                        break;
                    }
                }
            }

            int mx = Math.Max(-speed, Math.Min(speed, tx - e.X));
            int my = Math.Max(-speed, Math.Min(speed, ty - e.Y));
            int fx, fy;
            Facing8(mx, my, out fx, out fy);
            if (fx != 0 || fy != 0)
            {
                e.FaceX = fx;
                e.FaceY = fy;
            }

            int bx = e.X, by = e.Y;
            MoveEnemy(e, mx, my);
            e.Walking = e.X != bx || e.Y != by;
        }

        private bool EnemyOpen(int cx, int cy)
        {
            return _session.IsOpenCell(cx, cy);
        }

        /// <summary>적의 몸을 축별로 움직인다(앞 가장자리가 새 칸에 들어갈 때 열린 칸인지 보고, 플레이어 몸을 뚫지 않는다).</summary>
        private void MoveEnemy(CombatEnemy e, int dx, int dy)
        {
            int nx = MoveAxis(e.X, e.Y, dx, e.Radius, true);
            e.X = LimitByPlayer(e, e.X, e.Y, nx, true);
            int ny = MoveAxis(e.Y, e.X, dy, e.Radius, false);
            e.Y = LimitByPlayer(e, e.Y, e.X, ny, false);
        }

        // ---- 몸 충돌: 적과 플레이어는 겹치거나 뚫고 지나가지 않는다(사용자 지시 2026-12-17) ----

        /// <summary>
        /// 원 두 개(중심 거리 &lt; 반지름 합)가 겹치는 쪽으로 더 가까워지는 이동인가. 이미 겹쳐 있으면(방에 다시 들어와 출현 위치가 겹친 경우 등)
        /// 멀어지는 이동만 허용한다. 한 틱 이동량은 반지름 합보다 훨씬 작으므로 뚫고 지나갈 수 없다.
        /// </summary>
        public static bool Pushes(int fromX, int fromY, int toX, int toY, int otherX, int otherY, int sumRadius)
        {
            long nx = toX - otherX, ny = toY - otherY;
            long nd = nx * nx + ny * ny;
            long sum = sumRadius;
            if (nd >= sum * sum)
            {
                return false;
            }

            long ox = fromX - otherX, oy = fromY - otherY;
            return nd < ox * ox + oy * oy || (nd == 0 && ox == 0 && oy == 0);
        }

        private bool PlayerBodyBlocked(int fromX, int fromY, int toX, int toY)
        {
            string room = _session.RoomId;
            foreach (CombatEnemy e in _enemies)
            {
                if (e.Alive && e.RoomId == room && Pushes(fromX, fromY, toX, toY, e.X, e.Y, PlayTuning.PlayerRadius + e.Radius))
                {
                    return true;
                }
            }

            return false;
        }

        private int LimitByPlayer(CombatEnemy e, int pos, int other, int target, bool xAxis)
        {
            if (PlayerDead || e.RoomId != _session.RoomId)
            {
                return target;
            }

            int sum = PlayTuning.PlayerRadius + e.Radius;
            int step = target - pos;
            for (int i = 0; i < 6 && step != 0; i++)
            {
                int to = pos + step;
                bool blocked = xAxis
                    ? Pushes(pos, other, to, other, _motion.X, _motion.Y, sum)
                    : Pushes(other, pos, other, to, _motion.X, _motion.Y, sum);
                if (!blocked)
                {
                    return to;
                }

                step /= 2;
            }

            return pos;
        }

        private int MoveAxis(int pos, int other, int delta, int r, bool xAxis)
        {
            if (delta == 0)
            {
                return pos;
            }

            int sign = delta > 0 ? 1 : -1;
            int oldLead = pos + sign * r;
            int oldCol = PlayTuning.CellOf(oldLead);
            int newCol = PlayTuning.CellOf(oldLead + delta);
            if (newCol == oldCol)
            {
                return pos + delta;
            }

            int lo = PlayTuning.CellOf(other - r), hi = PlayTuning.CellOf(other + r);
            for (int k = lo; k <= hi; k++)
            {
                if (!EnemyOpen(xAxis ? newCol : k, xAxis ? k : newCol))
                {
                    return sign > 0 ? newCol * PlayTuning.CellUnits - 1 - r : oldCol * PlayTuning.CellUnits + r;
                }
            }

            return pos + delta;
        }

        /// <summary>블록이 밀려 오거나 되돌아와 적의 중심이 막힌 칸에 들면 가장 가까운 열린 칸 중심으로 옮긴다(결정적 BFS).</summary>
        private void Unstick(CombatEnemy e)
        {
            int cx = PlayTuning.CellOf(e.X), cy = PlayTuning.CellOf(e.Y);
            if (EnemyOpen(cx, cy))
            {
                return;
            }

            int w = _session.RoomWidth, h = _session.RoomHeight;
            var seen = new bool[w * h];
            var q = new Queue<int>();
            cx = Math.Max(0, Math.Min(w - 1, cx));
            cy = Math.Max(0, Math.Min(h - 1, cy));
            seen[cy * w + cx] = true;
            q.Enqueue(cy * w + cx);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                int x = c % w, y = c / w;
                if (EnemyOpen(x, y))
                {
                    e.X = PlayTuning.CenterOf(x);
                    e.Y = PlayTuning.CenterOf(y);
                    return;
                }

                for (int d = 0; d < 4; d++)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && !seen[ny * w + nx])
                    {
                        seen[ny * w + nx] = true;
                        q.Enqueue(ny * w + nx);
                    }
                }
            }
        }

        // ---- 기하 ----

        /// <summary>벽, 문, 블록 너머가 아닌가: 선분 위 점들의 칸이 모두 열려 있고 모서리 틈으로 지나가지 않는다.</summary>
        public bool LineOfSight(int x0, int y0, int x1, int y1)
        {
            long dx = x1 - x0, dy = y1 - y0;
            int n = (int)(Math.Max(Math.Abs(dx), Math.Abs(dy)) / 50) + 1;
            int pcx = PlayTuning.CellOf(x0), pcy = PlayTuning.CellOf(y0);
            for (int i = 1; i <= n; i++)
            {
                int x = (int)(x0 + dx * i / n);
                int y = (int)(y0 + dy * i / n);
                int cx = PlayTuning.CellOf(x), cy = PlayTuning.CellOf(y);
                if (cx == pcx && cy == pcy)
                {
                    continue;
                }

                if (!SightOpen(cx, cy))
                {
                    return false;
                }

                if (cx != pcx && cy != pcy && !SightOpen(cx, pcy) && !SightOpen(pcx, cy))
                {
                    return false;
                }

                pcx = cx;
                pcy = cy;
            }

            return true;
        }

        private bool SightOpen(int cx, int cy)
        {
            return (cx == _session.X && cy == _session.Y) || _session.IsOpenCell(cx, cy);
        }

        /// <summary>a에서 (fx, fy) 방향(8방향) 앞 상자 안에 반지름 tr인 대상이 걸치는가.</summary>
        public static bool InBox(int ax, int ay, int fx, int fy, int tx, int ty, int reach, int halfWidth, int tr)
        {
            if (fx == 0 && fy == 0)
            {
                return false;
            }

            long rx = tx - ax, ry = ty - ay;
            long along = rx * fx + ry * fy;
            long perp = Math.Abs(rx * fy - ry * fx);
            if (fx != 0 && fy != 0)
            {
                along = along * PlayTuning.DiagonalPermille / 1000;
                perp = perp * PlayTuning.DiagonalPermille / 1000;
            }

            return along >= -tr && along <= reach + tr && perp <= halfWidth + tr;
        }

        /// <summary>벡터를 8방향(-1..1)으로. 0 벡터면 (0, 0).</summary>
        public static void Facing8(long dx, long dy, out int fx, out int fy)
        {
            long ax = Math.Abs(dx), ay = Math.Abs(dy);
            fx = ax * 12 >= ay * 5 ? Math.Sign(dx) : 0;
            fy = ay * 12 >= ax * 5 ? Math.Sign(dy) : 0;
        }

        // ---- 시험용 ----

        /// <summary>시험용: 적에게 바로 피해를 준다(휘두름 판정 없이).</summary>
        internal void DamageForTest(string id, int amount)
        {
            Damage(Find(id), amount);
        }

        /// <summary>시험용: 그 적이 지금 자리에서 플레이어를 바로 때린 것으로 한다(예고와 타격 판정 없이, 방향은 적 위치 기준).</summary>
        internal void HurtPlayerForTest(string id, int amount)
        {
            HurtPlayer(Find(id), amount);
        }

        /// <summary>시험용: 플레이어 체력을 정한다.</summary>
        internal void SetPlayerHpForTest(int hp)
        {
            PlayerHp = hp;
        }
    }
}
