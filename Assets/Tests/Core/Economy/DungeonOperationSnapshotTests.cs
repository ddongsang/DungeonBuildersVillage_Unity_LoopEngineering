using System;
using System.Collections.Generic;
using NUnit.Framework;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Economy;

namespace DBV.Core.Tests.Economy
{
    /// <summary>운영 상태 스냅샷, 복원, 순서 바꾸기(docs/specs/_archive/dungeon-operation.md §4.5).</summary>
    [TestFixture]
    public class DungeonOperationSnapshotTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly Resources Upkeep = new Resources(0, 15, 0);
        private static readonly Resources Income = new Resources(0, 0, 10);

        /// <summary>stone이 2시간분뿐이라 휴면에 들었다가 재개하는 경로까지 지나는 시나리오. 중간에 저장/복원할 수 있다.</summary>
        private static Resources Run(bool restoreBetweenSteps, out OperationSnapshot last, out TimeSpan dormant)
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 40, 0));
            var op = new DungeonOperation(ledger, clock, Upkeep, Income);
            Action step = () =>
            {
                if (restoreBetweenSteps) op = DungeonOperation.Restore(ledger, clock, Upkeep, Income, op.Snapshot());
            };

            clock.Advance(TimeSpan.FromMinutes(90));
            op.Settle();
            step();
            clock.Advance(TimeSpan.FromHours(4));
            op.Settle();
            step();
            clock.Advance(TimeSpan.FromHours(2));
            ledger.Credit(new Resources(0, 100, 0), "gift");
            Assert.IsTrue(op.Resume());
            step();
            clock.Advance(TimeSpan.FromHours(3));
            op.Settle();

            last = op.Snapshot();
            dormant = op.DormantDuration();
            Assert.IsTrue(ledger.VerifyConservation());
            return ledger.Balances;
        }

        [Test]
        public void RestoringBetweenSteps_GivesTheSameResult()
        {
            OperationSnapshot a, b;
            TimeSpan dormantA, dormantB;
            Resources plain = Run(false, out a, out dormantA);
            Resources restored = Run(true, out b, out dormantB);

            Assert.AreEqual(plain, restored);
            Assert.AreEqual(a.Dormant, b.Dormant);
            Assert.AreEqual(a.LastSettleUtc, b.LastSettleUtc);
            Assert.AreEqual(a.DormantSeconds, b.DormantSeconds);
            Assert.AreEqual(dormantA, dormantB);
        }

        [Test]
        public void Snapshot_RefusedWhileHoursPending()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 1000, 0));
            var op = new DungeonOperation(ledger, clock, Upkeep, Income);
            clock.Advance(TimeSpan.FromHours(2));
            Assert.IsTrue(op.TrySettleHour());
            Assert.Throws<InvalidOperationException>(() => op.Snapshot());
            op.Settle();
            Assert.DoesNotThrow(() => op.Snapshot());
        }

        [Test]
        public void Restore_RejectsInvalidSnapshot()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, Resources.Zero);
            var noSince = new OperationSnapshot(true, T0, null, 0);
            var negative = new OperationSnapshot(false, T0, null, -1);
            var local = new OperationSnapshot(false, new DateTime(2026, 1, 1), null, 0);
            foreach (OperationSnapshot bad in new[] { noSince, negative, local })
            {
                Assert.Throws<ArgumentException>(() => DungeonOperation.Restore(ledger, clock, Upkeep, Income, bad));
            }
        }

        [Test]
        public void FutureLastSettle_SettlesNothing()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 100, 0));
            var op = DungeonOperation.Restore(ledger, clock, Upkeep, Income, new OperationSnapshot(false, T0.AddHours(5), null, 0));
            op.Settle();
            Assert.AreEqual(new Resources(0, 100, 0), ledger.Balances);
        }

        [Test]
        public void MoveUpDown_ChangesPriority_AndTheResult()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 15, 0));
            var ops = new DungeonOperations(ledger, clock);
            DungeonOperation a = ops.Add("a", Upkeep, Income);
            DungeonOperation b = ops.Add("b", Upkeep, Income);

            Assert.IsFalse(ops.MoveUp("a"), "already first");
            Assert.IsFalse(ops.MoveDown("b"), "already last");
            Assert.IsFalse(ops.MoveUp("nope"));
            Assert.IsTrue(ops.MoveUp("b"));
            CollectionAssert.AreEqual(new[] { "b", "a" }, ops.Order);

            clock.Advance(TimeSpan.FromHours(1));
            ops.SettleAll();
            Assert.AreEqual(OperationState.Active, b.State);
            Assert.AreEqual(OperationState.Dormant, a.State);
            Assert.IsTrue(ops.MoveDown("b"));
            CollectionAssert.AreEqual(new[] { "a", "b" }, ops.Order);
        }

        [Test]
        public void CollectionSnapshot_RestoresOrderAndState()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 15, 0));
            var ops = new DungeonOperations(ledger, clock);
            ops.Add("z", Upkeep, Income);
            ops.Add("a", Upkeep, Income);
            clock.Advance(TimeSpan.FromHours(1));
            ops.SettleAll();

            var restored = new DungeonOperations(ledger, clock);
            foreach (KeyValuePair<string, OperationSnapshot> entry in ops.Snapshot())
            {
                restored.Add(entry.Key, Upkeep, Income, entry.Value);
            }

            CollectionAssert.AreEqual(new[] { "z", "a" }, restored.Order);
            Assert.AreEqual(OperationState.Active, restored.Get("z").State);
            Assert.AreEqual(OperationState.Dormant, restored.Get("a").State);
            Assert.AreEqual(ops.Get("a").DormantDuration(), restored.Get("a").DormantDuration());
            Assert.Throws<ArgumentException>(() => restored.Add("z", Upkeep, Income, ops.Get("z").Snapshot()));
        }

        // ---- 극단값과 역행 시계 ----

        [Test]
        public void Restore_MaxAcceptedDormantSeconds_DurationAndResumeDoNotOverflow()
        {
            var clock = new ManualClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 100, 0));
            var huge = new OperationSnapshot(true, T0, T0, TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerSecond);
            DungeonOperation op = DungeonOperation.Restore(ledger, clock, Upkeep, Income, huge);
            clock.Advance(TimeSpan.FromHours(1));

            Assert.AreEqual(TimeSpan.MaxValue, op.DormantDuration());
            Assert.DoesNotThrow(() => op.Resume());
            Assert.AreEqual(OperationState.Active, op.State, "paid, so it must be running");
            Assert.DoesNotThrow(() => op.Snapshot());
        }

        [Test]
        public void Resume_AfterClockRewind_DoesNotMoveLastSettleBack()
        {
            var clock = new RewindableClock(T0);
            var ledger = new Ledger(clock, new Resources(0, 15, 0));
            var op = new DungeonOperation(ledger, clock, Upkeep, Income);
            clock.UtcNow = T0.AddHours(5);
            op.Settle(); // 1시간분만 내고 휴면
            Assert.AreEqual(OperationState.Dormant, op.State);
            DateTime settled = op.LastSettle;

            ledger.Credit(new Resources(0, 1000, 0), "gift");
            clock.UtcNow = T0;
            Assert.IsTrue(op.Resume());
            Assert.AreEqual(settled, op.LastSettle);

            Resources afterResume = ledger.Balances;
            clock.UtcNow = settled;
            op.Settle();
            Assert.AreEqual(afterResume, ledger.Balances, "이미 정산한 시간은 다시 정산하지 않는다");
        }
    }
}
