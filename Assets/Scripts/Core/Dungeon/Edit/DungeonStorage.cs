using System;
using System.Collections.Generic;

namespace DBV.Core.Dungeon.Edit
{
    public enum StorageKind
    {
        /// <summary>클리어 + 비용 지불이 끝난 던전(증명 포함).</summary>
        Saved,

        /// <summary>작업 중인 초안(비용과 증명 없음).</summary>
        Draft,

        /// <summary>남이 만든 것을 가져온 던전(docs/specs/_archive/m6-share.md). Saved와 섞이지 않고 증명을 함께 저장한다.</summary>
        Imported
    }

    /// <summary>
    /// 저장소 키 검증. 키는 던전 id인데 id는 파일에서 오는 신뢰하지 않는 문자열이라 경로 이탈을 막기 위해 문자를 제한한다.
    /// 모든 저장소 구현은 모든 메서드의 첫 줄에서 이것을 호출한다.
    /// </summary>
    public static class StorageKey
    {
        public const int MaxLength = 64;

        public static bool IsValid(string key)
        {
            if (key == null || key.Length < 1 || key.Length > MaxLength)
            {
                return false;
            }

            foreach (char c in key)
            {
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>던전 저장소. 구현은 예외 대신 false를 돌려준다. Draft는 proofJson이 null이고, Saved는 둘 다 null이 아니다.</summary>
    public interface IDungeonStorage
    {
        bool TryWrite(StorageKind kind, string key, string dungeonJson, string proofJson);

        bool TryRead(StorageKind kind, string key, out string dungeonJson, out string proofJson);

        /// <summary>키 목록(사전순, 서수 비교).</summary>
        IReadOnlyList<string> List(StorageKind kind);

        bool Delete(StorageKind kind, string key);
    }

    /// <summary>테스트와 샌드박스용 메모리 저장소. FailWrites로 쓰기 실패를 주입한다.</summary>
    public sealed class MemoryDungeonStorage : IDungeonStorage
    {
        private readonly Dictionary<string, string[]> _saved = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _draft = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> _imported = new Dictionary<string, string[]>(StringComparer.Ordinal);

        public bool FailWrites { get; set; }

        private Dictionary<string, string[]> Map(StorageKind kind)
        {
            return kind == StorageKind.Saved ? _saved : kind == StorageKind.Imported ? _imported : _draft;
        }

        public bool TryWrite(StorageKind kind, string key, string dungeonJson, string proofJson)
        {
            if (!StorageKey.IsValid(key) || FailWrites || dungeonJson == null)
            {
                return false;
            }

            if (kind != StorageKind.Draft && proofJson == null)
            {
                return false;
            }

            if (kind == StorageKind.Draft && proofJson != null)
            {
                return false;
            }

            Map(kind)[key] = new[] { dungeonJson, proofJson };
            return true;
        }

        public bool TryRead(StorageKind kind, string key, out string dungeonJson, out string proofJson)
        {
            dungeonJson = null;
            proofJson = null;
            string[] entry;
            if (!StorageKey.IsValid(key) || !Map(kind).TryGetValue(key, out entry))
            {
                return false;
            }

            dungeonJson = entry[0];
            proofJson = entry[1];
            return true;
        }

        public IReadOnlyList<string> List(StorageKind kind)
        {
            var keys = new List<string>(Map(kind).Keys);
            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        public bool Delete(StorageKind kind, string key)
        {
            return StorageKey.IsValid(key) && Map(kind).Remove(key);
        }
    }
}
