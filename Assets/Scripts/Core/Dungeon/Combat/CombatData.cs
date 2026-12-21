using System;
using System.Collections.Generic;
using System.Globalization;
using DBV.Core.Dungeon.Play;

namespace DBV.Core.Dungeon.Combat
{
    /// <summary>
    /// 공격 하나의 값(docs/specs/m6-7-combat-feel.md §11.1). 공격하는 쪽의 데이터(EnemyData, CharacterData)가 id로 가진다.
    /// 던전 JSON이 아니라 게임이 가진 표다(던전 파일의 EntityData와 다르다).
    /// </summary>
    public sealed class AttackData
    {
        public AttackData(string id, int knockbackUnits, int knockbackTicks)
        {
            Id = id;
            KnockbackUnits = knockbackUnits;
            KnockbackTicks = knockbackTicks;
        }

        public string Id { get; private set; }

        /// <summary>맞은 쪽이 밀리는 총 거리(1칸 = 1000). 0이면 밀리지 않는다.</summary>
        public int KnockbackUnits { get; private set; }

        /// <summary>밀리는 시간(틱).</summary>
        public int KnockbackTicks { get; private set; }

        /// <summary>틱당 이동량(축 방향 기준).</summary>
        public int KnockbackPerTick { get { return KnockbackUnits / KnockbackTicks; } }
    }

    /// <summary>몬스터 종류 하나의 값. Id는 던전의 적 타입(enemy_basic, boss)과 같다.</summary>
    public sealed class EnemyData
    {
        public EnemyData(string id, bool pushable, string slashAttackId, string slamAttackId)
        {
            Id = id;
            Pushable = pushable;
            SlashAttackId = slashAttackId;
            SlamAttackId = slamAttackId;
        }

        public string Id { get; private set; }

        /// <summary>맞았을 때 밀려나는가(보스는 false).</summary>
        public bool Pushable { get; private set; }

        public string SlashAttackId { get; private set; }

        /// <summary>내려찍기를 안 하면 CombatDataTable.NoneId("None"). 빈 칸은 CSV에서 허용되지 않는다.</summary>
        public string SlamAttackId { get; private set; }

        public bool HasSlam { get { return SlamAttackId != CombatDataTable.NoneId; } }
    }

    /// <summary>플레이어 캐릭터 하나의 값. 스킬이 생기면 공격 id를 더한다.</summary>
    public sealed class CharacterData
    {
        public CharacterData(string id, string basicAttackId)
        {
            Id = id;
            BasicAttackId = basicAttackId;
        }

        public string Id { get; private set; }

        public string BasicAttackId { get; private set; }
    }

    /// <summary>CSV 내용이 틀렸다. 메시지에 파일 이름과 줄 번호가 들어 있다.</summary>
    public sealed class CombatDataException : Exception
    {
        public CombatDataException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 전투 데이터 표(§11). 세 CSV의 문자열을 받아 Data를 만들고 검사하고 id로 찾아 준다. Core는 파일을 읽지 않는다
    /// (Unity 쪽이 읽어 넘긴다). 형식: 첫 열 Id, 첫 줄 헤더, '#' 줄과 빈 줄 무시, 쉼표 구분, 따옴표 없음.
    /// </summary>
    public sealed class CombatDataTable
    {
        public const string AttackFile = "AttackData.csv";
        public const string EnemyFile = "EnemyData.csv";
        public const string CharacterFile = "CharacterData.csv";

        /// <summary>"없음"을 뜻하는 예약어. 어느 CSV의 Id로도 쓸 수 없고, 허용된 칸(SlamAttackId)에서만 값으로 쓴다.</summary>
        public const string NoneId = "None";

        public const string PlayerId = "player";
        public const string EnemyBasicId = "enemy_basic";
        public const string BossId = "boss";

        private readonly Dictionary<string, AttackData> _attacks = new Dictionary<string, AttackData>();
        private readonly Dictionary<string, EnemyData> _enemies = new Dictionary<string, EnemyData>();
        private readonly Dictionary<string, CharacterData> _characters = new Dictionary<string, CharacterData>();

