using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>
    /// docs/specs/_archive/combat-and-look.md §4.4, §5 조건 6: 컨셉과 전투가 새로 쓰는 ArtManifest ID가 모두 실제 카탈로그(메뉴 DBV/Art/Build Catalog)에
    /// 프리팹과 함께 있고, 장식은 칸 규칙에 영향이 없는 자리에만 결정적으로 놓인다.
    /// </summary>
    public class ThemeArtTests
    {
        /// <summary>이 작업이 새로 만든 ID 전부(컨셉 타일, 장식, 보스 징표). 새 ID를 만들면 여기에 더한다.</summary>
        private static IEnumerable<string> NewIds()
        {
            var ids = new HashSet<string> { ArtManifest.MarkerBossToken };
            foreach (string theme in RoomTheme.All)
            {
                ArtManifest.ThemeLook look = ArtManifest.LookFor(theme);
                ids.Add(look.Floor);
                ids.Add(look.Wall);
                ids.Add(look.Pit);
                foreach (string id in look.FloorVariants) ids.Add(id);
                foreach (string id in look.TallDecor) ids.Add(id);
                foreach (string id in look.LowDecor) ids.Add(id);
            }

            return ids;
        }

        [Test]
        public void EveryNewId_IsInTheCatalog_WithAPrefab()
        {
            ArtCatalog catalog = Resources.Load<ArtCatalog>("ArtCatalog");
            Assert.IsNotNull(catalog, "Assets/Art/Resources/ArtCatalog.asset");
            var known = new HashSet<string>(ArtManifest.AllIds);
            var missing = new List<string>();
            foreach (string id in NewIds())
            {
                ArtCatalog.Entry entry;
                Assert.IsTrue(known.Contains(id), "no placeholder spec for " + id);
                if (!catalog.TryGet(id, out entry))
                {
                    missing.Add(id);
                }
            }

            foreach (string id in ArtManifest.AllClipIds)
            {
                AnimationClip clip;
                if (!catalog.TryGetClip(id, out clip))
                {
                    missing.Add(id);
                }
            }

            foreach (string id in ArtManifest.AllSpriteIds)
            {
                Sprite sprite;
                if (!catalog.TryGetSprite(id, out sprite))
                {
                    missing.Add(id);
                }
            }

            Assert.AreEqual(0, missing.Count, "missing from the catalog: " + string.Join(", ", missing));
        }

        [Test]
        public void UiSprites_AreNineSliced_AndBodyTextIsAtLeast16()
        {
            foreach (string id in new[] { ArtManifest.UiButton, ArtManifest.UiPanel, ArtManifest.UiBarBack, ArtManifest.UiBarFill })
            {
                Sprite sprite = ArtManifest.UiSprite(id);
                Assert.IsNotNull(sprite, id);
                Assert.AreNotEqual(Vector4.zero, sprite.border, id + " has 9-slice borders (menu DBV/Art/Import UI Sprites)");
            }

            Assert.GreaterOrEqual(UiTheme.FontBody, 16, "docs/specs/_archive/combat-and-look.md §4.6");
            Assert.GreaterOrEqual(UiTheme.FontStatus, 16);
        }

        [Test]
        public void EachTheme_HasItsOwnFloorWallAndPit()
        {
            var floors = new HashSet<string>();
            foreach (string theme in RoomTheme.All)
            {
                ArtManifest.ThemeLook look = ArtManifest.LookFor(theme);
                Assert.IsTrue(floors.Add(look.Floor), theme);
                Assert.AreEqual(look.Wall, ArtManifest.IdForTile(TileLegend.Wall, theme, 3, 4));
                Assert.AreEqual(look.Pit, ArtManifest.IdForTile(TileLegend.Pit, theme, 3, 4));
            }

            Assert.AreEqual(ArtManifest.LookFor(RoomTheme.Stone), ArtManifest.LookFor(null), "no theme is stone");
            Assert.IsNull(ArtManifest.IdForTile('?', RoomTheme.Forest, 0, 0));
        }

        private static DungeonData Sample(string theme)
        {
            string json = "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[{\"id\":\"r1\"," +
                          "\"size\":{\"w\":10,\"h\":7}," + (theme == null ? "" : "\"theme\":\"" + theme + "\",") +
                          "\"tiles\":[\"##########\",\"#........#\",\"#..~.....#\",\"#........#\",\"#....#...#\",\"#........#\",\"##########\"]," +
                          "\"entities\":[{\"id\":\"k\",\"type\":\"key_small\",\"pos\":[2,1]},{\"id\":\"e\",\"type\":\"enemy_basic\",\"pos\":[6,3]}]}]," +
                          "\"links\":[],\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r1\",\"pos\":[8,5],\"type\":\"exit\"}}";
            DungeonLoadResult r = DungeonLoader.Load(json);
            Assert.IsTrue(r.Success);
            return r.Data;
        }

        [TestCase(null)]
        [TestCase("forest")]
        [TestCase("water")]
        public void Decor_StaysOffThePuzzle_AndIsDeterministic(string theme)
        {
            DungeonData d = Sample(theme);
            RoomData room = d.Rooms[0];
            List<RoomDecor.Spot> a = RoomDecor.Plan(d, room);
            List<RoomDecor.Spot> b = RoomDecor.Plan(d, room);
            Assert.AreEqual(a.Count, b.Count);
            Assert.Greater(a.Count, 0, "some decor");
            var busy = new HashSet<string> { "2,1", "6,3", "1,1", "8,5" };
            ArtManifest.ThemeLook look = ArtManifest.LookFor(theme);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Id, b[i].Id);
                Assert.AreEqual(a[i].Position, b[i].Position);
                RoomDecor.Spot s = a[i];
                if (s.Outside)
                {
                    Assert.IsTrue(s.CellY == -1 || s.CellX == room.Size.W, "tall decor only beyond the far sides: " + s.CellX + "," + s.CellY);
                    CollectionAssert.Contains(look.TallDecor, s.Id);
                }
                else
                {
                    Assert.AreEqual(TileLegend.Floor, room.Tiles[s.CellY][s.CellX], "low decor only on floor");
                    Assert.IsFalse(busy.Contains(s.CellX + "," + s.CellY), "not on an entity, start or goal");
                    CollectionAssert.Contains(look.LowDecor, s.Id);
                }
            }
        }
    }
}
