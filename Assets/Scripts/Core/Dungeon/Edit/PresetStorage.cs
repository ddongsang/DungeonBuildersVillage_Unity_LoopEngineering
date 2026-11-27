using System;
using System.Collections.Generic;
using System.Text;

namespace DBV.Core.Dungeon.Edit
{
    /// <summary>사용자 프리셋 저장소 (docs/specs/_archive/m5-3-room-preset.md §4.5). 키는 StorageKey 규칙. 구현은 예외 대신 false를 돌려준다.</summary>
    public interface IPresetStorage
    {
        bool TryWrite(string key, string json);

        bool TryRead(string key, out string json);

        /// <summary>키 목록(사전순, 서수 비교).</summary>
        IReadOnlyList<string> List();

        bool Delete(string key);
    }

    /// <summary>테스트와 샌드박스용 메모리 저장소. FailWrites로 쓰기 실패를 주입한다.</summary>
    public sealed class MemoryPresetStorage : IPresetStorage
    {
        private readonly Dictionary<string, string> _items = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool FailWrites { get; set; }

        public bool TryWrite(string key, string json)
        {
            if (!StorageKey.IsValid(key) || FailWrites || json == null)
            {
                return false;
            }

            _items[key] = json;
            return true;
        }

        public bool TryRead(string key, out string json)
        {
            json = null;
            return StorageKey.IsValid(key) && _items.TryGetValue(key, out json);
        }

        public IReadOnlyList<string> List()
        {
            var keys = new List<string>(_items.Keys);
            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        public bool Delete(string key)
        {
            return StorageKey.IsValid(key) && _items.Remove(key);
        }
    }

    public enum PresetStoreResult
    {
        Ok,
        Invalid,
        TooMany,
        TooLarge,
        WriteFailed,
        NotFound
    }

    /// <summary>
    /// 사용자 프리셋 모음. 저장소에서 읽은 파일은 던전과 같은 엄격한 읽기 + RoomPresetValidator를 통과한 것만 목록에 나온다
    /// (통과하지 못한 파일은 건너뛴다). 파일은 신뢰하지 않는 입력이다.
    /// </summary>
    public sealed class PresetLibrary
    {
        public const string IdPrefix = "u";

        private readonly IPresetStorage _storage;

        public PresetLibrary(IPresetStorage storage)
        {
            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            _storage = storage;
        }

        /// <summary>읽을 수 있고 검증을 통과한 사용자 프리셋(키 사전순).</summary>
        public List<RoomPreset> Load()
        {
            var result = new List<RoomPreset>();
            foreach (string key in _storage.List())
            {
                RoomPreset preset;
                if (TryLoad(key, out preset))
                {
                    result.Add(preset);
                }
            }

            return result;
        }

        /// <summary>다음 자동 id(u + 번호). 읽을 수 없는 파일의 키도 세어서 덮어쓰지 않는다.</summary>
        public string NextUserId()
        {
            int max = 0;
            foreach (string key in _storage.List())
            {
                if (key == null || key.Length < 2 || key.Length > 10 || !key.StartsWith(IdPrefix, StringComparison.Ordinal))
                {
                    continue;
                }

                int n = 0;
                bool ok = true;
                for (int i = 1; i < key.Length; i++)
                {
                    if (key[i] < '0' || key[i] > '9')
                    {
                        ok = false;
                        break;
                    }

                    n = n * 10 + (key[i] - '0');
                }

                if (ok && n > max)
                {
                    max = n;
                }
            }

            return IdPrefix + (max + 1);
        }

        /// <summary>프리셋을 저장한다. 검증, 개수 한도, 파일 크기 한도를 모두 쓰기 전에 본다.</summary>
        public PresetStoreResult Save(RoomPreset preset)
        {
            if (preset == null || preset.IsBuiltIn || !RoomPresetValidator.IsValid(preset))
            {
                return PresetStoreResult.Invalid;
            }

            string existing;
            if (!_storage.TryRead(preset.Id, out existing) && _storage.List().Count >= DungeonLimits.MaxUserPresets)
            {
                return PresetStoreResult.TooMany;
            }

            string json = DungeonWriter.WritePreset(preset.Room);
            if (Encoding.UTF8.GetByteCount(json) > DungeonLimits.MaxPresetFileBytes)
            {
                return PresetStoreResult.TooLarge;
            }

            return _storage.TryWrite(preset.Id, json) ? PresetStoreResult.Ok : PresetStoreResult.WriteFailed;
        }

        public PresetStoreResult Delete(string id)
        {
            return _storage.Delete(id) ? PresetStoreResult.Ok : PresetStoreResult.NotFound;
        }

        private bool TryLoad(string key, out RoomPreset preset)
        {
            preset = null;
            string json;
            RoomData room;
            List<ReadError> errors;
            if (!StorageKey.IsValid(key) || !_storage.TryRead(key, out json)
                || !DungeonReader.TryReadPreset(json, out room, out errors))
            {
                return false;
            }

            // 파일 안의 방 id는 키와 같아야 한다(다르면 손상으로 본다).
            var candidate = new RoomPreset { Id = key, IsBuiltIn = false, Room = room };
            if (room.Id != key || !RoomPresetValidator.IsValid(candidate))
            {
                return false;
            }

            preset = candidate;
            return true;
        }
    }
}
