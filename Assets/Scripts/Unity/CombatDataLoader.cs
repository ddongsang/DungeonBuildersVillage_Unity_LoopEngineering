using DBV.Core.Dungeon.Combat;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 전투 데이터 CSV(Assets/Resources/Data/Combat/*.csv)를 읽어 Core의 CombatDataTable로 만든다
    /// (docs/specs/_archive/m6-7-combat-feel.md §11.2). Core는 파일을 읽지 않으므로 문자열만 넘긴다.
    /// 읽기는 시작할 때 한 번이고, 한 번 만든 표는 다시 쓴다. 파일이 없거나 틀리면 예외로 멈춘다(조용히 기본값으로 가지 않는다).
    /// </summary>
    public static class CombatDataLoader
    {
        private const string Folder = "Data/Combat/";

        private static CombatDataTable _cached;

        public static CombatDataTable Load()
        {
            if (_cached == null)
            {
                _cached = CombatDataTable.Parse(Read("AttackData"), Read("EnemyData"), Read("CharacterData"), Read("TerrainData"));
            }

            return _cached;
        }

        /// <summary>시험이나 파일을 고친 뒤 다시 읽고 싶을 때.</summary>
        public static void Reset()
        {
            _cached = null;
        }

        private static string Read(string name)
        {
            TextAsset asset = Resources.Load<TextAsset>(Folder + name);
            if (asset == null)
            {
                throw new CombatDataException("missing Resources/" + Folder + name + ".csv");
            }

            return asset.text;
        }
    }
}
