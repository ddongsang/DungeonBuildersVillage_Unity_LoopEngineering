namespace DBV.Unity
{
    /// <summary>전투 손맛 효과의 수치 (docs/specs/_archive/m6-7-combat-feel.md §7). 모두 [임시]. 화면 전용이며 규칙과 무관하다. 길이는 칸, 시간은 초.</summary>
    public static class FeelTuning
    {
        // 히트 스톱(틱, 1/50초)
        public const int HitStopHit = 3;
        public const int HitStopKill = 6;
        public const int HitStopHurt = 5;

        public const float ShakeSlam = 0.18f;
        public const float ShakeOther = 0.12f;
        public const float ShakeSeconds = 0.2f;
        public const float ShakeHz = 30f;

        public const float FlashFactor = 3f;
        public const float FlashSeconds = 0.1f;

        /// <summary>공격 예고 동안 몸이 붉게 맥동하는 빠르기(초당 횟수).</summary>
        public const float BodySignalHz = 6f;

        public const float SquashRatio = 0.85f;
        public const float SquashSeconds = 0.1f;

        public const float ShockwaveRadius = 1.5f;
        public const float ShockwaveSeconds = 0.3f;
        public const float ShockwaveHeight = 0.06f;

        public const float NumberSeconds = 0.8f;
        public const float NumberRise = 1f;
        public const float NumberScale = 1.5f;
        public const float NumberHeight = 1.2f;

        public const int ShardsNormal = 6;
        public const int ShardsBoss = 12;
        public const float ShardSeconds = 0.5f;
        public const float ShardDistance = 1.2f;
        public const float ShardArc = 0.8f;

        /// <summary>쓰러진 적이 줄어들며 가라앉는 마지막 구간(틱)과 깊이(칸).</summary>
        public const int SinkTicks = 15;
        public const float SinkDepth = 0.3f;
    }
}
