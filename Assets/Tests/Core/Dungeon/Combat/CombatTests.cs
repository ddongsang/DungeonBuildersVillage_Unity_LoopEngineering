using System.Collections.Generic;
using System.Linq;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using DBV.Core.Tests.Dungeon.Play;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Combat
{
    /// <summary>docs/specs/_archive/combat-and-look.md §6 전투와 불변식, §4.3 연결, §8-1(적은 블록 밀기와 링크 도착을 막지 않는다).</summary>
    public class CombatTests
    {
        private sealed class Rig
        {
            public DungeonSession S;
            public PlayerMotion M;
            public CombatSession C;
            public int TickCount;

            public List<CombatEvent> Tick(int x, int y, bool attack = false)
            {
                List<CombatEvent> events = C.Tick(x, y, attack);
                TickCount++;
                AssertInvariants(this, "tick " + TickCount);
                return events;
            }

            public List<CombatEvent> Run(int ticks, int x = 0, int y = 0)
            {
                var all = new List<CombatEvent>();
                for (int i = 0; i < ticks; i++)
                {
                    all.AddRange(Tick(x, y));
                }

                return all;
            }
        }

        private static DungeonData Build(string[] tiles, int sx, int sy, int gx, int gy, string goalType, params string[] entities)
        {
            var sb = new StringBuilder();
            sb.Append("{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[{\"id\":\"r1\",");
            sb.Append("\"size\":{\"w\":").Append(tiles[0].Length).Append(",\"h\":").Append(tiles.Length).Append("},\"tiles\":[");
            sb.Append(string.Join(",", tiles.Select(t => "\"" + t + "\"")));
            sb.Append("],\"entities\":[").Append(string.Join(",", entities)).Append("]}],\"links\":[],");
            sb.Append("\"start\":{\"room\":\"r1\",\"pos\":[").Append(sx).Append(',').Append(sy).Append("]},");
            sb.Append("\"goal\":{\"room\":\"r1\",\"pos\":[").Append(gx).Append(',').Append(gy).Append("],\"type\":\"").Append(goalType).Append("\"}}");
            return Load(sb.ToString());
        }

        private static DungeonData Load(string json)
        {
            DungeonLoadResult r = DungeonLoader.Load(json);
            Assert.IsTrue(r.Success, string.Join("; ", r.ReadErrors.Select(e => e.ToString())) + string.Join("; ", r.ValidationErrors.Select(e => e.ToString())));
            return r.Data;
        }

        private static string E(string id, string type, int x, int y, string extra = "")
        {
            return PlayerMotionTests.Entity(id, type, x, y, extra);
        }

        private static Rig Make(DungeonData d, ulong seed = 1, CombatDataTable table = null)
        {
            DungeonSession s = PlayerMotionTests.Session(d);
            var m = new PlayerMotion(s);
            return new Rig { S = s, M = m, C = new CombatSession(s, m, new SplitMixRandom(seed), table ?? CombatTestData.Table()) };
        }

        /// <summary>불변식(§6): 플레이어와 현재 방 적의 중심은 지나갈 수 있는 칸 안, 체력은 0 이상.</summary>
        private static void AssertInvariants(Rig r, string where)
        {
            PlayerMotionTests.AssertInvariant(r.S, r.M, where);
            Assert.GreaterOrEqual(r.C.PlayerHp, 0, where);
            foreach (CombatEnemy e in r.C.Enemies)
            {
                Assert.GreaterOrEqual(e.Hp, 0, where);
                if (e.RoomId == r.S.RoomId && e.Alive)
                {
                    Assert.IsTrue(r.S.IsOpenCell(PlayTuning.CellOf(e.X), PlayTuning.CellOf(e.Y)), where + ": enemy " + e.Id + " center in a blocked cell");
                    long dx = r.M.X - e.X, dy = r.M.Y - e.Y;
                    long sum = PlayTuning.PlayerRadius + e.Radius;
                    Assert.GreaterOrEqual(dx * dx + dy * dy, sum * sum, where + ": the player and " + e.Id + " overlap");
                }
            }
        }

        private static readonly string[] Open = { "#########", "#.......#", "#.......#", "#.......#", "#########" };

        [Test]
        public void Enemies_NeverStrikeWithoutAFullTelegraph()
        {
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", "enemy_basic", 4, 1), E("e2", "enemy_basic", 4, 3)));
            var telegraphAt = new Dictionary<string, int>();
            var strikeAt = new Dictionary<string, int>();
            int strikes = 0, hurts = 0;
            for (int t = 0; t < 600; t++)
            {
                foreach (CombatEvent e in r.Tick(0, 0))
                {
                    if (e.Type == CombatEventType.Telegraph)
                    {
                        telegraphAt[e.EnemyId] = t;
                    }
                    else if (e.Type == CombatEventType.Strike)
                    {
                        Assert.IsTrue(telegraphAt.ContainsKey(e.EnemyId), "strike with no telegraph");
                        Assert.AreEqual(CombatTuning.EnemyTelegraphTicks, t - telegraphAt[e.EnemyId], "the telegraph ran its full length");
                        telegraphAt.Remove(e.EnemyId);
                        strikeAt[e.EnemyId] = t;
                        strikes++;
                    }
                    else if (e.Type == CombatEventType.PlayerHurt)
                    {
                        Assert.IsTrue(strikeAt.ContainsKey(e.EnemyId), "hurt with no strike");
                        Assert.Less(t - strikeAt[e.EnemyId], CombatTuning.StrikeTicks, "hurt only while the strike is live");
                        hurts++;
                    }
                }
            }

            Assert.Greater(strikes, 0);
            Assert.Greater(hurts, 0);
        }

        [Test]
        public void Invulnerable_TakesNoDamage()
        {
            Rig r = Make(Build(Open, 4, 2, 7, 1, "exit", E("e1", "enemy_basic", 3, 2), E("e2", "enemy_basic", 5, 2), E("e3", "enemy_basic", 4, 1)));
            int lastHurt = -10000, hurts = 0;
            int hp = r.C.PlayerHp;
            for (int t = 0; t < 400 && !r.C.PlayerDead; t++)
            {
                r.Tick(0, 0);
                if (r.C.PlayerHp < hp)
                {
                    Assert.GreaterOrEqual(t - lastHurt, CombatTuning.InvulnerableTicks, "damage during invulnerability");
                    lastHurt = t;
                    hurts++;
                }

                hp = r.C.PlayerHp;
            }

            Assert.Greater(hurts, 1, "several enemies kept striking");
        }

        [TestCase("push_block", "")]
        [TestCase("door_locked", ",\"params\":{\"lock\":\"key_small\"}")]
        public void NoHits_ThroughWallsDoorsOrBlocks(string blocker, string extra)
        {
            // (1,1) 플레이어와 (2,2) 적은 대각선. 사이의 (2,1)은 벽, (1,2)는 블록이나 잠긴 문.
            string[] tiles = { "######", "#.##.#", "#..#.#", "######" };
            Rig r = Make(Build(tiles, 1, 1, 4, 1, "exit", E("x", blocker, 1, 2, extra), E("e1", "enemy_basic", 2, 2)));
            r.Run(40, 1, 1); // 모서리까지 붙는다
            for (int t = 0; t < 300; t++)
            {
                r.Tick(1, 1, true);
            }

            Assert.AreEqual(CombatTuning.EnemyHp, r.C.Find("e1").Hp, "the player cannot hit through the corner");
            Assert.AreEqual(CombatTuning.PlayerHp, r.C.PlayerHp, "the enemy cannot hit through the corner");
            Assert.IsTrue(CombatSession.InBox(r.M.X, r.M.Y, 1, 1, r.C.Find("e1").X, r.C.Find("e1").Y, CombatTuning.PlayerReach, CombatTuning.PlayerSwingHalfWidth, CombatTuning.EnemyRadius),
                "within reach: only the obstacle stops the hit");
        }

        [Test]
        public void OneSwing_HitsEachEnemyOnce()
        {
            string[] tiles = { "####", "#..#", "#.##", "####" };
            Rig r = Make(Build(tiles, 1, 1, 1, 2, "exit", E("e1", "enemy_basic", 2, 1)));
            r.Tick(1, 0); // 오른쪽을 본다
            var events = new List<CombatEvent>(r.Tick(0, 0, true));
            events.AddRange(r.Run(CombatTuning.SwingTicks + 2));
            Assert.AreEqual(1, events.Count(e => e.Type == CombatEventType.EnemyHit && e.EnemyId == "e1"));
            Assert.AreEqual(CombatTuning.EnemyHp - 1, r.C.Find("e1").Hp);

            r.Run(CombatTuning.AttackCooldownTicks);
            r.Tick(1, 0);
            events = new List<CombatEvent>(r.Tick(1, 0, true));
            events.AddRange(r.Run(CombatTuning.SwingTicks + 2, 1, 0));
            Assert.AreEqual(1, events.Count(e => e.Type == CombatEventType.EnemyHit && e.EnemyId == "e1"), "the next swing hits again, once");
        }

        [Test]
        public void Death_RestartsTheDungeonFromTheBeginning()
        {
            Rig r = Make(Build(Open, 1, 2, 7, 3, "exit", E("e1", "enemy_basic", 5, 2), E("e2", "enemy_basic", 7, 1)));
            r.C.DamageForTest("e2", CombatTuning.EnemyHp);
            Assert.IsFalse(r.C.Find("e2").Alive);
            r.Run(30, 1, 0);
            Assert.Greater(r.S.MoveCount, 0);
            r.C.SetPlayerHpForTest(1);
            bool died = false;
            for (int t = 0; t < 600 && !died; t++)
            {
                died = r.Tick(0, 0).Any(e => e.Type == CombatEventType.PlayerDied);
            }

            Assert.IsTrue(died);
            Assert.IsTrue(r.C.PlayerDead);
            int before = r.M.X;
            bool restarted = false;
            for (int t = 0; t < CombatTuning.DeathTicks && !restarted; t++)
            {
                Assert.AreEqual(before, r.M.X, "no movement on the death screen");
                restarted = r.Tick(1, 0, true).Any(e => e.Type == CombatEventType.Restarted);
            }

            Assert.IsTrue(restarted);
            Assert.IsFalse(r.C.PlayerDead);
            Assert.AreEqual(CombatTuning.PlayerHp, r.C.PlayerHp);
            Assert.AreEqual(0, r.S.MoveCount);
            Assert.AreEqual(new CellRef("r1", 1, 2), r.S.Position);
            foreach (CombatEnemy e in r.C.Enemies)
            {
                Assert.IsTrue(e.Alive, e.Id + " is back");
                Assert.AreEqual(e.MaxHp, e.Hp);
                Assert.AreEqual(PlayTuning.CenterOf(e.SpawnX), e.X);
                Assert.AreEqual(PlayTuning.CenterOf(e.SpawnY), e.Y);
                Assert.AreEqual(EnemyState.Idle, e.State);
            }
        }

        private static readonly string[] Hall = { "################", "#..............#", "################" };

        [Test]
        public void BossAlive_GoalCellCannotBeEntered_ThenTheTokenAllowsTheClear()
        {
            Rig r = Make(Build(Hall, 1, 1, 2, 1, "boss", E("b", "boss", 14, 1)));
            r.Run(120, 1, 0);
            Assert.AreEqual(1, r.S.X, "the goal cell is closed while the boss lives");
            Assert.Less(r.M.X + PlayTuning.PlayerRadius, 2 * PlayTuning.CellUnits);
            Assert.IsFalse(r.S.IsCleared);

            r.C.DamageForTest("b", CombatTuning.BossHp);
            Assert.IsFalse(r.C.AnyBossAlive);
            Assert.IsTrue(r.C.Find("b").TokenVisible);
            r.Run(30, 1, 0);
            Assert.GreaterOrEqual(r.S.X, 2, "open after the boss falls");
            Assert.IsFalse(r.S.IsCleared, "the puzzle still wants the boss cell stepped on");

            bool taken = false;
            for (int t = 0; t < 400 && !taken; t++)
            {
                taken = r.Tick(1, 0).Any(e => e.Type == CombatEventType.TokenTaken && e.EnemyId == "b");
            }

            Assert.IsTrue(taken, "stepping on the token takes it");
            Assert.IsFalse(r.C.Find("b").TokenVisible);
            for (int t = 0; t < 400 && !r.S.IsCleared; t++)
            {
                r.Tick(-1, 0);
            }

            Assert.IsTrue(r.S.IsCleared, "the goal clears after the token");
        }

        [Test]
        public void SameSeedAndInputs_GiveTheSameState()
        {
            string a = Fight(11, 3);
            Assert.AreEqual(a, Fight(11, 3));
        }

        private static string Fight(ulong seed, int inputSeed)
        {
            string[] tiles = { "##########", "#........#", "#..#.....#", "#....~...#", "#........#", "##########" };
            Rig r = Make(Build(tiles, 1, 1, 8, 4, "boss", E("e1", "enemy_basic", 6, 1), E("e2", "enemy_basic", 2, 4), E("b", "boss", 7, 3), E("p", "push_block", 4, 2)), seed);
            uint st = (uint)inputSeed;
            int ix = 0, iy = 0;
            bool attack = false;
            var trace = new StringBuilder();
            for (int t = 0; t < 3000; t++)
            {
                if (t % 7 == 0)
                {
                    st = st * 1664525u + 1013904223u;
                    ix = (int)((st >> 16) % 3) - 1;
                    iy = (int)((st >> 20) % 3) - 1;
                    attack = ((st >> 24) & 1) == 0;
                }

                r.Tick(ix, iy, attack);
                trace.Append(r.M.X).Append(',').Append(r.M.Y).Append(',').Append(r.C.PlayerHp);
                foreach (CombatEnemy e in r.C.Enemies)
                {
                    trace.Append('|').Append(e.X).Append(',').Append(e.Y).Append(',').Append(e.Hp).Append(',').Append((int)e.State);
                }

                trace.Append(';');
            }

            return trace.Append(PlayerMotionTests.Fingerprint(r.S)).ToString();
        }

        [Test]
        public void LeavingAndReturning_ResetsLivingEnemies_ButTheDeadStayDead()
        {
            string json =
                "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                "{\"id\":\"r1\",\"size\":{\"w\":9,\"h\":5},\"tiles\":[\"#########\",\"#.......#\",\"#.......#\",\"#.......#\",\"#########\"]," +
                "\"entities\":[" + E("e1", "enemy_basic", 5, 1) + "," + E("e2", "enemy_basic", 6, 3) + "]}," +
                "{\"id\":\"r2\",\"size\":{\"w\":5,\"h\":3},\"tiles\":[\"#####\",\"#...#\",\"#####\"],\"entities\":[]}]," +
                "\"links\":[{\"from\":{\"room\":\"r1\",\"pos\":[1,1]},\"to\":{\"room\":\"r2\",\"pos\":[1,1]}}]," +
                "\"start\":{\"room\":\"r1\",\"pos\":[1,2]},\"goal\":{\"room\":\"r2\",\"pos\":[3,1],\"type\":\"exit\"}}";
            Rig r = Make(Load(json));
            r.C.DamageForTest("e2", CombatTuning.EnemyHp);
            r.Run(40); // e1이 다가온다
            r.C.DamageForTest("e1", 1);
            CombatEnemy e1 = r.C.Find("e1");
            Assert.AreNotEqual(PlayTuning.CenterOf(5), e1.X, "e1 moved off its spawn");
            for (int t = 0; t < 100 && r.S.RoomId == "r1"; t++)
            {
                r.Tick(0, -1);
            }

            Assert.AreEqual("r2", r.S.RoomId);
            r.Run(10, 1, 0);
            for (int t = 0; t < 200 && r.S.RoomId == "r2"; t++)
            {
                r.Tick(-1, 0);
            }

            Assert.AreEqual("r1", r.S.RoomId);
            Assert.AreEqual(CombatTuning.EnemyHp, e1.Hp, "back to full health");
            Assert.IsFalse(r.C.Find("e2").Alive, "the dead stay dead");
        }

        [Test]
        public void Bodies_NeverPassThrough_InAOneCellCorridor()
        {
            // 사용자 지시(2026-12-17): 적과 플레이어 몸은 겹치거나 뚫고 지나가지 않는다. 불변식(AssertInvariants)이 매 틱 겹침을 본다.
            string[] tiles = { "##########", "#........#", "##########" };
            Rig r = Make(Build(tiles, 1, 1, 8, 1, "exit", E("e1", "enemy_basic", 6, 1)));
            for (int t = 0; t < 600 && !r.C.PlayerDead; t++)
            {
                r.Tick(1, 0); // 공격하지 않고 적 쪽으로 계속 민다
                Assert.Less(r.M.X, r.C.Find("e1").X, "tick " + t + ": the player stays on its side");
            }

            Assert.Less(r.S.X, 6, "never reached the far side of the enemy");
        }

        [Test]
        public void Bodies_ChasingEnemies_StopAtTheBody()
        {
            Rig r = Make(Build(Open, 4, 2, 7, 1, "exit", E("e1", "enemy_basic", 1, 1), E("e2", "enemy_basic", 7, 3), E("b", "boss", 6, 1)));
            r.Run(500); // 불변식이 매 틱 겹침을 확인한다
            Assert.IsTrue(r.C.Enemies.Any(e => e.Alive));
        }

        [Test]
        public void Rule81_ABlockCanBePushedOntoAnEnemyCell()
        {
            DungeonSession s = PlayerMotionTests.Session(Build(Open, 1, 1, 7, 3, "exit", E("b", "push_block", 2, 1), E("e1", "enemy_basic", 3, 1)));
            Assert.IsTrue(s.TryMove(DBV.Core.Dungeon.Solver.MoveDirection.Right).Moved);
            Assert.AreEqual(new CellRef("r1", 3, 1), s.BlockPosition("b"));
        }

        [Test]
        public void Rule81_ALinkCanArriveOnAnEnemyCell()
        {
            string json =
                "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                "{\"id\":\"r1\",\"size\":{\"w\":5,\"h\":3},\"tiles\":[\"#####\",\"#...#\",\"#####\"],\"entities\":[]}," +
                "{\"id\":\"r2\",\"size\":{\"w\":5,\"h\":3},\"tiles\":[\"#####\",\"#...#\",\"#####\"],\"entities\":[" + E("e1", "enemy_basic", 1, 1) + "]}]," +
                "\"links\":[{\"from\":{\"room\":\"r1\",\"pos\":[3,1]},\"to\":{\"room\":\"r2\",\"pos\":[1,1]}}]," +
                "\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r2\",\"pos\":[3,1],\"type\":\"exit\"}}";
            DungeonSession s = PlayerMotionTests.Session(Load(json));
            Assert.IsTrue(s.TryMove(DBV.Core.Dungeon.Solver.MoveDirection.Right).Moved);
            MoveResult m = s.TryMove(DBV.Core.Dungeon.Solver.MoveDirection.Right);
            Assert.IsTrue(m.Moved, "the enemy on the arrival cell no longer blocks the link");
            Assert.AreEqual(new CellRef("r2", 1, 1), s.Position);
        }

        // ---- docs/specs/m6-7-combat-feel.md §4.4 넉백 스위치 ----

        [TestCase(true)]
        [TestCase(false)]
        public void KnockbackSwitch_EnemyMovesOnlyWhenOn(bool on)
        {
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", "enemy_basic", 3, 2)));
            r.C.EnemyKnockback = on;
            CombatEnemy e = r.C.Find("e1");
            int x = e.X;
            r.C.DamageForTest("e1", 1);
            r.Run(4); // player_basic의 KnockbackTicks
            Assert.AreEqual(on, e.X != x);
            Assert.AreEqual(CombatTuning.EnemyHp - 1, e.Hp);
            Assert.AreEqual(EnemyState.Stagger, e.State);
            Assert.AreEqual(CombatTuning.EnemyStaggerTicks - 4, e.StateTicks);
        }

        [TestCase("enemy_basic", EnemyAttack.Slash)]
        [TestCase("boss", EnemyAttack.Slash)]
        [TestCase("boss", EnemyAttack.Slam)]
        public void KnockbackSwitch_PlayerIsNotPushedByTheSwitchedOffAttack(string type, EnemyAttack attack)
        {
            int[] on = HurtOnce(type, attack, c => { });
            int[] off = HurtOnce(type, attack, c =>
            {
                if (type != "boss")
                {
                    c.PlayerKnockbackFromEnemy = false;
                }
                else if (attack == EnemyAttack.Slam)
                {
                    c.PlayerKnockbackFromBossSlam = false;
                }
                else
                {
                    c.PlayerKnockbackFromBossSlash = false;
                }
            });
            Assert.AreNotEqual(0, on[0], "pushed while on");
            Assert.AreEqual(0, off[0], "not pushed while off");
            Assert.AreEqual(on[1], off[1], "same hp");
            Assert.AreEqual(on[2], off[2], "same invulnerability");
        }

        [Test]
        public void KnockbackSwitch_DefaultsToOn()
        {
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit"));
            Assert.IsTrue(r.C.EnemyKnockback && r.C.PlayerKnockbackFromEnemy);
            Assert.IsTrue(r.C.PlayerKnockbackFromBossSlash && r.C.PlayerKnockbackFromBossSlam);
        }

        // ---- docs/specs/m6-7-combat-feel.md §11 공격 데이터, 입력 잠금 제거, 넉백이 이동을 이긴다 ----

        private static CombatDataTable Table(string attacks = null, string enemies = null)
        {
            return CombatDataTable.Parse(attacks ?? CombatTestData.Attacks, enemies ?? CombatTestData.Enemies, CombatTestData.Characters);
        }

        /// <summary>플레이어(4,2)가 서 있고 적이 (3,2)에서 다가와 처음 맞는 틱까지 돌린다(입력 없음).</summary>
        private static Rig RunUntilHurt(CombatDataTable table)
        {
            Rig r = Make(Build(Open, 4, 2, 7, 1, "exit", E("e1", "enemy_basic", 3, 2)), 1, table);
            for (int t = 0; t < 600; t++)
            {
                if (r.Tick(0, 0).Any(v => v.Type == CombatEventType.PlayerHurt))
                {
                    return r;
                }
            }

            Assert.Fail("never hurt");
            return null;
        }

        [TestCase("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,480,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n", 480)]
        [TestCase("Id,KnockbackUnits,KnockbackTicks\nenemy_slash,960,4\nboss_slash,600,4\nboss_slam,1200,8\nplayer_basic,500,4\n", 960)]
        public void AttackData_TheKnockbackDistanceIsTheAttackersValue(string attacks, int distance)
        {
            Rig r = RunUntilHurt(Table(attacks));
            int x = r.M.X;
            r.Run(8);
            Assert.AreEqual(distance, r.M.X - x);
        }

        [Test]
        public void NoInputLock_PlayerCanMoveAndSwingWhileBeingPushed()
        {
            Rig r = RunUntilHurt(Table());
            Assert.IsTrue(r.C.KnockedBack);
            int y = r.M.Y;
            List<CombatEvent> ev = r.Tick(0, 1, true);
            Assert.AreEqual(y + PlayTuning.PlayerSpeed, r.M.Y, "input moves the player while pushed");
            Assert.IsTrue(ev.Any(v => v.Type == CombatEventType.Swing), "attack input works while pushed");
        }

        [Test]
        public void KnockbackBeatsMovement_HoldingTowardTheAttackerStillPushesBack()
        {
            Rig r = RunUntilHurt(Table());
            int x = r.M.X;
            r.Run(4, -1, 0); // 적 쪽(서쪽)으로 최대 입력
            Assert.Greater(r.M.X - x, 0, "still pushed east");
            int perTick = CombatTestData.Table().GetAttack("enemy_slash").KnockbackPerTick;
            Assert.GreaterOrEqual(r.M.X - x, 4 * (perTick - PlayTuning.PlayerSpeed));
        }

        [Test]
        public void EveryAttackInTheTableBeatsTheMaxMoveSpeed()
        {
            foreach (AttackData a in CombatTestData.Table().Attacks)
            {
                if (a.KnockbackUnits > 0)
                {
                    Assert.GreaterOrEqual(a.KnockbackPerTick * 100, PlayTuning.PlayerSpeed * CombatTuning.KnockbackMinPercentOfPlayerSpeed, a.Id);
                }
            }
        }

        [Test]
        public void PushableIsDataNotAHardcodedBossCheck()
        {
            // 일반 몹을 밀리지 않는 데이터로 바꾸면 안 밀린다.
            Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", "enemy_basic", 3, 2)), 1,
                Table(null, "Id,Pushable,SlashAttackId,SlamAttackId\nenemy_basic,false,enemy_slash,None\nboss,false,boss_slash,boss_slam\n"));
            CombatEnemy e = r.C.Find("e1");
            r.C.DamageForTest("e1", 1);
            Assert.AreEqual(0, e.KnockTicks, "no knockback was scheduled");
            Assert.AreNotEqual(EnemyState.Stagger, e.State);
            Assert.AreEqual(CombatTuning.EnemyHp - 1, e.Hp);
        }

        [Test]
        public void ABossWhoseSlamIsNoneNeverSlams()
        {
            CombatDataTable noSlam = Table(null, "Id,Pushable,SlashAttackId,SlamAttackId\nenemy_basic,true,enemy_slash,None\nboss,false,boss_slash,None\n");
            int slashes = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                Rig r = Make(Build(Open, 4, 2, 7, 1, "exit", E("e1", "boss", 3, 2)), seed, noSlam);
                CombatEnemy boss = r.C.Find("e1");
                for (int t = 0; t < 400; t++)
                {
                    r.Tick(0, 0);
                    Assert.AreNotEqual(EnemyAttack.Slam, boss.Attack, "seed " + seed + " tick " + t);
                    if (boss.Attack == EnemyAttack.Slash)
                    {
                        slashes++;
                    }
                }
            }

            Assert.Greater(slashes, 0, "the boss still attacks, only with the slash");
        }

        [TestCase(EnemyAttack.Slash, 600)]
        [TestCase(EnemyAttack.Slam, 1200)]
        public void AttackData_TheBossPushesByItsOwnAttackDistance(EnemyAttack attack, int distance)
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                Rig r = Make(Build(Open, 4, 2, 7, 1, "exit", E("e1", "boss", 3, 2)), seed);
                for (int t = 0; t < 600; t++)
                {
                    if (!r.Tick(0, 0).Any(v => v.Type == CombatEventType.PlayerHurt))
                    {
                        continue;
                    }

                    if (r.C.Find("e1").Attack != attack)
                    {
                        break;
                    }

                    int x = r.M.X, y = r.M.Y;
                    r.Run(8);
                    Assert.AreEqual(distance, System.Math.Abs(r.M.X - x) + System.Math.Abs(r.M.Y - y));
                    return;
                }
            }

            Assert.Fail("no " + attack + " landed");
        }

        /// <summary>원하는 공격에 처음 맞을 때까지 돌리고 {밀려난 거리, 체력, 무적 틱}을 돌려준다. 보스의 공격 고르기는 시드를 바꿔 찾는다.</summary>
        private static int[] HurtOnce(string type, EnemyAttack attack, System.Action<CombatSession> configure)
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                Rig r = Make(Build(Open, 1, 2, 7, 1, "exit", E("e1", type, 3, 2)), seed);
                configure(r.C);
                for (int t = 0; t < 600; t++)
                {
                    if (!r.Tick(0, 0).Any(v => v.Type == CombatEventType.PlayerHurt))
                    {
                        continue;
                    }

                    if (r.C.Find("e1").Attack != attack)
                    {
                        break;
                    }

                    int x = r.M.X, y = r.M.Y;
                    r.Run(8);
                    return new[] { System.Math.Abs(r.M.X - x) + System.Math.Abs(r.M.Y - y), r.C.PlayerHp, r.C.InvulnerableTicksLeft };
                }
            }

            Assert.Fail("no " + attack + " landed");
            return null;
        }
    }
}
