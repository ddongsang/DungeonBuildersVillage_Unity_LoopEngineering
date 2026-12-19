using DBV.Core.Dungeon.Solver;
using DBV.Unity;
using NUnit.Framework;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/viewpoint.md §5 조건 2: 시점 값과 키 배치 표.</summary>
    public class ViewPresetTests
    {
        [TearDown]
        public void ResetView()
        {
            ViewSetting.Reset();
        }

        [Test]
        public void KeyMap_Yaw0_ScreenUpIsNorth()
        {
            Assert.AreEqual(MoveDirection.Up, ViewKeyMap.Map(ScreenKey.Up, 0f));
            Assert.AreEqual(MoveDirection.Right, ViewKeyMap.Map(ScreenKey.Right, 0f));
            Assert.AreEqual(MoveDirection.Down, ViewKeyMap.Map(ScreenKey.Down, 0f));
            Assert.AreEqual(MoveDirection.Left, ViewKeyMap.Map(ScreenKey.Left, 0f));
        }

        [Test]
        public void KeyMap_Yaw45_KeepsTheBindingsOfTheQuarterView()
        {
            // W=동, D=남, S=서, A=북 (M4 점검 때 정한 배치).
            Assert.AreEqual(MoveDirection.Right, ViewKeyMap.Map(ScreenKey.Up, 45f));
            Assert.AreEqual(MoveDirection.Down, ViewKeyMap.Map(ScreenKey.Right, 45f));
            Assert.AreEqual(MoveDirection.Left, ViewKeyMap.Map(ScreenKey.Down, 45f));
            Assert.AreEqual(MoveDirection.Up, ViewKeyMap.Map(ScreenKey.Left, 45f));
        }

        [Test]
        public void KeyMap_EveryYaw_IsAPermutationOfTheFourDirections()
        {
            foreach (float yaw in new[] { -90f, -45f, 0f, 45f, 90f, 135f, 180f, 360f })
            {
                var seen = new System.Collections.Generic.HashSet<MoveDirection>();
                for (int k = 0; k < 4; k++)
                {
                    seen.Add(ViewKeyMap.Map((ScreenKey)k, yaw));
                }

                Assert.AreEqual(4, seen.Count, "yaw " + yaw);
            }
        }

        [Test]
        public void Delta_MatchesTheGridConvention()
        {
            int x;
            int y;
            ViewKeyMap.Delta(MoveDirection.Up, out x, out y);
            Assert.AreEqual(new[] { 0, -1 }, new[] { x, y });
            ViewKeyMap.Delta(MoveDirection.Right, out x, out y);
            Assert.AreEqual(new[] { 1, 0 }, new[] { x, y });
            ViewKeyMap.Delta(MoveDirection.Down, out x, out y);
            Assert.AreEqual(new[] { 0, 1 }, new[] { x, y });
            ViewKeyMap.Delta(MoveDirection.Left, out x, out y);
            Assert.AreEqual(new[] { -1, 0 }, new[] { x, y });
        }

        [Test]
        public void Presets_DefaultIsThePerspectiveView_AndDiagonalFollowsYaw()
        {
            Assert.AreSame(ViewPresets.Top60Persp, ViewSetting.Default);
            Assert.AreSame(ViewPresets.Top60Persp, ViewSetting.Current);
            Assert.AreEqual(35f, ViewPresets.Quarter.Pitch, 1e-5f);
            Assert.AreEqual(45f, ViewPresets.Quarter.Yaw, 1e-5f);
            Assert.IsTrue(ViewPresets.Quarter.Diagonal);
            foreach (ViewPreset p in ViewPresets.All)
            {
                if (p != ViewPresets.Quarter)
                {
                    Assert.IsFalse(p.Diagonal, p.Name);
                    Assert.AreEqual(0f, p.Yaw, 1e-5f, p.Name);
                    Assert.GreaterOrEqual(p.Pitch, 55f, p.Name);
                    Assert.LessOrEqual(p.Pitch, 65f, p.Name);
                }
            }

            Assert.AreEqual(1, System.Array.FindAll(ViewPresets.All, p => p.Perspective).Length, "one perspective candidate (Q2)");
        }

        [Test]
        public void Cycle_VisitsEveryPresetAndComesBack_AndBumpsTheVersion()
        {
            ViewSetting.Current = ViewPresets.All[0]; // 순환의 첫 후보에서 시작한다
            int version = ViewSetting.Version;
            for (int i = 1; i <= ViewPresets.All.Length; i++)
            {
                Assert.IsTrue(ViewSetting.Cycle());
                Assert.AreSame(ViewPresets.All[i % ViewPresets.All.Length], ViewSetting.Current);
            }

            Assert.AreSame(ViewPresets.Quarter, ViewSetting.Current);
            Assert.AreEqual(version + ViewPresets.All.Length, ViewSetting.Version);
        }

        [Test]
        public void Setting_SameValueDoesNotBumpTheVersion_AndNullFallsBackToDefault()
        {
            ViewSetting.Current = ViewPresets.Top60;
            int version = ViewSetting.Version;
            ViewSetting.Current = ViewPresets.Top60;
            Assert.AreEqual(version, ViewSetting.Version);
            ViewSetting.Current = null;
            Assert.AreSame(ViewSetting.Default, ViewSetting.Current);
        }
    }
}
