using System.Collections;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>docs/specs/_archive/m6-7-combat-feel.md §6: 전투 손맛(예고, 맞는 순간, 숫자와 처치).</summary>
    public partial class CombatFeelTests
    {
        // 12x7 방: 시작 (1,3), 기본 적 (3,3), 보스 (8,3).
        private const string Arena = @"{
  ""schemaVersion"": 1, ""id"": ""arena"", ""name"": ""arena"", ""author"": { ""id"": ""u"", ""name"": ""u"" },
  ""rooms"": [ { ""id"": ""r1"", ""size"": { ""w"": 12, ""h"": 7 },
    ""tiles"": [ ""############"", ""#..........#"", ""#..........#"", ""#..........#"", ""#..........#"", ""#..........#"", ""############"" ],
    ""entities"": [
      { ""id"": ""e1"", ""type"": ""enemy_basic"", ""pos"": [3, 3] },
      { ""id"": ""b1"", ""type"": ""boss"", ""pos"": [8, 3] }
    ] } ],
  ""links"": [],
  ""start"": { ""room"": ""r1"", ""pos"": [1, 3] },
  ""goal"": { ""room"": ""r1"", ""pos"": [10, 1], ""type"": ""boss"" }
}";

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            FeelSetting.Reset();
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private PlayBootstrap Boot(IPlayerInput input = null)
        {
            _root = new GameObject("TestFeel");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            Assert.IsTrue(b.Initialize(Arena, input));
            return b;
        }

        /// <summary>적을 정해진 상태로 두고 화면만 맞춘다.</summary>
        private static CombatEnemy Pose(PlayBootstrap b, string id, EnemyState state, EnemyAttack attack, int ticks)
        {
            CombatEnemy e = b.Combat.Find(id);
            e.State = state;
            e.Attack = attack;
            e.StateTicks = ticks;
            e.FaceX = -1;
            e.FaceY = 0;
            b.Pump(0.001f);
            return e;
        }

        private static Vector3 ScaleOf(PlayBootstrap b, string id, string layer)
        {
            return b.CombatFx.TelegraphObject(id).transform.Find(layer).localScale;
        }

        private static Color ColorOf(PlayBootstrap b, string id, string layer)
        {
            var block = new MaterialPropertyBlock();
            b.CombatFx.TelegraphObject(id).transform.Find(layer).GetComponent<Renderer>().GetPropertyBlock(block);
            return block.GetColor("_BaseColor");
        }

        [UnityTest]
        public IEnumerator Telegraph_SlashIsTheJudgedRectangle_AndFillsUpToTheStrike()
        {
            PlayBootstrap b = Boot();
            yield return null;
            FeelSetting.SetMarker(FeelMarker.NormalSlash, true);
            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, CombatTuning.EnemyTelegraphTicks);
            Vector3 rim = ScaleOf(b, "e1", "rim");
            Assert.AreEqual(2f * CombatTuning.EnemyStrikeHalfWidth / PlayTuning.CellUnits, rim.x, 1e-4f);
            Assert.AreEqual((float)CombatTuning.EnemyStrikeReach / PlayTuning.CellUnits, rim.z, 1e-4f);
            float last = -1f;
            for (int left = CombatTuning.EnemyTelegraphTicks; left >= 1; left--)
            {
                Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, left);
                float fill = ScaleOf(b, "e1", "fill").z;
                Assert.GreaterOrEqual(fill, last);
                last = fill;
            }

            Assert.GreaterOrEqual(last, 0.95f * ScaleOf(b, "e1", "base").z, "almost full right before the strike");
        }

        [UnityTest]
        public IEnumerator Telegraph_SlamIsTheJudgedCircle()
        {
            PlayBootstrap b = Boot();
            yield return null;
            Pose(b, "b1", EnemyState.Telegraph, EnemyAttack.Slam, 1);
            float d = 2f * CombatTuning.BossSlamRadius / PlayTuning.CellUnits;
            Assert.AreEqual(d, ScaleOf(b, "b1", "rim").x, 1e-4f);
            Assert.AreEqual(d, ScaleOf(b, "b1", "rim").z, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Telegraph_ChangesColorOnStrike_AndHidesWhenInterrupted()
        {
            PlayBootstrap b = Boot();
            yield return null;
            FeelSetting.SetMarker(FeelMarker.NormalSlash, true);
            Pose(b, "e1", EnemyState.Telegraph, EnemyAttack.Slash, 10);
            Color warn = ColorOf(b, "e1", "fill");
            Pose(b, "e1", EnemyState.Strike, EnemyAttack.Slash, 3);
            Assert.AreNotEqual(warn, ColorOf(b, "e1", "fill"));
            Assert.AreEqual(1, b.CombatFx.TelegraphCount);
            Pose(b, "e1", EnemyState.Stagger, EnemyAttack.None, 10);
            Assert.AreEqual(0, b.CombatFx.TelegraphCount);
        }
    }
}
