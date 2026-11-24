namespace DBV.Core.Dungeon
{
    /// <summary>엔티티 type 문자열(snake_case) ↔ EntityType 매핑의 단일 정의. 새 엔티티는 여기에서도 추가한다.</summary>
    public static class EntityTypeNames
    {
        private static readonly string[] Names =
        {
            null, // Unknown(0)은 이름이 없다
            "key_small",
            "key_boss",
            "door_locked",
            "switch",
            "door_switch",
            "push_block",
            "bomb_wall",
            "hook_point",
            "enemy_basic",
            "boss",
            "item_bomb",
            "block_reset"
        };

        // EntityType 순서와 Names 순서가 같아야 한다(테스트가 모든 값을 검사한다).
        public static bool TryParse(string name, out EntityType type)
        {
            if (name != null)
            {
                for (int i = 1; i < Names.Length; i++)
                {
                    if (Names[i] == name)
                    {
                        type = (EntityType)i;
                        return true;
                    }
                }
            }

            type = EntityType.Unknown;
            return false;
        }

        /// <summary>정의되지 않은 값(Unknown 포함)이면 null.</summary>
        public static string ToName(EntityType type)
        {
            int i = (int)type;
            return i > 0 && i < Names.Length ? Names[i] : null;
        }
    }

    /// <summary>goal type 문자열 ↔ GoalType 매핑의 단일 정의.</summary>
    public static class GoalTypeNames
    {
        public const string Exit = "exit";
        public const string Boss = "boss";

        public static bool TryParse(string name, out GoalType type)
        {
            if (name == Exit)
            {
                type = GoalType.Exit;
                return true;
            }

            if (name == Boss)
            {
                type = GoalType.Boss;
                return true;
            }

            type = GoalType.Exit;
            return false;
        }

        /// <summary>정의되지 않은 값이면 null.</summary>
        public static string ToName(GoalType type)
        {
            switch (type)
            {
                case GoalType.Exit: return Exit;
                case GoalType.Boss: return Boss;
                default: return null;
            }
        }
    }
}