        private CombatDataTable()
        {
        }

        public IEnumerable<AttackData> Attacks { get { return _attacks.Values; } }

        public AttackData GetAttack(string id)
        {
            AttackData a;
            if (id == null || !_attacks.TryGetValue(id, out a))
            {
                throw new CombatDataException("unknown attack id: " + id);
            }

            return a;
        }

        public EnemyData GetEnemy(string id)
        {
            EnemyData e;
            if (id == null || !_enemies.TryGetValue(id, out e))
            {
                throw new CombatDataException("unknown enemy id: " + id);
            }

            return e;
        }

        public CharacterData GetCharacter(string id)
        {
            CharacterData c;
            if (id == null || !_characters.TryGetValue(id, out c))
            {
                throw new CombatDataException("unknown character id: " + id);
            }

            return c;
        }

        /// <summary>플레이어 기본 공격.</summary>
        public AttackData PlayerBasicAttack
        {
            get { return GetAttack(GetCharacter(PlayerId).BasicAttackId); }
        }

        public AttackData SlashOf(EnemyData e)
        {
            return GetAttack(e.SlashAttackId);
        }

        public AttackData SlamOf(EnemyData e)
        {
            if (!e.HasSlam)
            {
                throw new CombatDataException("'" + e.Id + "' has no slam attack (" + NoneId + ")");
            }

            return GetAttack(e.SlamAttackId);
        }

        public static CombatDataTable Parse(string attackCsv, string enemyCsv, string characterCsv)
        {
            var t = new CombatDataTable();
            foreach (Row r in Read(AttackFile, attackCsv, "Id", "KnockbackUnits", "KnockbackTicks"))
            {
                int units = r.Int("KnockbackUnits", 0);
                int ticks = r.Int("KnockbackTicks", 1);
                var a = new AttackData(r.Id, units, ticks);
                if (units % ticks != 0)
                {
                    // 틱당 이동량은 정수라서 나누어떨어져야 실제로 밀리는 거리가 표의 값과 같다.
                    throw r.Error("KnockbackUnits (" + units + ") must be divisible by KnockbackTicks (" + ticks + ")");
                }

                if (units > 0 && (long)units * 100 < (long)ticks * PlayTuning.PlayerSpeed * CombatTuning.KnockbackMinPercentOfPlayerSpeed)
                {
                    throw r.Error("knockback per tick must be at least " + CombatTuning.KnockbackMinPercentOfPlayerSpeed +
                        "% of the player speed (" + units + "/" + ticks + " ticks)");
                }

                Add(t._attacks, r, a);
            }

            foreach (Row r in Read(EnemyFile, enemyCsv, "Id", "Pushable", "SlashAttackId", "SlamAttackId"))
            {
                Add(t._enemies, r, new EnemyData(r.Id, r.Bool("Pushable"), r.Text("SlashAttackId"), r.Text("SlamAttackId")));
            }

            foreach (Row r in Read(CharacterFile, characterCsv, "Id", "BasicAttackId"))
            {
                Add(t._characters, r, new CharacterData(r.Id, r.Text("BasicAttackId")));
            }

            foreach (EnemyData e in t._enemies.Values)
            {
                RequireAttack(t, EnemyFile, e.Id, e.SlashAttackId, false);
                RequireAttack(t, EnemyFile, e.Id, e.SlamAttackId, true);
            }

            foreach (CharacterData c in t._characters.Values)
            {
                RequireAttack(t, CharacterFile, c.Id, c.BasicAttackId, false);
            }

            foreach (string need in new[] { EnemyBasicId, BossId })
            {
                if (!t._enemies.ContainsKey(need))
                {
                    throw new CombatDataException(EnemyFile + ": missing required Id '" + need + "'");
                }
            }

            if (!t._characters.ContainsKey(PlayerId))
            {
                throw new CombatDataException(CharacterFile + ": missing required Id '" + PlayerId + "'");
            }

            return t;
        }

