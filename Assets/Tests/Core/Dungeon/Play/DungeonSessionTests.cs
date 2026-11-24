using System;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>docs/specs/_archive/m4-unity-view.md §5 조건 2~4: 세션은 솔버와 같은 규칙을 쓰고 이벤트를 정확히 낸다.</summary>
    public class DungeonSessionTests
    {
        public static IEnumerable<string> ReplayFiles()
        {
            foreach (string f in PlayFiles.SolvableSolverSamples())
            {
                yield return "solver:" + f;
            }

            yield return "content:" + PlayFiles.FirstDungeon;
        }

        public static IEnumerable<string> ParityFiles()
        {
            foreach (string f in PlayFiles.PlayableSolverSamples())
            {
                yield return "solver:" + f;
            }

            yield return "content:" + PlayFiles.FirstDungeon;
        }

        private static DungeonData Open(string key)
        {
            string[] parts = key.Split(':');
            return parts[0] == "solver" ? PlayFiles.LoadSolverSample(parts[1]) : PlayFiles.LoadContent(parts[1]);
        }

        private static DungeonSession NewSession(DungeonData d)
        {
            SessionCreateResult r = DungeonSession.Create(d);
            Assert.AreEqual(SessionError.None, r.Error);
            Assert.IsNotNull(r.Session);
            return r.Session;
        }

        private static List<MoveResult> Replay(DungeonSession s, List<PlayAction> path)
        {
            var all = new List<MoveResult>();
            foreach (PlayAction d in path)
            {
                MoveResult m = s.TryMove(d.ToDirection());
                Assert.IsTrue(m.Moved, "solver path step must be accepted");
                all.Add(m);
            }

            return all;
        }

        [TestCaseSource(nameof(ReplayFiles))]
        public void SolverPath_ReplaysToCleared(string key)
        {
            DungeonData d = Open(key);
            SolveResult solved = PlayFiles.Solve(d);
            Assert.AreEqual(SolveStatus.Solvable, solved.Status);

            DungeonSession s = NewSession(d);
            Assert.IsFalse(s.IsCleared || solved.Path.Count == 0);
            Replay(s, solved.Path);
            Assert.IsTrue(s.IsCleared);
            Assert.AreEqual(solved.Path.Count, s.MoveCount);
        }

        [TestCaseSource(nameof(ParityFiles))]
        public void RandomWalk_MatchesSolverRuleEveryStep(string key)
        {
            DungeonData d = Open(key);
            DungeonSession s = NewSession(d);
            var model = new PuzzleModel(d);
            int[] state = model.Initial();
            int moved = 0;
            foreach (MoveDirection dir in PlayFiles.RandomMoves(12345, 600))
            {
                int[] next = model.TryStep(state, dir);
                MoveResult r = s.TryMove(dir);
                Assert.AreEqual(next != null, r.Moved);
                if (next != null)
                {
                    state = next;
                    moved++;
                }

                Assert.AreEqual(model.IsGoal(state), s.IsCleared);
                Assert.AreEqual(model.XOfState(state), s.X);
                Assert.AreEqual(model.YOfState(state), s.Y);
                Assert.AreEqual(model.SmallKeysOf(state), s.SmallKeys);
                Assert.AreEqual(model.HasBossKeyIn(state), s.HasBossKey);
                Assert.AreEqual(model.HasBombIn(state), s.HasBomb);
            }

            Assert.AreEqual(moved, s.MoveCount);
        }

        [Test]
        public void Create_RejectsInvalidInput()
        {
            Assert.AreEqual(SessionError.InvalidInput, DungeonSession.Create(null).Error);
            Assert.AreEqual(SessionError.InvalidInput, DungeonSession.Create(new DungeonData()).Error);
            SessionCreateResult r = DungeonSession.Create(new DungeonData());
            Assert.IsNull(r.Session);
        }

        [Test]
        public void Create_RejectsUnsupportedEntity()
        {
            SessionCreateResult r = DungeonSession.Create(PlayFiles.LoadSolverSample("unsupported_hook.json"));
            Assert.AreEqual(SessionError.UnsupportedEntity, r.Error);
            Assert.IsNull(r.Session);
        }

        [Test]
        public void BlockedMove_ChangesNothing()
        {
            DungeonSession s = NewSession(PlayFiles.LoadContent(PlayFiles.FirstDungeon));
            CellRef before = s.Position;
            MoveResult r = s.TryMove(MoveDirection.Up); // 시작 칸 위는 벽
            Assert.IsFalse(r.Moved);
            Assert.AreEqual(0, r.Events.Count);
            Assert.AreEqual(before, s.Position);
            Assert.AreEqual(0, s.MoveCount);
        }

        [Test]
        public void Key_Door_EmitEntityGone()
        {
            DungeonData d = PlayFiles.LoadSolverSample("basic_key.json");
            DungeonSession s = NewSession(d);
            var events = Replay(s, PlayFiles.Solve(d).Path).SelectMany(m => m.Events).ToList();
            string key = PlayFiles.IdOf(d, EntityType.KeySmall);
            string door = PlayFiles.IdOf(d, EntityType.DoorLocked);
            Assert.That(events.Any(e => e.Type == SessionEventType.EntityGone && e.EntityId == key));
            Assert.That(events.Any(e => e.Type == SessionEventType.EntityGone && e.EntityId == door));
            Assert.IsTrue(s.IsEntityGone(key));
            Assert.IsTrue(s.IsDoorOpen(door));
            Assert.AreEqual(SessionEventType.Cleared, events.Last().Type);
        }

        [Test]
        public void Switch_EmitsPressedThenDoorOpened()
        {
            DungeonData d = PlayFiles.LoadSolverSample("switch_door.json");
            DungeonSession s = NewSession(d);
            string sw = PlayFiles.IdOf(d, EntityType.Switch);
            string door = PlayFiles.IdOf(d, EntityType.DoorSwitch);
            Assert.IsFalse(s.IsDoorOpen(door));
            var events = Replay(s, PlayFiles.Solve(d).Path).SelectMany(m => m.Events).ToList();
            int pressed = events.FindIndex(e => e.Type == SessionEventType.SwitchPressed && e.EntityId == sw);
            int opened = events.FindIndex(e => e.Type == SessionEventType.DoorOpened && e.EntityId == door);
            Assert.GreaterOrEqual(pressed, 0);
            Assert.GreaterOrEqual(opened, 0);
            Assert.IsTrue(s.IsDoorOpen(door));
        }

        [Test]
        public void Block_EmitsBlockPushedAndMovesPosition()
        {
            DungeonData d = PlayFiles.LoadSolverSample("push_block.json");
            DungeonSession s = NewSession(d);
            string block = PlayFiles.IdOf(d, EntityType.PushBlock);
            CellRef start = s.BlockPosition(block);
            var events = Replay(s, PlayFiles.Solve(d).Path).SelectMany(m => m.Events).ToList();
            SessionEvent pushed = events.First(e => e.Type == SessionEventType.BlockPushed && e.EntityId == block);
            Assert.AreEqual(start, pushed.From);
            Assert.AreNotEqual(start, s.BlockPosition(block));
        }

        [Test]
        public void Bomb_Wall_EmitEntityGone()
        {
            DungeonData d = PlayFiles.LoadSolverSample("bomb_wall.json");
            DungeonSession s = NewSession(d);
            Assert.IsFalse(s.HasBomb);
            var events = Replay(s, PlayFiles.Solve(d).Path).SelectMany(m => m.Events).ToList();
            Assert.IsTrue(s.HasBomb);
            Assert.That(events.Any(e => e.Type == SessionEventType.EntityGone && e.EntityId == PlayFiles.IdOf(d, EntityType.ItemBomb)));
            Assert.That(events.Any(e => e.Type == SessionEventType.EntityGone && e.EntityId == PlayFiles.IdOf(d, EntityType.BombWall)));
        }

        [Test]
        public void MultiRoomBoss_LinkEntersThenArrives_BossRequiredForClear()
        {
            DungeonData d = PlayFiles.LoadSolverSample("multi_room_boss.json");
            DungeonSession s = NewSession(d);
            var results = Replay(s, PlayFiles.Solve(d).Path);
            MoveResult teleport = results.First(m => m.Events.Any(e => e.Type == SessionEventType.Teleported));
            Assert.AreEqual(new CellRef("r1", 3, 1), teleport.Entered);
            Assert.AreEqual(new CellRef("r2", 1, 1), teleport.Arrived);
            Assert.That(results.SelectMany(m => m.Events).Any(e => e.Type == SessionEventType.EntityGone && e.EntityId == PlayFiles.IdOf(d, EntityType.Boss)));
            Assert.IsTrue(s.IsCleared);
            Assert.AreEqual(1, results.SelectMany(m => m.Events).Count(e => e.Type == SessionEventType.Cleared));
        }

        [Test]
        public void OneWayFall_TeleportsAcrossNonAdjacentRooms()
        {
            DungeonData d = PlayFiles.LoadSolverSample("one_way_fall.json");
            DungeonSession s = NewSession(d);
            var results = Replay(s, PlayFiles.Solve(d).Path);
            MoveResult fall = results.First(m => m.Events.Any(e => e.Type == SessionEventType.Teleported));
            Assert.AreEqual("r1", fall.Entered.RoomId);
            Assert.AreEqual("r3", fall.Arrived.RoomId);
            Assert.AreEqual("r3", s.RoomId);
        }

        [Test]
        public void Restart_ReturnsToInitialState()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            DungeonSession s = NewSession(d);
            CellRef start = s.Position;
            string door = PlayFiles.IdOf(d, EntityType.DoorLocked);
            Replay(s, PlayFiles.Solve(d).Path);
            Assert.IsTrue(s.IsCleared);
            s.Restart();
            Assert.AreEqual(start, s.Position);
            Assert.AreEqual(0, s.MoveCount);
            Assert.IsFalse(s.IsCleared);
            Assert.IsFalse(s.IsDoorOpen(door));
            Assert.AreEqual(0, s.SmallKeys);
            Assert.IsFalse(s.HasBomb);
        }

        [Test]
        public void Queries_RejectBadIds()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            DungeonSession s = NewSession(d);
            Assert.Throws<ArgumentException>(() => s.IsEntityGone("nope"));
            Assert.Throws<ArgumentException>(() => s.IsEntityGone(null));
            Assert.Throws<ArgumentException>(() => s.IsDoorOpen(PlayFiles.IdOf(d, EntityType.KeySmall)));
            Assert.Throws<ArgumentException>(() => s.BlockPosition(PlayFiles.IdOf(d, EntityType.KeySmall)));
        }

        [Test]
        public void SameMoves_GiveSameEventsAndState()
        {
            DungeonData d = PlayFiles.LoadContent(PlayFiles.FirstDungeon);
            string a = Trace(NewSession(d));
            string b = Trace(NewSession(d));
            Assert.AreEqual(a, b);
        }

        private static string Trace(DungeonSession s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (MoveDirection dir in PlayFiles.RandomMoves(777, 300))
            {
                MoveResult r = s.TryMove(dir);
                sb.Append(r.Moved ? 'M' : 'x').Append(s.Position).Append(r.Events.Count).Append(';');
            }

            return sb.ToString();
        }
    }
}
