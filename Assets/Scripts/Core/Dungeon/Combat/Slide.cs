using System;
using DBV.Core.Dungeon.Play;

namespace DBV.Core.Dungeon.Combat
{
    /// <summary>
    /// 맞아서 미끄러지는 상태 하나(docs/specs/_archive/m6-7-knockback-slide.md §4.1). 속도는 1000분의 1칸 단위(milli)로 가지고, 매 틱 지형의
    /// 마찰만큼 줄어든다. 결정적: 정수와 long뿐이고 나머지는 이월한다. 플레이어와 몬스터가 같은 계산을 쓴다.
    /// </summary>
    public sealed class Slide
    {
        private long _floorDecel;
        private long _carry;

        public long SpeedMilli { get; private set; }

        public int DirX { get; private set; }

        public int DirY { get; private set; }

        public bool Active { get { return SpeedMilli > 0; } }

        /// <summary>공격 데이터의 바닥 기준값에서 처음 속도와 감속을 계산해 미끄러지기 시작한다. 방향은 -1..1.</summary>
        public void Start(AttackData attack, int dirX, int dirY)
        {
            Stop();
            if (attack.KnockbackUnits == 0 || (dirX == 0 && dirY == 0))
            {
                return;
            }

            bool diagonal = dirX != 0 && dirY != 0;
            long v = attack.InitialSpeedMilli;
            long a = attack.FloorDecelMilli;
            if (diagonal)
            {
                v = v * PlayTuning.DiagonalPermille / 1000;
                a = Math.Max(1L, a * PlayTuning.DiagonalPermille / 1000);
            }

            SpeedMilli = v;
            _floorDecel = a;
            DirX = dirX;
            DirY = dirY;
            _carry = 0;
        }

        /// <summary>한 틱 진행: 이번 틱에 미끄러지는 거리(단위)를 돌려주고 지형의 마찰만큼 느려진다.</summary>
        public int Step(int frictionPermille)
        {
            if (SpeedMilli <= 0)
            {
                return 0;
            }

            long total = SpeedMilli + _carry;
            int step = (int)(total / 1000);
            _carry = total % 1000;
            long decel = Math.Max(1L, _floorDecel * frictionPermille / 1000);
            SpeedMilli = Math.Max(0L, SpeedMilli - decel);
            if (SpeedMilli == 0)
            {
                _carry = 0;
            }

            return step;
        }

        public void Stop()
        {
            SpeedMilli = 0;
            _carry = 0;
            DirX = 0;
            DirY = 0;
        }
    }
}
