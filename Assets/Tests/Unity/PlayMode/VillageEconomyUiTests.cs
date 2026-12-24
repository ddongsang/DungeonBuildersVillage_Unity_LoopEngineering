using System;
using System.IO;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;
using DBV.Core.Village;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using ResourceType = DBV.Core.Economy.ResourceType;
using CoreResources = DBV.Core.Economy.Resources;
using Object = UnityEngine.Object;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/village-economy.md §4.5, §5 조건 7(마을): 자원 표시, 수령, 건설/업그레이드, 미건설 외형, 다시 시작해도 남는 상태, 손상 파일 알림.
    /// 시계는 ManualClock, 마을 저장소는 메모리(한 시험만 임시 폴더 파일)다. 문구는 영문으로 고정해서 확인한다.
    /// </summary>
    public class VillageEconomyUiTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private sealed class NoClipboard : IClipboard
        {
            public string GetText() { return string.Empty; }
            public void SetText(string text) { }
        }

        private sealed class NoLoader : ISceneLoader
        {
            public void Load(SceneId scene) { }
        }

        private GameObject _root;
        private string _tempDir;
        private UiLanguage _language;

        [SetUp]
        public void SetUp()
        {
            SceneArgs.Reset();
            _language = UiText.Current;
            UiText.Current = UiLanguage.En;
            _tempDir = Path.Combine(Path.GetTempPath(), "dbv_village_econ_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
                _root = null;
            }

            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }

            UiText.Current = _language;
            UiLanguageSetting.Save(_language);
            SceneArgs.Reset();
        }

        private VillageBootstrap Boot(IClock clock, IVillageStore store, BuildTimeTable buildTimes = null)
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }

            _root = new GameObject("TestVillageEconomy");
            VillageBootstrap village = _root.AddComponent<VillageBootstrap>();
            village.Initialize(new MemoryDungeonStorage(), new NoClipboard(), new FileShareFiles(Path.Combine(_tempDir, "share")),
                new ImmediateJobRunner(), new NoLoader(), clock, store, buildTimes ?? BuildTimeTable.Instant);
            return village;
        }

        [Test]
        public void NewVillage_ShowsStartingWood_AndEmptyPlots()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            Assert.AreEqual(VillageLoadOutcome.Created, v.Game.Outcome);
            StringAssert.Contains("Wood 50", v.Hud.ResourceText);
            Assert.IsFalse(v.Hud.CollectInteractable, "쌓인 것이 없으면 수령 버튼이 꺼진다");

            foreach (BuildingType type in new[] { BuildingType.LumberYard, BuildingType.Quarry })
            {
                Assert.IsTrue(v.View.IsPlotShown(type), type.ToString());
                Assert.IsFalse(v.View.IsBuildingShown(type), type.ToString());
                Assert.AreEqual("Not built", v.View.LevelLabelText(type));
                Assert.AreEqual("Build", v.Hud.LevelUpButtonText(type));
                Assert.IsTrue(v.Hud.LevelUpInteractable(type), "Wood 50이면 둘 다 지을 수 있다");
            }
        }

        [Test]
        public void Build_Wait_Collect_Upgrade_ThenRestartKeepsState()
        {
            var clock = new ManualClock(T0);
            var store = new MemoryVillageStore();
            VillageBootstrap v = Boot(clock, store);

            BuildNow(v, BuildingType.LumberYard); // 50 - 20 = 30
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.IsTrue(v.View.IsBuildingShown(BuildingType.LumberYard));
            Assert.IsFalse(v.View.IsPlotShown(BuildingType.LumberYard));
            Assert.AreEqual("Lv 1", v.View.LevelLabelText(BuildingType.LumberYard));
            Assert.AreEqual("Upgrade", v.Hud.LevelUpButtonText(BuildingType.LumberYard));
            StringAssert.Contains("Lumber Yard built", v.StatusText);

            clock.Advance(TimeSpan.FromHours(2));
            v.RefreshEconomy();
            StringAssert.Contains("Wood +150", v.Hud.PendingText);
            Assert.IsTrue(v.Hud.CollectInteractable);

            v.Hud.InvokeCollect();
            Assert.AreEqual(new CoreResources(180, 0, 0), v.Game.Balances);
            StringAssert.Contains("Wood 180", v.Hud.ResourceText);
            Assert.IsFalse(v.Hud.CollectInteractable);

            BuildNow(v, BuildingType.LumberYard); // 180 - 36 = 144
            Assert.AreEqual(2, v.Game.Model.Level(BuildingType.LumberYard));
            StringAssert.Contains("Lv 2", v.Hud.RowText(BuildingType.LumberYard));

            VillageBootstrap again = Boot(clock, store);
            Assert.AreEqual(VillageLoadOutcome.Loaded, again.Game.Outcome);
            Assert.AreEqual(2, again.Game.Model.Level(BuildingType.LumberYard));
            Assert.AreEqual(new CoreResources(144, 0, 0), again.Game.Balances);
            Assert.AreEqual("Lv 2", again.View.LevelLabelText(BuildingType.LumberYard));
            Assert.IsTrue(again.View.IsPlotShown(BuildingType.Quarry));
        }

        [Test]
        public void UpgradeButton_CountsPendingProduction()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard); // 30
            BuildNow(v, BuildingType.Quarry);     // 0
            Assert.IsFalse(v.Hud.LevelUpInteractable(BuildingType.LumberYard));

            clock.Advance(TimeSpan.FromMinutes(29)); // 미수령 Wood 36
            v.RefreshEconomy();
            Assert.IsTrue(v.Hud.LevelUpInteractable(BuildingType.LumberYard), "수령 전이라도 업그레이드가 먼저 수령하므로 켠다");
            BuildNow(v, BuildingType.LumberYard);
            Assert.AreEqual(2, v.Game.Model.Level(BuildingType.LumberYard));
        }

        [Test]
        public void NotAffordable_ClickDoesNothing()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            BuildNow(v, BuildingType.Quarry); // 20
            BuildNow(v, BuildingType.Quarry); // 54 필요
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.Quarry));
            Assert.AreEqual(new CoreResources(20, 0, 0), v.Game.Balances);
        }

        [Test]
        public void DamagedSaveFile_ShowsABanner_AndKeepsTheOldFile()
        {
            var store = new MemoryVillageStore { Text = "{ broken" };
            VillageBootstrap v = Boot(new ManualClock(T0), store);
            Assert.AreEqual(VillageLoadOutcome.Recovered, v.Game.Outcome);
            StringAssert.Contains("damaged", v.BannerText);
            StringAssert.Contains(FileVillageStore.AsideName(T0), v.BannerText);
            Assert.AreEqual("{ broken", store.Aside);
        }

        [Test]
        public void FileStore_SurvivesARestart()
        {
            var clock = new ManualClock(T0);
            string root = Path.Combine(_tempDir, "village");
            VillageBootstrap v = Boot(clock, new FileVillageStore(root));
            BuildNow(v, BuildingType.Quarry);
            Assert.IsTrue(File.Exists(Path.Combine(root, FileVillageStore.FileName)));

            VillageBootstrap again = Boot(clock, new FileVillageStore(root));
            Assert.AreEqual(1, again.Game.Model.Level(BuildingType.Quarry));
            Assert.IsTrue(again.View.IsBuildingShown(BuildingType.Quarry));
        }

        [Test]
        public void LevelLabels_FollowTheLanguage()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            v.ToggleLanguage();
            Assert.AreEqual("미건설", v.View.LevelLabelText(BuildingType.Quarry));
            Assert.AreEqual("건설", v.Hud.LevelUpButtonText(BuildingType.Quarry));
        }

        /// <summary>건설 시간 0(Instant) 마을에서 예전의 즉시 건설: 시작하고 바로 완료한다. 시작할 수 없으면 완료도 아무 일이 없다.</summary>
        private static void BuildNow(VillageBootstrap v, BuildingType type)
        {
            v.StartBuild(type);
            v.CompleteBuild(type);
        }

        // ---- 개발용 시간 건너뛰기 (§4.7) ----

        [Test]
        public void TimeSkip_ShowsOnlyWithAnOffsetClock()
        {
            Assert.IsFalse(Boot(new ManualClock(T0), new MemoryVillageStore()).HasTimeSkip, "일반 시계에는 버튼이 없다");
            Assert.IsTrue(Boot(new OffsetClock(new ManualClock(T0), TimeSpan.Zero), new MemoryVillageStore()).HasTimeSkip);
            Assert.IsFalse(Boot(new ManualClock(T0), new MemoryVillageStore()).HasTimeSkip, "다시 시작하면 시계에 맞춰 숨는다");
        }

        [Test]
        public void TimeSkip_ProducesLikeRealTime_AndStopsAtTheOfflineCap()
        {
            var clock = new OffsetClock(new ManualClock(T0), TimeSpan.Zero);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);

            v.SkipTime(1);
            Assert.AreEqual(TimeSpan.FromHours(1), clock.Offset);
            Assert.AreEqual(new CoreResources(75, 0, 0), v.Game.Pending(), "벌목장 L1은 시간당 75");
            StringAssert.Contains("Wood +75", v.Hud.PendingText);
            StringAssert.Contains("Skipped 1h (total +1h)", v.StatusText);

            for (int i = 0; i < 4; i++)
            {
                v.SkipTime(8);
            }

            Assert.AreEqual(TimeSpan.FromHours(33), clock.Offset);
            Assert.AreEqual(new CoreResources(75 * 24, 0, 0), v.Game.Pending(), "오프라인 상한 24시간까지만 쌓인다");
        }

        [Test]
        public void TimeSkip_KeepsStateAcrossARestart_WithTheSameOffset()
        {
            var inner = new ManualClock(T0);
            var store = new MemoryVillageStore();
            var clock = new OffsetClock(inner, TimeSpan.Zero);
            VillageBootstrap v = Boot(clock, store);
            BuildNow(v, BuildingType.LumberYard);
            v.SkipTime(8);
            v.Hud.InvokeCollect();
            CoreResources afterCollect = v.Game.Balances;
            Assert.AreEqual(new CoreResources(30 + 600, 0, 0), afterCollect);

            // 씬을 옮기면 저장된 오프셋으로 새 시계를 만든다(DebugClock과 같은 동작).
            VillageBootstrap again = Boot(new OffsetClock(inner, clock.Offset), store);
            Assert.AreEqual(afterCollect, again.Game.Balances);
            Assert.IsTrue(again.Game.Pending().IsZero, "같은 오프셋이면 방금 수령한 뒤라 쌓인 것이 없다");
        }

        // ---- docs/specs/_archive/village-feedback.md §4.2, §6 (1~3, 10) ----

        [Test]
        public void PendingIcon_ShowsOnlyForABuiltBuildingWithPendingOutput()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            Assert.IsFalse(v.View.PendingIconShown(BuildingType.LumberYard), "쌓인 것이 없으면 아이콘이 없다");
            Assert.IsFalse(v.View.PendingIconShown(BuildingType.Quarry));

            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            Assert.IsTrue(v.View.PendingIconShown(BuildingType.LumberYard));
            Assert.AreEqual("+" + v.Game.Pending().Wood, v.View.PendingIconText(BuildingType.LumberYard));
            Assert.IsFalse(v.View.PendingIconShown(BuildingType.Quarry), "미건설 채석장에는 아이콘이 없다");

            v.Hud.InvokeCollect();
            Assert.IsFalse(v.View.PendingIconShown(BuildingType.LumberYard), "수령하면 바로 사라진다");
        }

        [Test]
        public void PendingIcon_IsPerBuilding_UsingItsOwnResource()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            BuildNow(v, BuildingType.Quarry);
            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            CoreResources pending = v.Game.Pending();
            Assert.AreEqual("+" + pending.Wood, v.View.PendingIconText(BuildingType.LumberYard));
            Assert.AreEqual("+" + pending.Stone, v.View.PendingIconText(BuildingType.Quarry));
            Assert.IsTrue(v.View.PendingIconShown(BuildingType.Quarry));
        }

        // ---- docs/specs/_archive/village-feedback.md §4.3, §6 (4, 5, 7) ----

        private static Vector2 ScreenOf(VillageBootstrap v, BuildingType type)
        {
            Vector3 p = v.WorldCamera.WorldToScreenPoint(v.View.BuildingCenter(type));
            return new Vector2(p.x, p.y);
        }

        [Test]
        public void ClickBuilding_CollectsEverything_SameAsTheCollectButton()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(2));
            v.RefreshEconomy();
            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)));
            CoreResources byClick = v.Game.Balances;
            Assert.AreEqual(new CoreResources(180, 0, 0), byClick);
            Assert.IsTrue(v.Game.Pending().IsZero);
            Assert.IsFalse(v.View.PendingIconShown(BuildingType.LumberYard));

            var clock2 = new ManualClock(T0);
            VillageBootstrap w = Boot(clock2, new MemoryVillageStore());
            BuildNow(w, BuildingType.LumberYard);
            clock2.Advance(TimeSpan.FromHours(2));
            w.Hud.InvokeCollect();
            Assert.AreEqual(w.Game.Balances, byClick);
        }

        [Test]
        public void ClickBuildingTop_AlsoCounts()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(2));
            float height = v.View.BuildingPickHeight(BuildingType.LumberYard);
            Assert.Greater(height, 1f);
            Vector3 top = v.View.BuildingCenter(BuildingType.LumberYard) + new Vector3(0f, height * 0.9f, 0f);
            Vector3 p = v.WorldCamera.WorldToScreenPoint(top);
            Assert.IsTrue(v.ClickWorld(new Vector2(p.x, p.y)), "건물 꼭대기를 눌러도 수령된다");
            Assert.AreEqual(new CoreResources(180, 0, 0), v.Game.Balances);
        }

        [Test]
        public void ClickWellAboveTheBuilding_DoesNothing_AndEachBuildingHasItsOwnHeight()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.Quarry);
            clock.Advance(TimeSpan.FromHours(2));
            float height = v.View.BuildingPickHeight(BuildingType.Quarry);
            Vector3 above = v.View.BuildingCenter(BuildingType.Quarry) + new Vector3(0f, height + 4f, 0f);
            Vector3 p = v.WorldCamera.WorldToScreenPoint(above);
            CoreResources before = v.Game.Balances;
            Assert.IsFalse(v.ClickWorld(new Vector2(p.x, p.y)), "건물보다 한참 위는 건물이 아니다");
            Assert.AreEqual(before, v.Game.Balances);
        }

        [Test]
        public void ClickEmptySpace_DoesNothing()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(1));
            CoreResources before = v.Game.Balances;
            Assert.IsFalse(v.ClickWorld(new Vector2(1f, 1f)));
            Assert.AreEqual(before, v.Game.Balances);
            Assert.IsFalse(v.Game.Pending().IsZero, "허공을 눌러도 수령되지 않는다");
        }

        [Test]
        public void ClickPlot_OpensTheMenu_AndOnlyTheMenuButtonSpends()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)), "빈 터를 누르면 메뉴");
            Assert.AreEqual(BuildingType.LumberYard, v.Hud.MenuType);
            StringAssert.Contains("Not built", v.Hud.MenuText);
            Assert.AreEqual(new CoreResources(50, 0, 0), v.Game.Balances, "누르는 것만으로는 쓰지 않는다");

            v.Hud.InvokeMenuAction();
            Assert.AreEqual(0, v.Game.Model.Level(BuildingType.LumberYard), "시작만 하고 아직 올리지 않는다");
            Assert.AreEqual(new CoreResources(30, 0, 0), v.Game.Balances);

            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)), "완료 대기 터는 누르면 바로 완료");
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.IsNull(v.Hud.MenuType);

            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            Assert.IsTrue(v.Hud.LevelUpInteractable(BuildingType.LumberYard), "업그레이드를 살 수 있는 상태여야 시험이 뜻이 있다");
            CoreResources expected = v.Game.Balances + v.Game.Pending();

            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)), "지어진 건물은 수령하고 메뉴");
            Assert.AreEqual(BuildingType.LumberYard, v.Hud.MenuType);
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.None, v.Game.Model.Phase(BuildingType.LumberYard), "누르기만으로는 업그레이드하지 않는다");
            Assert.AreEqual(expected, v.Game.Balances);
        }

        [Test]
        public void Pills_AndMenuButton_ShowAndDoWhatTheyShould()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            Assert.AreEqual("50", v.Hud.PillText(ResourceType.Wood));
            Assert.AreEqual("0", v.Hud.PillText(ResourceType.Stone));
            Assert.AreEqual("0", v.Hud.PillText(ResourceType.Gold));
            Assert.IsTrue(v.MenuLabelsClickable, "글자를 눌러도 버튼이 눌려야 한다");

            v.ClickWorld(ScreenOf(v, BuildingType.LumberYard));
            Assert.AreEqual("Build", v.Hud.MenuActionText);
            Assert.IsTrue(v.Hud.MenuActionInteractable);

            v.Hud.ClickMenuAction();
            Assert.AreEqual(BuildPhase.Building, v.Game.Model.Phase(BuildingType.LumberYard));
            Assert.AreEqual("30", v.Hud.PillText(ResourceType.Wood));
            Assert.IsFalse(v.Hud.MenuActionInteractable, "건설 중에는 누를 수 없다");

            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            Assert.IsTrue(v.Hud.MenuActionInteractable);
            v.Hud.ClickMenuAction();
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.AreEqual("Upgrade", v.Hud.MenuActionText);

            v.Hud.ClickMenuClose();
            Assert.IsNull(v.Hud.MenuType);
        }

        [Test]
        public void BuildingMenu_IsOneAtATime_AndCloses()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            v.ClickWorld(ScreenOf(v, BuildingType.LumberYard));
            v.ClickWorld(ScreenOf(v, BuildingType.Quarry));
            Assert.AreEqual(BuildingType.Quarry, v.Hud.MenuType);

            v.ClickWorld(new Vector2(1f, 1f));
            Assert.IsNull(v.Hud.MenuType, "빈 곳을 누르면 닫힌다");

            v.ClickWorld(ScreenOf(v, BuildingType.Quarry));
            v.HandleEscape();
            Assert.IsNull(v.Hud.MenuType, "Esc로 닫힌다");

            v.ClickWorld(ScreenOf(v, BuildingType.Quarry));
            v.ToggleMyDungeons();
            Assert.IsNull(v.Hud.MenuType, "팝업이 열리면 닫힌다");

            v.ToggleMyDungeons();
            v.ClickWorld(ScreenOf(v, BuildingType.Quarry));
            v.TogglePopup();
            Assert.IsNull(v.Hud.MenuType, "가져온 던전 팝업도 닫는다");
        }

        [Test]
        public void OpenMenu_HidesThatBuildingsLabelsAndIcons()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            v.ClickWorld(ScreenOf(v, BuildingType.LumberYard));
            Assert.IsFalse(v.View.LabelsShown(BuildingType.LumberYard));
            Assert.IsFalse(v.View.IconsRendered(BuildingType.LumberYard));
            Assert.IsTrue(v.View.LabelsShown(BuildingType.Quarry));
            Assert.IsTrue(v.View.IconsRendered(BuildingType.Quarry));

            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            Vector3 p = v.WorldCamera.WorldToScreenPoint(v.View.IconPosition(BuildingType.LumberYard, false));
            BuildingType picked;
            bool ready;
            Assert.IsFalse(v.View.PickIcon(v.WorldCamera.ScreenPointToRay(p), out picked, out ready), "숨긴 아이콘은 눌리지 않는다");

            v.HandleEscape();
            Assert.IsTrue(v.View.LabelsShown(BuildingType.LumberYard));
            Assert.IsTrue(v.View.IconsRendered(BuildingType.LumberYard));
        }

        [Test]
        public void BuildingMenu_ShowsBuildingCompleteUnaffordableAndMax()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            v.ClickWorld(ScreenOf(v, BuildingType.LumberYard));
            Assert.AreEqual(BuildingType.LumberYard, v.Hud.MenuType, "처음 짓는 터도 메뉴가 뜬다");
            Assert.AreEqual("Building", v.Hud.MenuActionText);
            Assert.IsFalse(v.Hud.MenuActionInteractable);

            clock.Advance(TimeSpan.FromMinutes(1));
            v.RefreshEconomy();
            Assert.AreEqual("Complete", v.Hud.MenuActionText);
            v.Hud.ClickMenuAction();
            Assert.AreEqual("Upgrade", v.Hud.MenuActionText);
            Assert.IsFalse(v.Hud.MenuActionInteractable, "목재가 모자라면 누를 수 없다");

            for (int i = 0; i < 300 && !v.Game.Model.IsMaxLevel(BuildingType.LumberYard); i++)
            {
                clock.Advance(TimeSpan.FromDays(1));
                v.Hud.InvokeCollect();
                v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            }

            Assert.IsTrue(v.Game.Model.IsMaxLevel(BuildingType.LumberYard));
            Assert.AreEqual("Max", v.Hud.MenuActionText);
            Assert.IsFalse(v.Hud.MenuActionInteractable);
        }

        [Test]
        public void StonePill_FollowsTheStoneBalance()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(2));
            v.Hud.InvokeCollect();
            BuildNow(v, BuildingType.Quarry);
            clock.Advance(TimeSpan.FromHours(2));
            v.Hud.InvokeCollect();

            Assert.Greater(v.Game.Balances.Stone, 0);
            Assert.AreEqual(v.Game.Balances.Stone.ToString(), v.Hud.PillText(ResourceType.Stone));
            Assert.AreEqual(v.Game.Balances.Wood.ToString("N0", System.Globalization.CultureInfo.InvariantCulture),
                v.Hud.PillText(ResourceType.Wood));
        }

        [Test]
        public void ClickPendingIcon_CollectsWithoutOpeningTheMenu()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(2));
            v.RefreshEconomy();
            Vector3 p = v.WorldCamera.WorldToScreenPoint(v.View.IconPosition(BuildingType.LumberYard, false));

            Assert.IsTrue(v.ClickWorld(new Vector2(p.x, p.y)));
            Assert.AreEqual(new CoreResources(180, 0, 0), v.Game.Balances);
            Assert.IsNull(v.Hud.MenuType);
        }

        [Test]
        public void ClickReadyIcon_Completes()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.Quarry);
            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            Vector3 p = v.WorldCamera.WorldToScreenPoint(v.View.IconPosition(BuildingType.Quarry, true));
            BuildingType picked;
            bool ready;
            Assert.IsTrue(v.View.PickIcon(v.WorldCamera.ScreenPointToRay(p), out picked, out ready), "건물 누르기가 아니라 아이콘이 잡혀야 한다");
            Assert.IsTrue(ready);
            Assert.AreEqual(BuildingType.Quarry, picked);

            Assert.IsTrue(v.ClickWorld(new Vector2(p.x, p.y)));
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.Quarry));
            Assert.IsNull(v.Hud.MenuType);
        }

        // ---- 건설 시간 (docs/specs/_archive/village-build-time.md §4.6) ----

        [Test]
        public void Building_ShowsRemainingTime_ThenReady_ThenCompletesOnClick()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.LumberYard); // 1분 건설 시작
            Assert.AreEqual(0, v.Game.Model.Level(BuildingType.LumberYard));
            StringAssert.Contains("Building 0:01:00", v.Hud.RowText(BuildingType.LumberYard));
            Assert.AreEqual("Building", v.Hud.LevelUpButtonText(BuildingType.LumberYard));
            Assert.IsFalse(v.Hud.LevelUpInteractable(BuildingType.LumberYard));
            StringAssert.Contains("Construction started", v.StatusText);

            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)), "건설 중인 터는 남은 시간만 알린다");
            StringAssert.Contains("Building 0:01:00", v.StatusText);
            Assert.AreEqual(new CoreResources(30, 0, 0), v.Game.Balances);

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            StringAssert.Contains("Building 0:00:30", v.Hud.RowText(BuildingType.LumberYard));

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            StringAssert.Contains("Done: click to apply", v.Hud.RowText(BuildingType.LumberYard));
            Assert.AreEqual("Complete", v.Hud.LevelUpButtonText(BuildingType.LumberYard));
            Assert.IsTrue(v.Hud.LevelUpInteractable(BuildingType.LumberYard));
            Assert.AreEqual(0, v.Game.Model.Level(BuildingType.LumberYard), "눌러야 적용된다");

            v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.IsTrue(v.View.IsBuildingShown(BuildingType.LumberYard));
            StringAssert.Contains("Lumber Yard built", v.StatusText);
            Assert.AreEqual("Upgrade", v.Hud.LevelUpButtonText(BuildingType.LumberYard));
        }

        [Test]
        public void ClickReadyBuilding_CompletesAndCollects_InOneClick()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromSeconds(60));
            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)));
            clock.Advance(TimeSpan.FromHours(1)); // L2 비용을 모을 시간
            v.Hud.InvokeLevelUp(BuildingType.LumberYard); // L2 시작 (300초)
            Assert.AreEqual(BuildPhase.Building, v.Game.Model.Phase(BuildingType.LumberYard));
            clock.Advance(TimeSpan.FromHours(1));
            CoreResources before = v.Game.Balances;

            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)));

            Assert.AreEqual(2, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.AreEqual(before + new CoreResources(75, 0, 0), v.Game.Balances, "이전 레벨(75/h)로 1시간분을 수령");
            Assert.IsTrue(v.Game.Pending().IsZero);
        }

        [Test]
        public void ClickUpgradingBuilding_OnlyCollects_AndBothBuildingsCanBuild()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromSeconds(60));
            v.Hud.InvokeLevelUp(BuildingType.LumberYard); // 완료
            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            v.Hud.InvokeLevelUp(BuildingType.LumberYard); // L2 시작
            v.Hud.InvokeLevelUp(BuildingType.Quarry);     // 채석장도 동시에
            Assert.AreEqual(BuildPhase.Building, v.Game.Model.Phase(BuildingType.LumberYard));
            Assert.AreEqual(BuildPhase.Building, v.Game.Model.Phase(BuildingType.Quarry));

            clock.Advance(TimeSpan.FromSeconds(50)); // L1 75/h: 목재 1이 쌓여 수령 문구가 나오는 시간
            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)), "올리는 중인 건물은 수령만");
            Assert.AreEqual(1, v.Game.Model.Level(BuildingType.LumberYard));
            Assert.IsTrue(v.Game.Pending().IsZero);
            StringAssert.Contains("Collected", v.StatusText, "수령 문구를 남은 시간이 덮지 않는다");
        }

        [Test]
        public void BuildBar_FillsWithTime_ThenTheReadyIconReplacesIt()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            int objects = v.View.ObjectCount;
            Assert.IsFalse(v.View.BuildBarShown(BuildingType.LumberYard));
            Assert.IsFalse(v.View.ReadyIconShown(BuildingType.LumberYard));

            v.Hud.InvokeLevelUp(BuildingType.LumberYard); // 빈 터에서 L1 시작 (60초)
            Assert.IsTrue(v.View.BuildBarShown(BuildingType.LumberYard), "빈 터에도 막대가 선다");
            Assert.IsTrue(v.View.IsPlotShown(BuildingType.LumberYard));
            Assert.AreEqual(0f, v.View.BuildBarFill(BuildingType.LumberYard), 0.001f);
            Assert.IsFalse(v.View.BuildBarShown(BuildingType.Quarry));

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            Assert.AreEqual(0.5f, v.View.BuildBarFill(BuildingType.LumberYard), 0.001f);
            Assert.IsFalse(v.View.ReadyIconShown(BuildingType.LumberYard));

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            Assert.IsFalse(v.View.BuildBarShown(BuildingType.LumberYard));
            Assert.IsTrue(v.View.ReadyIconShown(BuildingType.LumberYard));
            Assert.AreEqual(objects, v.View.ObjectCount, "막대와 아이콘은 세지 않는다");

            Assert.IsTrue(v.ClickWorld(ScreenOf(v, BuildingType.LumberYard)));
            Assert.IsFalse(v.View.ReadyIconShown(BuildingType.LumberYard));
            Assert.IsFalse(v.View.BuildBarShown(BuildingType.LumberYard));
        }

        [Test]
        public void ReadyBuilding_ShowsItsIcon_RightAfterLoad()
        {
            var clock = new ManualClock(T0);
            var store = new MemoryVillageStore();
            Boot(clock, store, BuildTimeTable.Default).Hud.InvokeLevelUp(BuildingType.Quarry);
            clock.Advance(TimeSpan.FromSeconds(60));

            VillageBootstrap again = Boot(clock, store, BuildTimeTable.Default);

            Assert.IsTrue(again.View.ReadyIconShown(BuildingType.Quarry));
            Assert.IsFalse(again.View.BuildBarShown(BuildingType.Quarry));
        }

        [Test]
        public void BuildDone_IsAnnouncedOnce_WhenItHappensWhileOpen()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore(), BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.LumberYard);
            v.Hud.InvokeLevelUp(BuildingType.Quarry);
            string wood = UiText.Format("village.build.done_notice", VillageHud.BuildingName(BuildingType.LumberYard));
            string stone = UiText.Format("village.build.done_notice", VillageHud.BuildingName(BuildingType.Quarry));

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            StringAssert.DoesNotContain(wood, v.BannerText);

            clock.Advance(TimeSpan.FromSeconds(30));
            v.RefreshEconomy();
            StringAssert.Contains(wood, v.BannerText);
            StringAssert.Contains(stone, v.BannerText);

            string shown = v.BannerText;
            v.RefreshEconomy();
            Assert.AreEqual(shown, v.BannerText, "같은 완료를 다시 붙이지 않는다");
        }

        [Test]
        public void BuildDone_IsNotAnnounced_ForWhatWasAlreadyReadyAtLoad()
        {
            var clock = new ManualClock(T0);
            var store = new MemoryVillageStore();
            Boot(clock, store, BuildTimeTable.Default).Hud.InvokeLevelUp(BuildingType.Quarry);
            clock.Advance(TimeSpan.FromSeconds(60));

            VillageBootstrap again = Boot(clock, store, BuildTimeTable.Default);
            again.RefreshEconomy();

            StringAssert.DoesNotContain(
                UiText.Format("village.build.done_notice", VillageHud.BuildingName(BuildingType.Quarry)), again.BannerText);
        }

        [Test]
        public void BuildState_SurvivesARestart()
        {
            var clock = new ManualClock(T0);
            var store = new MemoryVillageStore();
            VillageBootstrap v = Boot(clock, store, BuildTimeTable.Default);
            v.Hud.InvokeLevelUp(BuildingType.Quarry);
            clock.Advance(TimeSpan.FromSeconds(60));

            VillageBootstrap again = Boot(clock, store, BuildTimeTable.Default);

            Assert.AreEqual(BuildPhase.Ready, again.Game.Model.Phase(BuildingType.Quarry));
            Assert.AreEqual(0, again.Game.Model.Level(BuildingType.Quarry));
            Assert.AreEqual("Complete", again.Hud.LevelUpButtonText(BuildingType.Quarry));
        }

        // ---- docs/specs/_archive/village-feedback.md §4.4, §6 (8, 9) ----

        [Test]
        public void Floaters_PopOnCollectAndBuild_AndFadeAway()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            Assert.AreEqual(0, v.Floaters.Count);

            BuildNow(v, BuildingType.LumberYard);
            Assert.AreEqual(1, v.Floaters.Count);
            StringAssert.Contains("Lumber Yard built", v.Floaters.TextAt(0));

            clock.Advance(TimeSpan.FromHours(1));
            long wood = v.Game.Pending().Wood;
            v.Hud.InvokeCollect();
            Assert.AreEqual(2, v.Floaters.Count, "수령한 건물 위에만 글자가 뜬다(석재는 0이라 없음)");
            Assert.AreEqual("+" + wood, v.Floaters.TextAt(1));

            v.Floaters.Tick(Time.unscaledTime + VillageFloaters.FloatSeconds + 1f);
            Assert.AreEqual(0, v.Floaters.Count, "수명이 지나면 지워진다");
        }

        [Test]
        public void Floaters_NothingPops_WhenNothingWasCollected()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            v.Hud.InvokeCollect();
            Assert.AreEqual(0, v.Floaters.Count);
        }

        [Test]
        public void Floaters_NeverExceedTheMaximum_OldestGoesFirst()
        {
            VillageBootstrap v = Boot(new ManualClock(T0), new MemoryVillageStore());
            for (int i = 0; i < VillageFloaters.MaxCount + 1; i++)
            {
                v.Floaters.Spawn(Vector3.zero, "n" + i, Color.white, Time.unscaledTime);
            }

            Assert.AreEqual(VillageFloaters.MaxCount, v.Floaters.Count);
            Assert.AreEqual("n1", v.Floaters.TextAt(0), "가장 오래된 n0이 지워졌다");
        }

        [Test]
        public void PendingIcon_SurvivesALanguageChange()
        {
            var clock = new ManualClock(T0);
            VillageBootstrap v = Boot(clock, new MemoryVillageStore());
            BuildNow(v, BuildingType.LumberYard);
            clock.Advance(TimeSpan.FromHours(1));
            v.RefreshEconomy();
            string before = v.View.PendingIconText(BuildingType.LumberYard);

            UiText.Current = UiLanguage.Ko;
            v.View.ApplyLanguage();
            Assert.AreEqual(before, v.View.PendingIconText(BuildingType.LumberYard));
            Assert.IsTrue(v.View.PendingIconShown(BuildingType.LumberYard));
        }
    }
}
