using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using DBV.Core.Dungeon.Share;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-2-share-ui.md §6 EditMode(순수): 이름 정리, 문구표, 씬 흐름, 작업 실행.</summary>
    public class ShareUiPureTests
    {
        private sealed class FakeSceneLoader : ISceneLoader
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
            SceneArgs.Reset();
        }

        // ---- DisplayNames ----

        [Test]
        public void Sanitize_NormalNameIsUnchanged()
        {
            Assert.AreEqual("Cave of Trials", DisplayNames.Sanitize("Cave of Trials"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("‮​")]
        public void Sanitize_EmptyLikeInput_BecomesUnnamed(string raw)
        {
            Assert.AreEqual(DisplayNames.Unnamed, DisplayNames.Sanitize(raw));
        }

        [Test]
        public void Sanitize_RemovesControlAndFormatCharacters()
        {
            Assert.AreEqual("abc", DisplayNames.Sanitize("a\u0001b\u0007c"));
            Assert.AreEqual("evil", DisplayNames.Sanitize("‮evil‬"));
            Assert.AreEqual("ab", DisplayNames.Sanitize("a​b"));
            Assert.AreEqual("ab", DisplayNames.Sanitize("a⁦b⁩"));
        }

        [Test]
        public void Sanitize_CollapsesWhitespace_AndTrims()
        {
            Assert.AreEqual("a b c", DisplayNames.Sanitize("a   b\t\nc"));
            Assert.AreEqual("hi", DisplayNames.Sanitize("  hi  "));
            Assert.AreEqual("a b", DisplayNames.Sanitize("a  b"));
        }

        [Test]
        public void Sanitize_TruncatesLongNames()
        {
            string exact = new string('a', DisplayNames.MaxChars);
            Assert.AreEqual(exact, DisplayNames.Sanitize(exact));

            string longer = new string('a', DisplayNames.MaxChars + 1);
            Assert.AreEqual(exact + "…", DisplayNames.Sanitize(longer));
        }

        [Test]
        public void Sanitize_DoesNotSplitSurrogatePair()
        {
            // 23자 + 이모지(2글자) = 25글자. 24글자에서 자르면 쌍이 깨지므로 한 글자 물린다.
            string raw = new string('a', DisplayNames.MaxChars - 1) + "\U0001F600";
            string result = DisplayNames.Sanitize(raw);
            Assert.AreEqual(new string('a', DisplayNames.MaxChars - 1) + "…", result);
        }

        [Test]
        public void Sanitize_WithCustomLimit_CutsAtThatLimit_AndClampsTinyLimits()
        {
            Assert.AreEqual("abcde…", DisplayNames.Sanitize("abcdefghij", 5));
            Assert.AreEqual("abcde", DisplayNames.Sanitize("abcde", 5));
            Assert.AreEqual("ab…", DisplayNames.Sanitize("abcdef", 0), "limits below 2 are raised to 2 without throwing");
            Assert.AreEqual("ab…", DisplayNames.Sanitize("abcdef", -3));
        }

        [Test]
        public void Sanitize_IsDeterministic()
        {
            string raw = "  A‮  b\t" + new string('z', 40);
            Assert.AreEqual(DisplayNames.Sanitize(raw), DisplayNames.Sanitize(raw));
        }

        // ---- 문구표 ----

        [Test]
        public void Messages_EveryErrorHasAText()
        {
            foreach (ShareError error in Enum.GetValues(typeof(ShareError)))
            {
                string text = ShareMessages.Describe(error);
                if (error == ShareError.None)
                {
                    Assert.AreEqual(string.Empty, text);
                }
                else
                {
                    Assert.IsFalse(string.IsNullOrEmpty(text), error.ToString());
                    Assert.AreNotEqual("Share failed", text, "no specific text for " + error);
                }
            }
        }

        // ---- SceneFlow / SceneArgs ----

        [Test]
        public void SceneFlow_ToEditor_LoadsEditor()
        {
            var loader = new FakeSceneLoader();
            new SceneFlow(loader).ToEditor();
            CollectionAssert.AreEqual(new[] { SceneId.Editor }, loader.Loaded);
        }

        [Test]
        public void SceneFlow_ToVillage_PassesNoticeOnce()
        {
            var loader = new FakeSceneLoader();
            new SceneFlow(loader).ToVillage("Cleared! (12 moves)");
            CollectionAssert.AreEqual(new[] { SceneId.Village }, loader.Loaded);
            Assert.AreEqual("Cleared! (12 moves)", SceneArgs.TakeNotice());
            Assert.IsNull(SceneArgs.TakeNotice());
        }

        [Test]
        public void SceneFlow_ToVillage_WithoutNotice_ClearsOldNotice()
        {
            SceneArgs.SetNotice("old");
            new SceneFlow(new FakeSceneLoader()).ToVillage(null);
            Assert.IsNull(SceneArgs.Notice);
        }

        [Test]
        public void SceneFlow_Explore_ValidKey_LoadsPlayWithKey()
        {
            var loader = new FakeSceneLoader();
            Assert.IsTrue(new SceneFlow(loader).Explore("iabcdef123456"));
            CollectionAssert.AreEqual(new[] { SceneId.Play }, loader.Loaded);
            Assert.AreEqual("iabcdef123456", SceneArgs.PendingExploreKey);
            Assert.AreEqual("iabcdef123456", SceneArgs.TakeExploreKey());
            Assert.IsNull(SceneArgs.PendingExploreKey);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("../x")]
        [TestCase("a b")]
        [TestCase("a/b")]
        public void SceneFlow_Explore_BadKey_DoesNotMove(string key)
        {
            var loader = new FakeSceneLoader();
            Assert.IsFalse(new SceneFlow(loader).Explore(key));
            Assert.AreEqual(0, loader.Loaded.Count);
            Assert.IsNull(SceneArgs.PendingExploreKey);
        }

        [Test]
        public void SceneLoader_NamesAreDistinctAndStable()
        {
            Assert.AreEqual("VillageScene", UnitySceneLoader.NameOf(SceneId.Village));
            Assert.AreEqual("EditorScene", UnitySceneLoader.NameOf(SceneId.Editor));
            Assert.AreEqual("PlayScene", UnitySceneLoader.NameOf(SceneId.Play));
        }

        // ---- ShareJobs ----

        [Test]
        public void Jobs_Immediate_RunsAndCallsDoneOnce()
        {
            var jobs = new ShareJobs(new ImmediateJobRunner());
            var results = new List<int>();
            Assert.IsTrue(jobs.TryStart(() => 7, () => -1, r => results.Add(r)));
            CollectionAssert.AreEqual(new[] { 7 }, results);
            Assert.IsFalse(jobs.Busy);
        }

        [Test]
        public void Jobs_Manual_BusyUntilCompleted_AndRejectsSecondRequest()
        {
            var runner = new ManualJobRunner();
            var jobs = new ShareJobs(runner);
            var results = new List<int>();
            Assert.IsTrue(jobs.TryStart(() => 1, () => -1, r => results.Add(r)));
            Assert.IsTrue(jobs.Busy);
            Assert.IsFalse(jobs.TryStart(() => 2, () => -1, r => results.Add(r)));
            Assert.AreEqual(1, runner.PendingCount);
            Assert.AreEqual(0, results.Count);

            Assert.IsTrue(runner.RunNext());
            CollectionAssert.AreEqual(new[] { 1 }, results);
            Assert.IsFalse(jobs.Busy);
            Assert.IsTrue(jobs.TryStart(() => 2, () => -1, r => results.Add(r)));
        }

        [Test]
        public void Jobs_ExceptionInWork_UsesFaultValue()
        {
            var jobs = new ShareJobs(new ImmediateJobRunner());
            var results = new List<int>();
            Func<int> boom = () => throw new InvalidOperationException("boom");
            Assert.IsTrue(jobs.TryStart(boom, () => -1, r => results.Add(r)));
            CollectionAssert.AreEqual(new[] { -1 }, results);
            Assert.IsFalse(jobs.Busy);
        }

        [Test]
        public void Jobs_Cancel_DiscardsResult_ButStaysBusyUntilWorkerEnds()
        {
            var runner = new ManualJobRunner();
            var jobs = new ShareJobs(runner);
            var results = new List<int>();
            Assert.IsTrue(jobs.TryStart(() => 1, () => -1, r => results.Add(r)));
            jobs.Cancel();
            Assert.IsTrue(jobs.Busy);
            Assert.IsFalse(jobs.TryStart(() => 2, () => -1, r => results.Add(r)));

            runner.RunNext();
            Assert.AreEqual(0, results.Count);
            Assert.IsFalse(jobs.Busy);

            // 취소는 그 뒤에 시작한 작업에는 영향이 없다.
            Assert.IsTrue(jobs.TryStart(() => 3, () => -1, r => results.Add(r)));
            runner.RunNext();
            CollectionAssert.AreEqual(new[] { 3 }, results);
        }

        [Test]
        public void Jobs_ThreadPool_WorkOffMainThread_CallbackOnPumpingThread()
        {
            var runner = new ThreadPoolJobRunner();
            var jobs = new ShareJobs(runner);
            int mainId = Thread.CurrentThread.ManagedThreadId;
            int workId = -1;
            int callbackId = -1;
            int value = 0;
            Assert.IsTrue(jobs.TryStart(
                () =>
                {
                    workId = Thread.CurrentThread.ManagedThreadId;
                    return 42;
                },
                () => -1,
                r =>
                {
                    callbackId = Thread.CurrentThread.ManagedThreadId;
                    value = r;
                }));

            // 완료 콜백은 Pump를 부를 때까지 불리지 않는다.
            var watch = Stopwatch.StartNew();
            int pumped = 0;
            while (pumped == 0 && watch.ElapsedMilliseconds < 5000)
            {
                Thread.Sleep(5);
                pumped = runner.Pump();
            }

            Assert.AreEqual(1, pumped, "worker did not finish in time");
            Assert.AreEqual(42, value);
            Assert.AreNotEqual(mainId, workId);
            Assert.AreEqual(mainId, callbackId);
            Assert.IsFalse(jobs.Busy);
        }
    }
}
