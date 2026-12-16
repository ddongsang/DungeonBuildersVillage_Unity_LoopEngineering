using System;
using DBV.Core.Village;
using DBV.Unity;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity.EditTests
{
    /// <summary>
    /// 건설 시간이 없는 마을(BuildTimeTable.Instant로 읽은 VillageGame)에서 예전의 "즉시 건설/업그레이드"를 시험에서 그대로 쓰는 도우미
    /// (docs/specs/_archive/village-build-time.md §4.1). 게임 코드는 이 도우미를 쓰지 않는다.
    /// </summary>
    internal static class VillageGameTestKit
    {
        public static bool TryLevelUp(this VillageGame game, BuildingType type)
        {
            if (!game.TryStartBuild(type)) return false;
            CoreResources ignored;
            if (!game.CompleteBuild(type, out ignored))
            {
                throw new InvalidOperationException("TryLevelUp helper needs a village loaded with BuildTimeTable.Instant");
            }

            return true;
        }
    }
}
