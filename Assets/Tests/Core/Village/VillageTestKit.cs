using System;
using DBV.Core.Economy;
using DBV.Core.Village;

namespace DBV.Core.Tests
{
    /// <summary>
    /// 건설 시간이 없는 마을(BuildTimeTable.Instant)에서 예전의 "즉시 건설/업그레이드"를 시험에서 그대로 쓰기 위한 도우미
    /// (docs/specs/_archive/village-build-time.md §4.1, §6 T11). 게임 코드는 이 도우미를 쓰지 않는다.
    /// </summary>
    public static class VillageTestKit
    {
        /// <summary>시작하고 바로 완료한다. 시작할 수 없으면 false. 건설 시간이 0이 아닌 마을이면 InvalidOperationException.</summary>
        public static bool TryLevelUp(this VillageModel village, BuildingType type)
        {
            if (!village.TryStartBuild(type)) return false;
            Resources ignored;
            if (!village.TryCompleteBuild(type, out ignored))
            {
                throw new InvalidOperationException("TryLevelUp helper needs a village built with BuildTimeTable.Instant");
            }

            return true;
        }
    }
}
