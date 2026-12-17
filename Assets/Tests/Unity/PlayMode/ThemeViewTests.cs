using System.Collections;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/combat-and-look.md §4.4: 방 컨셉이 플레이 화면(타일, 장식, 빛)과 에디터 버튼에 배선됐는가.</summary>
    public class ThemeViewTests
    {
        private GameObject _root;

        private sealed class FakePointer : IEditorPointer
        {
            public Vector2 Position { get; set; }
            public bool PressedThisFrame { get; set; }
            public bool ReleasedThisFrame { get; set; }
            public bool CancelPressedThisFrame { get; set; }
            public bool IsOverUi { get; set; }
            public bool PrimaryHeld { get; set; }
            public bool MiddleHeld { get; set; }
            public float ScrollY { get; set; }
            public int TouchCount { get; set; }
            public Vector2 TouchA { get; set; }
            public Vector2 TouchB { get; set; }
            public bool RotatePressedThisFrame { get; set; }
            public bool RepeatHeld { get; set; }
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private static string TwoRooms(string themeA, string themeB)
        {
            return "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                   "{\"id\":\"r1\",\"size\":{\"w\":10,\"h\":6},\"theme\":\"" + themeA + "\",\"tiles\":[\"##########\",\"#........#\",\"#........#\",\"#........#\",\"#........#\",\"##########\"],\"entities\":[]}," +
                   "{\"id\":\"r2\",\"size\":{\"w\":6,\"h\":4},\"theme\":\"" + themeB + "\",\"tiles\":[\"######\",\"#....#\",\"#....#\",\"######\"],\"entities\":[]}]," +
                   "\"links\":[{\"from\":{\"room\":\"r1\",\"pos\":[8,1]},\"to\":{\"room\":\"r2\",\"pos\":[1,1]}}]," +
                   "\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r2\",\"pos\":[4,2],\"type\":\"exit\"}}";
        }

        [UnityTest]
        public IEnumerator PlayScreen_UsesEachRoomsTheme_ForLightAndScenery()
        {
            _root = new GameObject("TestTheme");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            Assert.IsTrue(b.Initialize(TwoRooms("forest", "water"), null));
            yield return null;
            Assert.AreEqual(RoomTheme.Forest, b.Room.Theme);
            Assert.AreEqual(RoomTheme.Forest, b.AppliedTheme);
            Assert.AreEqual(ArtManifest.LookFor(RoomTheme.Forest).Ambient, RenderSettings.ambientLight);
            Assert.AreEqual(ArtManifest.LookFor(RoomTheme.Forest).Background, b.ViewCamera.backgroundColor);
            Assert.AreEqual(RoomDecor.Plan(b.Session.Dungeon, b.Session.Dungeon.Rooms[0]).Count, b.Room.SceneryCount, "every planned decor is built");
            Assert.Greater(b.Room.SceneryCount, 0, "forest scenery");
            Assert.AreEqual(RoomView.ExpectedObjectCount(b.Session.Dungeon, b.Session.Dungeon.Rooms[0], b.View), b.Room.ObjectCount,
                "scenery is not counted as room objects");

            for (int t = 0; t < 200 && b.Session.RoomId == "r1"; t++)
            {
                b.Tick(1, 0);
            }

            Assert.AreEqual("r2", b.Room.RoomId);
            Assert.AreEqual(RoomTheme.Water, b.AppliedTheme, "the light follows the new room");
            Assert.AreEqual(ArtManifest.LookFor(RoomTheme.Water).Ambient, RenderSettings.ambientLight);
        }

        [UnityTest]
        public IEnumerator EditorButton_CyclesTheTheme_AndUndoRestoresIt()
        {
            _root = new GameObject("TestEditor");
            EditorBootstrap b = _root.AddComponent<EditorBootstrap>();
            b.AutoPointer = false;
            b.TestPlayUsesRealInput = false;
            b.Initialize(DungeonEditor.NewDungeon(new SplitMixRandom(7), "t", "Tester"), new MemoryDungeonStorage(), new FakePointer(),
                new CoreResources(1000, 1000, 0));
            yield return null;
            string room = b.CurrentRoomId;
            Assert.AreEqual(RoomTheme.Stone, b.Editor.RoomThemeOf(room));
            b.CycleRoomTheme();
            Assert.AreEqual(RoomTheme.Forest, b.Editor.RoomThemeOf(room));
            StringAssert.Contains(UiText.Get("editor.theme.forest"), b.Message);
            b.CycleRoomTheme();
            Assert.AreEqual(RoomTheme.Water, b.Editor.RoomThemeOf(room));
            b.Undo();
            Assert.AreEqual(RoomTheme.Forest, b.Editor.RoomThemeOf(room), "theme changes are undoable");
        }
    }
}
