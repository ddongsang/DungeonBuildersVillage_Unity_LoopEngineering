namespace DBV.Unity
{
    /// <summary>효과를 따로 켜고 끄는 상황(docs/specs/m6-7-combat-feel.md §4.2).</summary>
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
        Shockwave
    }

    /// <summary>지금의 효과 조합. 실행 중에만 유지한다. 임시 패널(FeelPanel)이 바꾼다. 기본값 [임시].</summary>
    public static class FeelSetting
    {
        public const int SituationCount = 5;
        public const int EffectCount = 5;

        private static readonly bool[,] Values = new bool[SituationCount, EffectCount];

        static FeelSetting()
        {
            Reset();
        }

        /// <summary>보스는 밀려나지 않으므로 그 칸은 없다.</summary>
        public static bool IsAvailable(FeelSituation situation, FeelEffect effect)
        {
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

        /// <summary>기본값: 히트 스톱, 반짝임, 넉백은 모두 켬. 흔들림과 쇼크웨이브는 보스 내려찍기에 맞을 때만.</summary>
        public static void Reset()
        {
            for (int s = 0; s < SituationCount; s++)
            {
                var situation = (FeelSituation)s;
                bool slam = situation == FeelSituation.HurtByBossSlam;
                Set(situation, FeelEffect.HitStop, true);
                Set(situation, FeelEffect.Flash, true);
                Set(situation, FeelEffect.Knockback, true);
                Set(situation, FeelEffect.Shake, slam);
                Set(situation, FeelEffect.Shockwave, slam);
            }
        }
    }
}
