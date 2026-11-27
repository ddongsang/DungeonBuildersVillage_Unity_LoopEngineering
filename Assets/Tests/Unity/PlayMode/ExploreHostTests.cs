using System.Collections;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Play;
using DBV.Core.Dungeon.Share;
using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/m6-2-share-ui.md §4.3 (4단계): 가져온 던전 탐험. PlayBootstrap은 AutoTick=false로 두고 Tick(held)를 직접 넣는다.
    /// 씬 로더는 가짜이고 저장소는 메모리다.
    /// </summary>
    public class ExploreHostTests
    {
        private GameObject _root;

        private sealed class FakeLoader : ISceneLoader
        {
            public readonly List<SceneId> Loaded = new List<SceneId>();

            public void Load(SceneId scene)
            {
                Loaded.Add(scene);
            }
        }

        [SetUp]
        public void SetUp()
        {
            SceneArgs.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }

            SceneArgs.Reset();
        }

        private static IClock Clock()
        {
            return new ManualClock(new System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc));
        }

        /// <summary>풀 수 있는 던전을 Imported 저장소에 넣고 키를 돌려준다.</summary>
        private static string Import(MemoryDungeonStorage target, string name, ulong seed)
        {
            DungeonData d = DungeonEditor.NewDungeon(new SplitMixRandom(seed), "t", "Tester").Snapshot();
            d.Name = name;
            SolveResult solved = DungeonSolver.Solve(d, new SolverOptions(), Clock());
            var source = new MemoryDungeonStorage();
            source.TryWrite(StorageKind.Saved, "src", DungeonWriter.Write(d), ClearProofJson.Write(ClearProof.FromMoves(solved.Path)));
            ImportResult r = ShareImporter.Import(ShareExporter.Export(source, "src", Clock()).Code, target, Clock());
            Assert.IsTrue(r.Ok, r.Error.ToString());
            return r.Key;
        }

        private sealed class Rig
        {
            public ExploreHost Host;
            public PlayBootstrap Play;
            public MemoryDungeonStorage Storage = new MemoryDungeonStorage();
            public FakeLoader Loader = new FakeLoader();
        }

        private Rig NewRig()
        {
            var rig = new Rig();
            _root = new GameObject("TestExplore");
            rig.Play = _root.AddComponent<PlayBootstrap>();
            rig.Play.AutoTick = false;
            rig.Host = _root.AddComponent<ExploreHost>();
            return rig;
        }

        private static bool Begin(Rig r, string key)
        {
            return r.Host.Begin(r.Storage, new SceneFlow(r.Loader), r.Play, key, true);
        }

        private static void PlayPath(PlayBootstrap play, List<PlayAction> path)
        {
            int total = path.Count * PlayerMotion.TicksPerCell + 1;
            for (int t = 1; t <= total; t++)
            {
                int step = (t - 1) / PlayerMotion.TicksPerCell;
                play.Tick(step < path.Count ? (MoveDirection?)path[step].ToDirection() : null);
            }
        }

        private static string Snapshot(MemoryDungeonStorage s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (StorageKind kind in new[] { StorageKind.Saved, StorageKind.Draft, StorageKind.Imported })
            {
                foreach (string key in s.List(kind))
                {
                    string d;
                    string p;
                    s.TryRead(kind, key, out d, out p);
                    sb.Append(kind).Append(':').Append(key).Append(':').Append(d).Append(':').Append(p).Append('|');
                }
            }

            return sb.ToString();
        }

        [UnityTest]
        public IEnumerator Begin_StartsTheImportedDungeon()
        {
            Rig r = NewRig();
            string key = Import(r.Storage, "Alpha", 7);
            yield return null;

            Assert.IsTrue(Begin(r, key));

            Assert.IsNotNull(r.Host.Play.Session);
            Assert.AreEqual("Alpha", r.Host.Play.Session.Dungeon.Name);
            Assert.IsFalse(r.Host.Finished);
            Assert.AreEqual(0, r.Loader.Loaded.Count);
            Assert.IsNotNull(r.Host.ExitButton);
        }

        [UnityTest]
        public IEnumerator Clearing_ShowsAResult_ThenReturnsToTheVillage_WithTheMoveCount_AndSavesNothing()
        {
            Rig r = NewRig();
            string key = Import(r.Storage, "Alpha", 7);
            yield return null;
            Assert.IsTrue(Begin(r, key));
            string before = Snapshot(r.Storage);

            SolveResult solved = DungeonSolver.Solve(r.Play.Session.Dungeon, new SolverOptions(), Clock());
            PlayPath(r.Play, solved.Path);
            Assert.IsNotNull(r.Play.ClearedProof);
            r.Host.Poll();

            Assert.IsTrue(r.Host.Cleared);
            Assert.IsFalse(r.Host.Finished, "the result screen waits for the player");
            Assert.AreEqual(0, r.Loader.Loaded.Count, "no instant return");
            Assert.IsFalse(r.Play.AutoTick, "input stops once cleared");
            StringAssert.StartsWith("Cleared! (", r.Host.ResultText);
            Assert.IsNotNull(r.Host.ReturnButton);
            Assert.IsFalse(r.Host.ExitButton.gameObject.activeSelf);

            r.Host.ReturnButton.onClick.Invoke();

            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
            Assert.AreEqual("Cleared! (" + r.Play.ClearedProof.Moves.Length + " moves)", SceneArgs.Notice);
            Assert.IsTrue(r.Host.Finished);
            Assert.AreEqual(before, Snapshot(r.Storage), "exploring saves nothing");

            r.Host.Poll();
            r.Host.Exit();
            Assert.AreEqual(1, r.Loader.Loaded.Count, "the village is requested only once");
        }

        [UnityTest]
        public IEnumerator Exit_ReturnsToTheVillage_WithoutANotice()
        {
            Rig r = NewRig();
            string key = Import(r.Storage, "Alpha", 7);
            yield return null;
            Begin(r, key);

            r.Host.ExitButton.onClick.Invoke();

            CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
            Assert.IsNull(SceneArgs.Notice);
        }

        [UnityTest]
        public IEnumerator BadKeys_AndDamagedFiles_ReturnToTheVillage_WithANotice_AndNeverStart()
        {
            string[] keys = { "inothere00000", "../evil", string.Empty, null };
            foreach (string key in keys)
            {
                Rig r = NewRig();
                yield return null;
                Assert.IsFalse(Begin(r, key), "key: " + key);
                CollectionAssert.AreEqual(new[] { SceneId.Village }, r.Loader.Loaded);
                Assert.AreEqual(ShareImportActions.DamagedText, SceneArgs.Notice);
                Assert.IsNull(r.Play.Session, "no dungeon is started");
                ViewObjects.Dispose(_root);
                _root = null;
                SceneArgs.Reset();
            }

            // 디스크에서 바뀐 파일.
            Rig damaged = NewRig();
            string good = Import(damaged.Storage, "Alpha", 7);
            Assert.IsTrue(damaged.Storage.TryWrite(StorageKind.Imported, good, "{ broken", "{}"));
            yield return null;
            Assert.IsFalse(Begin(damaged, good));
            CollectionAssert.AreEqual(new[] { SceneId.Village }, damaged.Loader.Loaded);
            Assert.AreEqual(ShareImportActions.DamagedText, SceneArgs.Notice);
            Assert.IsNull(damaged.Play.Session);
        }

        [Test]
        public void Installer_OnlyActsOnThePlaySceneWithAPendingKey()
        {
            Assert.IsTrue(ExploreInstaller.ShouldInstall(UnitySceneLoader.PlaySceneName, "iabc"));
            Assert.IsFalse(ExploreInstaller.ShouldInstall(UnitySceneLoader.PlaySceneName, null), "standalone PlayScene keeps its own dungeon");
            Assert.IsFalse(ExploreInstaller.ShouldInstall(UnitySceneLoader.EditorSceneName, "iabc"));
            Assert.IsFalse(ExploreInstaller.ShouldInstall(UnitySceneLoader.VillageSceneName, "iabc"));
            Assert.IsFalse(ExploreInstaller.ShouldInstall("SomeOtherScene", "iabc"));
        }

        [Test]
        public void Installer_WithoutAKey_DoesNothing_AndKeepsOthersUntouched()
        {
            SceneArgs.Reset();
            ExploreInstaller.OnSceneLoaded(UnitySceneLoader.PlaySceneName);
            Assert.IsNull(GameObject.Find("ExploreHost"), "the installer creates an object named ExploreHost");

            // 다른 씬에서는 대기 중인 키를 꺼내지 않는다.
            SceneArgs.SetExploreKey("iabc");
            ExploreInstaller.OnSceneLoaded(UnitySceneLoader.VillageSceneName);
            Assert.AreEqual("iabc", SceneArgs.PendingExploreKey);
            Assert.IsNull(GameObject.Find("ExploreHost"), "the installer creates an object named ExploreHost");
        }
    }
}
