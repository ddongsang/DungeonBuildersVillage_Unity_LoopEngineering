namespace DBV.Unity
{
    /// <summary>효과를 따로 켜고 끄는 상황(docs/specs/_archive/m6-7-combat-feel.md §4.2).</summary>
    public enum FeelSituation
    {
        HitNormal,
        HitBoss,
        HurtByNormal,
        HurtByBossSlash,
        HurtByBossSlam
    }

    public enum FeelEffect
    {
        HitStop,
        Flash,
        Knockback,
        Shake,
        Shockwave,
        /// <summary>맞은 뒤 무적 시간 동안 플레이어가 깜빡인다(표시만, 무적 시간은 Core 그대로).</summary>
        Blink
    }

    /// <summary>바닥 예고 표시를 켜고 끄는 공격(docs/specs/_archive/m6-7-combat-feel.md §4.1).</summary>
    public enum FeelMarker
    {
        NormalSlash,
        BossSlash,
        BossSlam
    }

    /// <summary>지금의 효과 조합. 실행 중에만 유지한다. 임시 패널(FeelPanel)이 바꾼다. 기본값 [임시].</summary>
    public static class FeelSetting
    {
        public const int SituationCount = 5;
        public const int EffectCount = 6;

        private static readonly bool[,] Values = new bool[SituationCount, EffectCount];

        /// <summary>임시 지면 토글(docs/specs/_archive/m6-7-knockback-slide.md §4.5): 켜면 모든 칸을 얼음으로 취급한다. 얼음 타일이 생기면 지운다 [임시].</summary>
        public static bool IceGround { get; private set; }

        public static void ToggleIceGround()
        {
            IceGround = !IceGround;
        }

        /// <summary>히트 스톱 길이 배수(1, 2, 4). 길이를 비교하는 용도 [임시].</summary>
        public static int HitStopScale { get; private set; }

        /// <summary>배수를 1, 2, 4 순서로 바꾼다.</summary>
        public static void CycleHitStopScale()
        {
            HitStopScale = HitStopScale >= 4 ? 1 : HitStopScale * 2;
        }

        public const int MarkerCount = 3;

        private static readonly bool[] Markers = new bool[MarkerCount];

        public static bool GetMarker(FeelMarker marker)
        {
            return Markers[(int)marker];
        }

        public static void SetMarker(FeelMarker marker, bool on)
        {
            Markers[(int)marker] = on;
        }

        static FeelSetting()
        {
            Reset();
        }

        /// <summary>보스는 밀려나지 않으므로 그 칸은 없다. 깜빡임은 플레이어가 맞은 상황에만 있다.</summary>
        public static bool IsAvailable(FeelSituation situation, FeelEffect effect)
        {
            if (effect == FeelEffect.Blink)
            {
                return situation != FeelSituation.HitNormal && situation != FeelSituation.HitBoss;
            }

            return !(situation == FeelSituation.HitBoss && effect == FeelEffect.Knockback);
        }

        public static bool Get(FeelSituation situation, FeelEffect effect)
        {
            return Values[(int)situation, (int)effect];
        }

        public static void Set(FeelSituation situation, FeelEffect effect, bool on)
        {
            Values[(int)situation, (int)effect] = on && IsAvailable(situation, effect);
        }

        public static void SetAll(bool on)
        {
            for (int s = 0; s < SituationCount; s++)
            {
                for (int e = 0; e < EffectCount; e++)
                {
                    Set((FeelSituation)s, (FeelEffect)e, on);
                }
            }
        }

        /// <summary>
        /// 기본값(2026-12-21 사람이 고른 조합): 히트 스톱과 넉백은 모두 켬. 흰 반짝은 때리는 행만, 깜빡임은 맞는 행만(둘이 겹치면 안 보인다).
        /// 흔들림은 보스 내려찍기에 맞을 때만. 쇼크웨이브는 패널에서 숨기고 항상 끔(나중에 스킬 이펙트로 쓴다).
        /// 바닥 예고 표시는 보스 내려찍기만 켠다.
        /// </summary>
        public static void Reset()
        {
            HitStopScale = 1;
            IceGround = false;
            for (int s = 0; s < SituationCount; s++)
            {
                var situation = (FeelSituation)s;
                bool hit = situation == FeelSituation.HitNormal || situation == FeelSituation.HitBoss;
                Set(situation, FeelEffect.HitStop, true);
                Set(situation, FeelEffect.Flash, hit);
                Set(situation, FeelEffect.Knockback, true);
                Set(situation, FeelEffect.Shake, situation == FeelSituation.HurtByBossSlam);
                Set(situation, FeelEffect.Shockwave, false);
                Set(situation, FeelEffect.Blink, true);
            }

            SetMarker(FeelMarker.NormalSlash, false);
            SetMarker(FeelMarker.BossSlash, false);
            SetMarker(FeelMarker.BossSlam, true);
        }
    }
}
