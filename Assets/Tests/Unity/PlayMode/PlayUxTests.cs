using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m4-1-play-ux.md §5 조건 8: 밀기 블록 리셋(F), 벽 컷어웨이, 포털과 라벨. AutoTick=false, 입력은 Tick/Interact/Pump로 직접 넣는다.
    /// </summary>
    public class PlayUxTests
    {
        // 한 줄 복도: 블록을 서쪽으로 두 번 밀어 열쇠 주머니 (5,0)에 오르면 블록이 문(2,1) 앞에 끼는 구성. 기둥 (4,0)이 있어 F로 푼다(기둥은 블록의 초기 칸 (6,1)과 인접하지 않는다).
        private const string Corridor = @"{
  ""schemaVersion"": 1, ""id"": ""d-reset"", ""name"": ""reset corridor"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ {
    ""id"": ""r1"", ""size"": { ""w"": 10, ""h"": 3 },
    ""tiles"": [ ""####..####"", ""#........#"", ""##########"" ],
    ""entities"": [
      { ""id"": ""d1"", ""type"": ""door_locked"", ""pos"": [2, 1], ""params"": { ""lock"": ""key_small"" } },
      { ""id"": ""k1"", ""type"": ""key_small"", ""pos"": [5, 0] },
      { ""id"": ""b1"", ""type"": ""push_block"", ""pos"": [6, 1] },
      { ""id"": ""p1"", ""type"": ""block_reset"", ""pos"": [4, 0] }
    ]
  } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [8, 1] },
  ""goal"": { ""room"": ""r1"", ""pos"": [1, 1], ""type"": ""exit"" }
}";

        // 7x7 열린 방 + 안쪽 벽 (2,4)와 (4,2). 시작 (3,3): (2,4)는 카메라 쪽 컷어웨이 안, (4,2)는 밖이다.
        private const string CutawayRoom = @"{
  ""schemaVersion"": 1, ""id"": ""d-cut"", ""name"": ""cutaway"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 7, ""h"": 7 },
    ""tiles"": [ ""#######"", ""#.....#"", ""#...#.#"", ""#.....#"", ""#.#...#"", ""#.....#"", ""#######"" ], ""entities"": [] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [3, 3] },
  ""goal"": { ""room"": ""r1"", ""pos"": [5, 5], ""type"": ""exit"" }
}";

        // 두 방과 링크, 스위치 문. 라벨과 포털 개수를 센다.
        private const string TwoRooms = @"{
  ""schemaVersion"": 1, ""id"": ""d-2r"", ""name"": ""two rooms"", ""author"": { ""id"": ""u1"", ""name"": ""a"" },
  ""rooms"": [
    { ""id"": ""r1"", ""size"": { ""w"": 5, ""h"": 4 }, ""tiles"": [ ""#####"", ""#...#"", ""#...#"", ""#####"" ],
      ""entities"": [ { ""id"": ""s1"", ""type"": ""switch"", ""pos"": [1, 1], ""params"": { ""targets"": [ ""ds1"" ] } },
                      { ""id"": ""ds1"", ""type"": ""door_switch"", ""pos"": [3, 1] } ] },
    { ""id"": ""r2"", ""size"": { ""w"": 4, ""h"": 4 }, ""tiles"": [ ""####"", ""#..#"", ""#..#"", ""####"" ], ""entities"": [] } ],
  ""links"": [ { ""from"": { ""room"": ""r1"", ""pos"": [3, 2] }, ""to"": { ""room"": ""r2"", ""pos"": [1, 1] } } ],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 2] },
  ""goal"": { ""room"": ""r2"", ""pos"": [2, 2], ""type"": ""exit"" }
}";

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            ViewSetting.Reset();
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private PlayBootstrap Boot(string json)
        {
            _root = new GameObject("PlayUxTest");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            Assert.IsTrue(b.Initialize(json, null));
            return b;
        }

        /// <summary>한 행동을 끝까지 한다: 이동이면 칸 하나(11틱, 마지막 틱은 입력 없음), 상호작용이면 즉시.</summary>
        private static void Act(PlayBootstrap b, PlayAction action)
        {
            if (action == PlayAction.Interact)
            {
                Assert.IsTrue(b.Interact(), "the reset was refused");
                return;
            }

            Assert.IsTrue(b.DrivePath(new List<PlayAction> { action }), "move " + action);
            for (int t = 0; t < 20; t++)
            {
                b.Tick(null); // 블록을 따라 들어가는 중이면 끝까지 간다
            }

            Assert.IsFalse(b.Motion.IsFollowing);
        }

        private static List<PlayAction> SolverPath(PlayBootstrap b)
        {
            SolveResult r = DungeonSolver.Solve(b.Session.Dungeon, new SolverOptions(), new ManualClock(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(SolveStatus.Solvable, r.Status);
            return r.Path;
        }

        // ---- 밀기 블록 리셋 ----

        [UnityTest]
        public IEnumerator Interact_ReturnsTheBlockToItsInitialCell_OnScreen_AndTheProofReplays()
        {
            PlayBootstrap b = Boot(Corridor);
            yield return null;
            List<PlayAction> path = SolverPath(b);
            Assert.AreEqual(1, path.Count(m => m == PlayAction.Interact));
            int fIndex = path.IndexOf(PlayAction.Interact);

            // F 직전까지(최단 해답이 어떤 경로든): 블록은 초기 칸에서 밀려 나 있고 플레이어는 기둥과 접촉 중이다.
            for (int i = 0; i < fIndex; i++)
            {
                Act(b, path[i]);
            }

            GameObject block = b.Room.EntityObject("b1");
            Assert.IsNotNull(block);
            CellRef pushed = b.Session.BlockPosition("b1");
            Assert.AreNotEqual(new CellRef("r1", 6, 1), pushed, "the block is away from its initial cell");
            Vector3 stuck = RoomLayout.CellToWorld(pushed.X, pushed.Y);
            Assert.AreEqual(stuck.x, block.transform.localPosition.x, 1e-4f, "the view shows the pushed block");
            Assert.AreEqual(stuck.z, block.transform.localPosition.z, 1e-4f);
            Assert.IsTrue(b.InteractPromptVisible, "touching the pillar shows the F prompt");

            Act(b, PlayAction.Interact);
            Vector3 home = RoomLayout.CellToWorld(6, 1);
            Assert.AreEqual(home.x, block.transform.localPosition.x, 1e-4f, "the block is back on screen");
            Assert.AreEqual(home.z, block.transform.localPosition.z, 1e-4f);
            Assert.AreEqual(new CellRef("r1", 6, 1), b.View.Blocks["b1"]);
            Assert.AreEqual(new CellRef("r1", 6, 1), b.Session.BlockPosition("b1"), "the view and the session agree");

            for (int i = fIndex + 1; i < path.Count; i++)
            {
                Act(b, path[i]);
            }

            Assert.IsTrue(b.ClearedShown);
            Assert.IsNotNull(b.ClearedProof);
            StringAssert.Contains("F", b.ClearedProof.Moves);
            Assert.IsTrue(ClearProofVerifier.Verify(b.Session.Dungeon, b.ClearedProof).Valid, "the recorded proof replays with F");
        }

        [UnityTest]
        public IEnumerator PushedBlock_SlidesToTheNextCell_OnScreen_WhileTheRuleMovesItAtOnce()
        {
            PlayBootstrap b = Boot(Corridor);
            yield return null;
            GameObject block = b.Room.EntityObject("b1");
            Vector3 from = RoomLayout.CellToWorld(6, 1);
            Vector3 to = RoomLayout.CellToWorld(5, 1);

            // 서쪽으로 밀 때까지 걷는다.
            int guard = 0;
            while (b.Session.BlockPosition("b1").X == 6)
            {
                b.Tick(MoveDirection.Left);
                Assert.Less(++guard, 200, "the push never happened");
            }

            Assert.AreEqual(new CellRef("r1", 5, 1), b.Session.BlockPosition("b1"), "the rule moves the block at once");
            Assert.AreEqual(1, b.Room.SlidingBlockCount);
            Assert.AreEqual(from.x, block.transform.localPosition.x, 1e-4f, "the view starts at the old cell");

            b.Tick(null); // 밀기 뒤에는 손을 뗀다(다시 밀지 않게)
            float x = block.transform.localPosition.x;
            Assert.IsTrue(x < from.x - 1e-4f || x > from.x + 1e-4f, "the block left the old cell");
            Assert.IsTrue((x - from.x) * (to.x - from.x) > 0f && Mathf.Abs(x - from.x) < Mathf.Abs(to.x - from.x), "the block is between the cells");

            for (int t = 1; t < RoomView.BlockSlideTicks; t++)
            {
                b.Tick(null);
            }

            Assert.AreEqual(0, b.Room.SlidingBlockCount, "the slide ended");
            Assert.AreEqual(to.x, block.transform.localPosition.x, 1e-4f, "the view reaches the new cell");
            Assert.AreEqual(to.z, block.transform.localPosition.z, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Interact_IsRefused_WhenNotTouchingThePillar_EvenWhileWalking()
        {
            PlayBootstrap b = Boot(Corridor);
            yield return null;
            Assert.IsFalse(b.InteractPromptVisible, "far from the pillar");
            Assert.IsFalse(b.Interact(), "not touching");
            int history = b.Session.History.Count;

            b.Tick(MoveDirection.Left); // 걷기 시작한다(칸은 아직 그대로)
            Assert.IsTrue(b.Motion.Walking);
            Assert.IsFalse(b.Interact(), "F does nothing away from the pillar");
            Assert.IsFalse(b.InteractPromptVisible);
            Assert.AreEqual(history, b.Session.History.Count, "nothing was recorded");
            StringAssert.Contains("F: interact", b.HudText);
        }

        // ---- 벽 컷어웨이 ----

        [UnityTest]
        public IEnumerator Cutaway_LowersTheWallInFrontOfThePlayer_ThenRestoresItWhenThePlayerLeaves()
        {
            PlayBootstrap b = Boot(CutawayRoom);
            yield return null;
            // 시작 (3,3): 안쪽 벽 (2,4)는 컷어웨이 안(dx -1, dy +1), (4,2)는 밖(dx +1, dy -1).
            Assert.AreEqual(RoomLayout.CutawayWallHeight, b.Room.WallHeightNow(2, 4), 1e-4f, "snapped when the room is built");
            Assert.AreEqual(RoomLayout.NormalWallHeight, b.Room.WallHeightNow(4, 2), 1e-4f);

            // 위로 두 칸: 플레이어 (3,1). (2,4)는 dy=3으로 범위 밖이 되어 목표가 보통 높이로 돌아온다.
            Act(b, PlayAction.Up);
            Act(b, PlayAction.Up);
            b.Pump(0f);
            Assert.AreEqual(RoomLayout.NormalWallHeight, b.Room.WallHeightTarget(2, 4), 1e-4f, "the target is recalculated when the cell changes");
            float before = b.Room.WallHeightNow(2, 4);
            b.Pump(0.01f);
            float mid = b.Room.WallHeightNow(2, 4);
            Assert.Greater(mid, before, "the wall rises smoothly, not in one pop");
            Assert.Less(mid, RoomLayout.NormalWallHeight);
            b.Pump(1f);
            Assert.AreEqual(RoomLayout.NormalWallHeight, b.Room.WallHeightNow(2, 4), 1e-4f);
        }

        [UnityTest]
        public IEnumerator Cutaway_DoesNotRecalculate_WhileThePlayerStaysInTheSameCell()
        {
            PlayBootstrap b = Boot(CutawayRoom);
            yield return null;
            float target = b.Room.WallHeightTarget(2, 4);
            for (int i = 0; i < 5; i++)
            {
                b.Pump(0.016f);
                Assert.AreEqual(target, b.Room.WallHeightTarget(2, 4), 1e-6f);
                Assert.AreEqual(target, b.Room.WallHeightNow(2, 4), 1e-6f, "nothing animates when nothing changed");
            }
        }

        // ---- 시점 전환 (docs/specs/viewpoint.md) ----

        [UnityTest]
        public IEnumerator ViewChange_ReAimsTheCamera_AndReworksTheWallHeights()
        {
            PlayBootstrap b = Boot(CutawayRoom);
            yield return null;
            Camera cam = UnityEngine.Object.FindFirstObjectByType<Camera>();
            Assert.IsNotNull(cam);
            Assert.AreEqual(35f, cam.transform.eulerAngles.x, 0.01f, "starts as the quarter view");
            Assert.AreEqual(RoomLayout.LowWallHeight, b.Room.WallHeightNow(0, 3), 1e-4f, "the west column is a near edge in the quarter view");

            ViewSetting.Current = ViewPresets.Top60;
            b.Pump(0f);
            Assert.AreEqual(60f, cam.transform.eulerAngles.x, 0.01f);
            Assert.AreEqual(0f, cam.transform.eulerAngles.y, 0.01f);
            Assert.AreEqual(RoomLayout.NormalWallHeight, b.Room.WallHeightNow(0, 3), 1e-4f, "in the front view only the south row is low");
            Assert.AreEqual(RoomLayout.LowWallHeight, b.Room.WallHeightNow(3, 6), 1e-4f);

            ViewSetting.Current = ViewPresets.Top60Persp;
            b.Pump(0f);
            Assert.IsFalse(cam.orthographic);
            Assert.AreEqual(30f, cam.fieldOfView, 0.01f);

            ViewSetting.Current = ViewPresets.Quarter;
            b.Pump(0f);
            Assert.IsTrue(cam.orthographic);
            Assert.AreEqual(RoomLayout.LowWallHeight, b.Room.WallHeightNow(0, 3), 1e-4f, "back to the quarter rules");
        }

        // ---- 포털과 라벨 ----

        [UnityTest]
        public IEnumerator Portals_AndSwitchDoorLabels_AreDrawnAsDecor_NotCountedAsRoomObjects()
        {
            PlayBootstrap b = Boot(TwoRooms);
            yield return null;
            // r1: 링크 끝점 하나(링 + 기둥 + 목적지 라벨 = 3), 스위치 S1과 문 D1 라벨(2).
            Assert.AreEqual(5, b.Room.DecorCount);
            DungeonData d = b.Session.Dungeon;
            RoomData r1 = d.Rooms[0];
            Assert.AreEqual(RoomView.ExpectedObjectCount(d, r1, b.View), b.Room.ObjectCount, "decor does not change the room object count");

            // 스위치 (1,1)를 눌러 문을 연다: 문 라벨은 사라진다.
            Act(b, PlayAction.Up);
            Assert.IsTrue(b.Session.IsEntityGone("ds1"));
            Assert.AreEqual(4, b.Room.DecorCount, "the opened door's label is gone");
        }

        [UnityTest]
        public IEnumerator Portals_AreRebuiltForTheNewRoom_WhenTheLinkIsTaken()
        {
            PlayBootstrap b = Boot(TwoRooms);
            yield return null;
            // (1,2) -> 오른쪽 두 칸: (3,2)는 링크 끝점이라 r2 (1,1)로 넘어간다.
            Act(b, PlayAction.Right);
            Act(b, PlayAction.Right);
            Assert.AreEqual("r2", b.Room.RoomId);
            Assert.AreEqual(3, b.Room.DecorCount, "r2 has the other end of the link: ring, beam and its label");
        }
    }
}
