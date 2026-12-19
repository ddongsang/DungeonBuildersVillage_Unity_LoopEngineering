using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m4-unity-view.md §6 PlayMode 굵은 시나리오 5개. 전부 AutoTick=false, 입력은 Tick(held)로 직접 넣는다
    /// (프레임 대기와 실제 키 입력 없음, 그래서 타이밍에 흔들리지 않는다).
    /// </summary>
    public class PlayBootstrapTests
    {
        private const string DungeonPath = "Assets/Content/Dungeons/first_dungeon.json";
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private static TextAsset LoadDungeon()
        {
#if UNITY_EDITOR
            return AssetDatabase.LoadAssetAtPath<TextAsset>(DungeonPath);
#else
            return null;
#endif
        }

        private PlayBootstrap Boot()
        {
            var text = LoadDungeon();
            Assert.IsNotNull(text, "content dungeon missing: " + DungeonPath);
            _root = new GameObject("TestBootstrap");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            b.Peaceful = true; // 이 시험들은 솔버 경로로 칸 규칙 흐름만 본다(보스 목표 던전이라 전투가 끼면 경로만으로 못 깬다).
            Assert.IsTrue(b.Initialize(text.text, null));
            return b;
        }

        private static List<PlayAction> SolverPath(PlayBootstrap b)
        {
            SolveResult r = DungeonSolver.Solve(b.Session.Dungeon, new SolverOptions(), new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc)));
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            return r.Path;
        }

        /// <summary>경로를 "계속 누름"으로 바꿔 넣는다. 반환값은 지나간 방 id의 순서(중복 제거).</summary>
        private static List<string> Play(PlayBootstrap b, List<PlayAction> path, int steps)
        {
            var rooms = new List<string> { b.Room.RoomId };
            var follower = new PathFollower(b.Session, path.GetRange(0, steps));
            for (int t = 0; t < 200 * (steps + 1) && !follower.Done; t++)
            {
                int x, y;
                bool interact;
                follower.Next(out x, out y, out interact);
                if (interact)
                {
                    b.Interact();
                }
                else
                {
                    b.Tick(x, y);
                }

                if (rooms[rooms.Count - 1] != b.Room.RoomId)
                {
                    rooms.Add(b.Room.RoomId);
                }
            }

            return rooms;
        }

        private static int ExpectedObjects(PlayBootstrap b)
        {
            foreach (RoomData room in b.Session.Dungeon.Rooms)
            {
                if (room.Id == b.Room.RoomId)
                {
                    return RoomView.ExpectedObjectCount(b.Session.Dungeon, room, b.View);
                }
            }

            return -1;
        }

        // 시나리오 1
        [UnityTest]
        public IEnumerator Boot_BuildsStartRoom_AndPlacesPlayerAtStart()
        {
            PlayBootstrap b = Boot();
            yield return null;
            DungeonData d = b.Session.Dungeon;
            Assert.AreEqual(d.Start.Room, b.Room.RoomId);
            Assert.Greater(b.Room.ObjectCount, 0);
            Assert.AreEqual(ExpectedObjects(b), b.Room.ObjectCount);
            Vector3 p = b.PlayerObject.transform.localPosition;
            Assert.AreEqual(d.Start.Pos.X, p.x, 0.001f);
            Assert.AreEqual(-d.Start.Pos.Y, p.z, 0.001f);
        }

        // 시나리오 2
        [UnityTest]
        public IEnumerator SolverPath_AsHeldKey_ClearsDungeon_AndShowsClear()
        {
            PlayBootstrap b = Boot();
            yield return null;
            List<PlayAction> path = SolverPath(b);
            Play(b, path, path.Count);
            Assert.IsTrue(b.Session.IsCleared);
            Assert.IsTrue(b.ClearedShown);
            StringAssert.Contains("CLEARED", b.HudText);
        }

        // 시나리오 3
        [UnityTest]
        public IEnumerator BlockedDirection_StopsTheBodyAtTheWall()
        {
            // docs/specs/_archive/combat-and-look.md §6: 칸 이동 전제(위치 그대로)를 대체한다. 자유 이동에서는 몸이 벽에 닿을 때까지 간다.
            PlayBootstrap b = Boot();
            yield return null;
            Vector3 before = b.PlayerObject.transform.localPosition;
            for (int i = 0; i < 20; i++)
            {
                b.Tick(MoveDirection.Up); // 시작 칸 위는 벽
            }

            b.UpdatePlayerTransform();
            Assert.IsFalse(b.Motion.Walking, "pinned against the wall");
            Assert.AreEqual(0, b.Session.MoveCount);
            Vector3 after = b.PlayerObject.transform.localPosition;
            Assert.AreEqual(before.x, after.x, 1e-4f);
            float gap = 0.5f - (float)PlayTuning.PlayerRadius / PlayTuning.CellUnits;
            Assert.AreEqual(before.z + gap, after.z, 0.002f, "the body touches the wall and goes no further");
        }

        // 시나리오 4
        [UnityTest]
        public IEnumerator RoomChange_RebuildsRoomAndReframesCamera()
        {
            PlayBootstrap b = Boot();
            yield return null;
            List<PlayAction> path = SolverPath(b);
            List<string> rooms = Play(b, path, path.Count);
            CollectionAssert.AreEqual(new[] { "r1", "r2", "r3" }, rooms);

            Assert.AreEqual("r3", b.Room.RoomId);
            Assert.AreEqual(ExpectedObjects(b), b.Room.ObjectCount);
            // 카메라 거리는 9x7 기준으로 고정이고, 기준보다 작은 r3(9x5)는 방 중앙을 본다(docs/specs/_archive/viewpoint.md §8 Q6).
            CameraFrame f = QuarterViewCamera.PlayFrame(new Vector3(4f, 0f, -2f), b.ViewCamera.aspect);
            Assert.AreEqual(f.Perspective, !b.ViewCamera.orthographic);
            Assert.AreEqual(f.Position.y, b.ViewCamera.transform.position.y, 0.001f);
            Assert.AreEqual(f.Position.x, b.ViewCamera.transform.position.x, 0.001f);
            Assert.AreEqual(f.Position.z, b.ViewCamera.transform.position.z, 0.001f);
        }

        // 시나리오 5
        [UnityTest]
        public IEnumerator Restart_ReturnsToStart_WithSameObjectCount()
        {
            PlayBootstrap b = Boot();
            yield return null;
            int initialCount = b.Room.ObjectCount;
            string startRoom = b.Room.RoomId;
            List<PlayAction> path = SolverPath(b);
            Play(b, path, path.Count);
            Assert.IsTrue(b.ClearedShown);

            b.Restart();
            Assert.AreEqual(startRoom, b.Room.RoomId);
            Assert.AreEqual(initialCount, b.Room.ObjectCount);
            Assert.AreEqual(0, b.Session.MoveCount);
            Assert.IsFalse(b.ClearedShown);
            Assert.IsFalse(b.Motion.IsFollowing);
            Vector3 p = b.PlayerObject.transform.localPosition;
            DungeonData d = b.Session.Dungeon;
            Assert.AreEqual(d.Start.Pos.X, p.x, 0.001f);
            Assert.AreEqual(-d.Start.Pos.Y, p.z, 0.001f);
        }

        [UnityTest]
        public IEnumerator Hud_UsesTheCurrentLanguage()
        {
            UiLanguage original = UiText.Current;
            try
            {
                UiText.Current = UiLanguage.Ko;
                PlayBootstrap b = Boot();
                yield return null;
                StringAssert.Contains("열쇠 0", b.HudText);
                StringAssert.Contains("이동 0", b.HudText);
                StringAssert.Contains("F: 상호작용", b.HudText);
                Assert.AreEqual("F: 블록 되돌리기", PlayBootstrap.InteractPromptText);
            }
            finally
            {
                UiText.Current = original;
            }
        }

        [UnityTest]
        public IEnumerator Initialize_RejectsBadDungeon_AndBuildsNothing()
        {
            _root = new GameObject("TestBootstrapBad");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            LogAssert.Expect(LogType.Error, new Regex("DBV: dungeon load failed"));
            Assert.IsFalse(b.Initialize("{}", null));
            yield return null;
            Assert.IsNull(b.Session);
            Assert.IsNull(b.Room);
            Assert.IsNull(b.PlayerObject);
        }
    }
}
