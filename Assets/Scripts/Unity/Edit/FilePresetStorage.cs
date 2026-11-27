using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DBV.Core.Dungeon.Edit;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 사용자 프리셋 로컬 파일 저장소: {root}/dbv_{key}.json (docs/specs/_archive/m5-3-room-preset.md §4.5).
    /// 키는 항상 StorageKey로 검증하고(경로 이탈 방어) 접두사 dbv_로 Windows 예약 이름을 피한다.
    /// 쓰기는 임시 파일에 쓴 뒤 교체하고, 모든 입출력 오류는 예외 대신 false로 돌려준다.
    /// </summary>
    public sealed class FilePresetStorage : IPresetStorage
    {
        private const string Prefix = "dbv_";
        private const string Ext = ".json";

        private readonly string _root;

        public FilePresetStorage(string root)
        {
            _root = root;
        }

        /// <summary>Application.persistentDataPath 아래 dungeons/presets 폴더.</summary>
        public static FilePresetStorage CreateDefault()
        {
            return new FilePresetStorage(Path.Combine(Application.persistentDataPath, "dungeons", "presets"));
        }

        private string PathOf(string key)
        {
            return Path.Combine(_root, Prefix + key + Ext);
        }

        public bool TryWrite(string key, string json)
        {
            if (!StorageKey.IsValid(key) || json == null)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(_root);
                string path = PathOf(key);
                string temp = path + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool TryRead(string key, out string json)
        {
            json = null;
            if (!StorageKey.IsValid(key))
            {
                return false;
            }

            try
            {
                string path = PathOf(key);
                if (!File.Exists(path))
                {
                    return false;
                }

                json = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch (Exception)
            {
                json = null;
                return false;
            }
        }

        public IReadOnlyList<string> List()
        {
            var keys = new List<string>();
            try
            {
                if (!Directory.Exists(_root))
                {
                    return keys;
                }

                foreach (string file in Directory.GetFiles(_root, Prefix + "*" + Ext))
                {
                    string name = Path.GetFileName(file);
                    string key = name.Substring(Prefix.Length, name.Length - Prefix.Length - Ext.Length);
                    if (StorageKey.IsValid(key))
                    {
                        keys.Add(key);
                    }
                }
            }
            catch (Exception)
            {
                // 목록을 못 읽으면 빈 목록
            }

            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        public bool Delete(string key)
        {
            if (!StorageKey.IsValid(key))
            {
                return false;
            }

            try
            {
                string path = PathOf(key);
                if (!File.Exists(path))
                {
                    return false;
                }

                File.Delete(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
