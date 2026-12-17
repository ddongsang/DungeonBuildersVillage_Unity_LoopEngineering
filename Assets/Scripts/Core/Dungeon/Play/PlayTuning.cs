namespace DBV.Core.Dungeon.Play
{
    /// <summary>
    /// 자유 이동 수치 (docs/specs/_archive/combat-and-look.md §4.1, §7). 좌표는 정수 고정소수점이고 1칸 = CellUnits.
    /// 시간 단위는 고정 틱(TicksPerSecond). 값은 모두 [임시].
    /// </summary>
    public static class PlayTuning
    {
        /// <summary>1칸의 정수 길이.</summary>
        public const int CellUnits = 1000;

        public const int HalfCell = CellUnits / 2;

        /// <summary>[임시] 초당 틱 수(1/50초). Unity는 고정 업데이트 간격을 이 값에 맞춘다.</summary>
        public const int TicksPerSecond = 50;

        /// <summary>[임시] 플레이어 속도, 틱당 길이(4칸/초).</summary>
        public const int PlayerSpeed = 4 * CellUnits / TicksPerSecond;

        /// <summary>[임시] 플레이어 몸 반지름(0.3칸). HalfCell보다 작아야 한 칸 통로를 지난다.</summary>
        public const int PlayerRadius = 300;

        /// <summary>[임시] 블록을 계속 밀어야 하는 틱 수(0.25초를 올림).</summary>
        public const int PushDelayTicks = (TicksPerSecond + 3) / 4;

        /// <summary>[임시] 방금 떠난 칸으로 되돌아갈 때 경계를 더 넘어야 하는 길이(경계에서 떨어도 기록이 늘지 않게).</summary>
        public const int Hysteresis = 100;

        /// <summary>대각선 입력의 축별 속도 비율(천분율, 1/√2).</summary>
        public const int DiagonalPermille = 707;

        /// <summary>블록을 밀 수 있는 옆 방향 어긋남 한도: 몸이 통로 안에 들어가 있어야 한다.</summary>
        public const int PushAlignTolerance = HalfCell - PlayerRadius;

        /// <summary>초를 틱으로(반올림).</summary>
        public static int Ticks(int milliseconds)
        {
            return (milliseconds * TicksPerSecond + 500) / 1000;
        }

        /// <summary>바닥 나눗셈(음수에서도 아래로).</summary>
        public static int CellOf(int units)
        {
            return units >= 0 ? units / CellUnits : -((-units + CellUnits - 1) / CellUnits);
        }

        public static int CenterOf(int cell)
        {
            return cell * CellUnits + HalfCell;
        }
    }
}
