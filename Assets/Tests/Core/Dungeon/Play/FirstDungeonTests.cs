using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Solver;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Play
{
    /// <summary>docs/specs/_archive/m4-unity-view.md §4.4, §5 조건 6: 플레이용 콘텐츠 던전의 조건.</summary>
    public class FirstDungeonTests
    {
        /// <summary>[임시] 콘텐츠 던전 최소 최단 경로.</summary>
        private const int MinShortestPath = 30;

        private static DungeonData Dungeon()
        {
            return PlayFiles.LoadContent(PlayFiles.FirstDungeon);
        }

        [Test]
        public void HasRequiredStructure()
        {
            DungeonData d = Dungeon();
            Assert.GreaterOrEqual(d.Rooms.Count, 3);
            Assert.That(d.Links.Any(l => l.OneWay), "oneWay link (fall)");
            Assert.AreEqual(GoalType.Boss, d.Goal.Type);
        }

        [Test]
        public void UsesEveryRequiredEntityType()
        {
            DungeonData d = Dungeon();
            var types = new HashSet<EntityType>(d.Rooms.SelectMany(r => r.Entities).Select(e => e.Type));
            foreach (EntityType t in new[]
            {
                EntityType.KeySmall, EntityType.DoorLocked, EntityType.Switch, EntityType.DoorSwitch,
                EntityType.PushBlock, EntityType.ItemBomb, EntityType.BombWall, EntityType.EnemyBasic, EntityType.Boss, EntityType.BlockReset
            })
            {
                Assert.That(types.Contains(t), "missing entity type " + t);
            }
        }

        [Test]
        public void IsSolvable_WithLongEnoughShortestPath()
        {
            SolveResult r = PlayFiles.Solve(Dungeon());
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            Assert.GreaterOrEqual(r.Path.Count, MinShortestPath);
        }
    }
}