        /// <summary>공격 id 칸을 확인한다. noneAllowed가 true인 칸만 None("없음")을 쓸 수 있다.</summary>
        private static void RequireAttack(CombatDataTable t, string file, string owner, string attackId, bool noneAllowed)
        {
            if (attackId == NoneId)
            {
                if (!noneAllowed)
                {
                    throw new CombatDataException(file + ": '" + owner + "' needs a real attack id here, not " + NoneId);
                }

                return;
            }

            if (!t._attacks.ContainsKey(attackId))
            {
                throw new CombatDataException(file + ": '" + owner + "' refers to unknown attack id '" + attackId + "'");
            }
        }

        private static void Add<T>(Dictionary<string, T> map, Row r, T value)
        {
            if (map.ContainsKey(r.Id))
            {
                throw r.Error("duplicate Id '" + r.Id + "'");
            }

            map[r.Id] = value;
        }

        private static List<Row> Read(string file, string csv, params string[] columns)
        {
            var rows = new List<Row>();
            if (csv == null)
            {
                throw new CombatDataException(file + ": no content");
            }

            string[] lines = csv.TrimStart((char)0xFEFF).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string[] header = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] cells = line.Split(',');
                for (int c = 0; c < cells.Length; c++)
                {
                    cells[c] = cells[c].Trim();
                }

                if (header == null)
                {
                    header = cells;
                    if (header.Length == 0 || header[0] != "Id")
                    {
                        throw new CombatDataException(file + ":" + (i + 1) + ": first column must be 'Id'");
                    }

                    for (int a = 0; a < header.Length; a++)
                    {
                        if (header[a].Length == 0)
                        {
                            throw new CombatDataException(file + ":" + (i + 1) + ": empty column name");
                        }

                        for (int b = a + 1; b < header.Length; b++)
                        {
                            if (header[a] == header[b])
                            {
                                throw new CombatDataException(file + ":" + (i + 1) + ": duplicate column '" + header[a] + "'");
                            }
                        }
                    }

                    foreach (string need in columns)
                    {
                        if (Array.IndexOf(header, need) < 0)
                        {
                            throw new CombatDataException(file + ":" + (i + 1) + ": missing column '" + need + "'");
                        }
                    }

                    continue;
                }

                var row = new Row(file, i + 1, header, cells);
                if (cells.Length != header.Length)
                {
                    throw row.Error("expected " + header.Length + " cells but found " + cells.Length);
                }

                for (int c = 0; c < cells.Length; c++)
                {
                    if (cells[c].Length == 0)
                    {
                        throw row.Error("empty cell in column '" + header[c] + "' (write " + NoneId + " for \"nothing\")");
                    }
                }

                if (row.Id == NoneId)
                {
                    throw row.Error("'" + NoneId + "' is reserved and cannot be an Id");
                }

                rows.Add(row);
            }

            if (header == null)
            {
                throw new CombatDataException(file + ": no header");
            }

            return rows;
        }

        private sealed class Row
        {
            private readonly string _file;
            private readonly int _line;
            private readonly string[] _header;
            private readonly string[] _cells;

            public Row(string file, int line, string[] header, string[] cells)
            {
                _file = file;
                _line = line;
                _header = header;
                _cells = cells;
            }

            public string Id { get { return _cells[0]; } }

            public CombatDataException Error(string message)
            {
                return new CombatDataException(_file + ":" + _line + ": " + message);
            }

            public string Text(string column)
            {
                return _cells[Array.IndexOf(_header, column)];
            }

            public int Int(string column, int min)
            {
                int v;
                if (!int.TryParse(Text(column), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                {
                    throw Error("'" + column + "' is not an integer: '" + Text(column) + "'");
                }

                if (v < min)
                {
                    throw Error("'" + column + "' must be at least " + min + " but is " + v);
                }

                return v;
            }

            public bool Bool(string column)
            {
                string s = Text(column);
                if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                throw Error("'" + column + "' must be true or false but is '" + s + "'");
            }
        }
    }
}
