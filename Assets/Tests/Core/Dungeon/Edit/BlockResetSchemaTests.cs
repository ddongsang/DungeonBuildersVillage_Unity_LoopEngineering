using System.Collections.Generic;
using System.Linq;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Economy;
using NUnit.Framework;

namespace DBV.Core.Tests.Dungeon.Edit
{
    /// <summary>docs/specs/m4-1-play-ux.md §4.2(스키마, 검증, 편집, 비용), §5 조건 1과 4.</summary>
    public class BlockResetSchemaTests
    {
        private static DungeonEditor WithReset(out string id)
        {
            DungeonEditor e = EditUtil.New();
            EditResult r = e.PlaceEntity("r1", EntityType.BlockReset, 5, 3);
            EditUtil.AssertOk(r);
            id = r.NewId;
            return e;
        }

        // ---- 이름과 왕복 ----

        [Test]
        public void TypeName_IsBlockReset_AndParsesBack()
        {
            Assert.AreEqual("block_reset", EntityTypeNames.ToName(EntityType.BlockReset));
            EntityType t;
            Assert.IsTrue(EntityTypeNames.TryParse("block_reset", out t));
            Assert.AreEqual(EntityType.BlockReset, t);
        }

        [Test]
        public void BlockReset_RoundTripsThroughWriterAndReader_AndValidates()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            string json = EditUtil.RoundTrip(e.Snapshot());
            StringAssert.Contains("\"block_reset\"", json);
            DungeonData back;
            List<ReadError> errors;
            Assert.IsTrue(DungeonReader.TryRead(json, out back, out errors));
            Assert.AreEqual(0, DungeonValidator.Validate(back).Count);
            Assert.AreEqual(0, e.Validate().Count);
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void BlockReset_TakesNoParams()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Find(x => x.Id == id).Params = new EntityParams { Lock = LockNames.KeySmall };
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.ParamsNotAllowed));
        }

        // ---- 검증 ----

        [Test]
        public void Validator_RejectsASecondBlockResetInTheSameRoom()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "e99", Type = EntityType.BlockReset, Pos = new GridPos(6, 3) });
            List<ValidationError> errors = DungeonValidator.Validate(d);
            Assert.IsTrue(errors.Any(x => x.Code == ValidationCode.TooManyBlockResets), string.Join("; ", errors.Select(x => x.ToString())));
        }

        [Test]
        public void Validator_AllowsOneBlockResetPerRoom_InDifferentRooms()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.BlockReset, 5, 3));
            EditUtil.AssertOk(e.AddRoom(7, 6));
            EditUtil.AssertOk(e.PlaceEntity("r2", EntityType.BlockReset, 3, 3));
            Assert.AreEqual(0, e.Validate().Count);
        }

        [Test]
        public void Validator_RejectsBlockResetOnAWall()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Find(x => x.Id == id).Pos = new GridPos(0, 0); // '#'
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.InvalidBlockResetPlacement));
        }

        [Test]
        public void Validator_RejectsBlockResetOverlappingAnotherEntity_IncludingABlocksInitialCell()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.PushBlock, 4, 3));
            string id;
            DungeonEditor withReset = WithReset(out id);
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "e90", Type = EntityType.BlockReset, Pos = new GridPos(4, 3) });
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.InvalidBlockResetPlacement),
                "the reset pillar may not stand on a push block's initial cell");
            Assert.IsNotNull(withReset);
        }

        [Test]
        public void Validator_RejectsBlockResetOnStartGoalOrALinkEndpoint()
        {
            DungeonEditor e = EditUtil.New();
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "e90", Type = EntityType.BlockReset, Pos = d.Start.Pos });
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.InvalidBlockResetPlacement), "start");

            d = e.Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "e90", Type = EntityType.BlockReset, Pos = d.Goal.Pos });
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.InvalidBlockResetPlacement), "goal");

            d = e.Snapshot();
            d.Links.Add(new LinkData
            {
                From = new EndpointData { Room = "r1", Pos = new GridPos(2, 2) },
                To = new EndpointData { Room = "r1", Pos = new GridPos(7, 2) }
            });
            d.Rooms[0].Entities.Add(new EntityData { Id = "e90", Type = EntityType.BlockReset, Pos = new GridPos(7, 2) });
            Assert.IsTrue(DungeonValidator.Validate(d).Any(x => x.Code == ValidationCode.InvalidBlockResetPlacement), "link end");
        }

        [Test]
        public void Validator_DoesNotThrow_OnBrokenBlockResetEntities()
        {
            DungeonEditor e = EditUtil.New();
            DungeonData d = e.Snapshot();
            d.Rooms[0].Entities.Add(new EntityData { Id = "e90", Type = EntityType.BlockReset, Pos = new GridPos(-1, 40) });
            d.Rooms[0].Entities.Add(null);
            d.Rooms[0].Tiles[2] = null;
            Assert.DoesNotThrow(() => DungeonValidator.Validate(d));
        }

        // ---- 편집 ----

        [Test]
        public void Palette_AllowsBlockReset()
        {
            Assert.IsTrue(EditorPalette.IsAllowed(EntityType.BlockReset));
        }

        [Test]
        public void Editor_AllowsOnlyOneBlockResetPerRoom_AndFailsAtomically()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            EditUtil.AssertFailsAtomically(e, () => e.PlaceEntity("r1", EntityType.BlockReset, 6, 3), EditError.LimitReached);
            EditUtil.AssertInvariants(e);
        }

        [Test]
        public void Editor_ErasingTheReset_FreesTheLimit()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            EditUtil.AssertOk(e.RemoveEntity(id));
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.BlockReset, 6, 3));
        }

        [Test]
        public void Editor_UndoOfPlacingAReset_FreesTheLimit()
        {
            string id;
            DungeonEditor e = WithReset(out id);
            EditUtil.AssertOk(e.Undo());
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.BlockReset, 6, 3));
        }

        [Test]
        public void Editor_CannotPlaceTheResetOnTheStartCell_OrOnAnotherEntity()
        {
            DungeonEditor e = EditUtil.New();
            EditUtil.AssertFailsAtomically(e, () => e.PlaceEntity("r1", EntityType.BlockReset, 1, 1), EditError.ReservedCell);
            EditUtil.AssertOk(e.PlaceEntity("r1", EntityType.PushBlock, 4, 3));
            EditUtil.AssertFailsAtomically(e, () => e.PlaceEntity("r1", EntityType.BlockReset, 4, 3), EditError.Occupied);
        }

        // ---- 비용 ----

        [Test]
        public void EconomyTable_BlockReset_CostsNothing()
        {
            ElementEconomy el;
            Assert.IsTrue(EconomyTable.TryGetElement("block_reset", out el));
            Assert.AreEqual(Resources.Zero, el.Build);
            Assert.AreEqual(Resources.Zero, el.UpkeepPerHour);
        }

        [Test]
        public void Budget_AddingTheReset_DoesNotChangeTheQuote()
        {
            DungeonEditor plain = EditUtil.New();
            string id;
            DungeonEditor withReset = WithReset(out id);
            BudgetQuote a = DungeonBudget.Quote(plain.Snapshot(), null);
            BudgetQuote b = DungeonBudget.Quote(withReset.Snapshot(), null);
            Assert.AreEqual(a.Total, b.Total);
            Assert.AreEqual(a.UpkeepPerHour, b.UpkeepPerHour);
        }
    }
}
