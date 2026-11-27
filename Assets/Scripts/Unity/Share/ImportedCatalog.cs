using System.Collections.Generic;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;

namespace DBV.Unity
{
    public sealed class ImportedEntry
    {
        public string Key;

        /// <summary>정리된 이름(DisplayNames.Sanitize).</summary>
        public string DisplayName;

        public int RoomCount;

        /// <summary>키에서 접두사를 뗀 앞 6자. 같은 이름의 던전을 구분한다.</summary>
        public string ShortHash;
    }

    /// <summary>
    /// 가져온 던전 목록 (docs/specs/_archive/m6-2-share-ui.md §4.2). 저장소를 읽기만 한다. 디스크의 파일도 신뢰하지 않으므로
    /// 읽거나 검증이 안 되는 항목은 건너뛴다.
    /// </summary>
    public sealed class ImportedCatalog
    {
        /// <summary>[임시] 가져온 던전 최대 개수.</summary>
        public const int MaxImported = 50;

        public const int ShortHashChars = 6;

        private readonly List<ImportedEntry> _entries = new List<ImportedEntry>();

        public IReadOnlyList<ImportedEntry> Entries
        {
            get { return _entries; }
        }

        /// <summary>저장소에 있는 키 수(깨진 파일 포함). 디스크가 차는 것을 막는 기준이다.</summary>
        public int StoredCount { get; private set; }

        public bool IsFull
        {
            get { return StoredCount >= MaxImported; }
        }

        public void Refresh(IDungeonStorage storage)
        {
            _entries.Clear();
            StoredCount = 0;
            if (storage == null)
            {
                return;
            }

            IReadOnlyList<string> keys = storage.List(StorageKind.Imported);
            StoredCount = keys.Count;
            foreach (string key in keys)
            {
                string dungeonJson;
                string proofJson;
                if (!storage.TryRead(StorageKind.Imported, key, out dungeonJson, out proofJson))
                {
                    continue;
                }

                DungeonLoadResult loaded = DungeonLoader.Load(dungeonJson);
                if (!loaded.Success)
                {
                    continue;
                }

                _entries.Add(new ImportedEntry
                {
                    Key = key,
                    DisplayName = DisplayNames.Sanitize(loaded.Data.Name),
                    RoomCount = loaded.Data.Rooms == null ? 0 : loaded.Data.Rooms.Count,
                    ShortHash = ShortHashOf(key)
                });
            }
        }

        public static string ShortHashOf(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            string body = key.Length > 1 && key[0] == 'i' ? key.Substring(1) : key;
            return body.Length > ShortHashChars ? body.Substring(0, ShortHashChars) : body;
        }
    }
}
