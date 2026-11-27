using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using UnityEngine;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity
{
    /// <summary>실제 시각을 돌려주는 IClock. Core는 DateTime.UtcNow를 직접 쓰지 않으므로 Unity 쪽에서만 만든다.</summary>
    public sealed class UnityClock : IClock
    {
        public DateTime UtcNow
        {
            get { return DateTime.UtcNow; }
        }
    }

    /// <summary>
    /// 마을과 연결하기 전까지 에디터가 쓰는 디버그용 샌드박스 원장의 시작 자원 [임시]. 저장해도 실제 마을 자원은 줄지 않는다
    /// (docs/specs/_archive/m5-editor.md §7). UI에 SANDBOX로 표시한다. 마을 연결 때는 ILedger 구현만 바꾼다.
    /// </summary>
    public static class EditorSandbox
    {
        public static readonly CoreResources StartingBalance = new CoreResources(5000, 5000, 0); // [임시] 방 30개(Wood 1500, Stone 900)+요소를 저장해 볼 수 있는 크기
        public const string Label = "SANDBOX";
    }

    /// <summary>
    /// 로컬 파일 저장소: {root}/saved/dbv_{key}.json(+ dbv_{key}.clear.json), {root}/draft/dbv_{key}.json.
    /// 키는 항상 StorageKey로 검증하고(경로 이탈 방어), 파일 이름 접두사 dbv_로 Windows 예약 이름(CON 등)을 피한다.
    /// 쓰기는 임시 파일에 쓴 뒤 교체하고, 모든 입출력 오류는 예외 대신 false로 돌려준다.
    /// </summary>
    public sealed class FileDungeonStorage : IDungeonStorage
    {
        private const string Prefix = "dbv_";
        private const string DungeonExt = ".json";
        private const string ProofExt = ".clear.json";

        private readonly string _root;

        public FileDungeonStorage(string root)
        {
            _root = root;
        }

        /// <summary>Application.persistentDataPath 아래 dungeons 폴더.</summary>
        public static FileDungeonStorage CreateDefault()
        {
            return new FileDungeonStorage(Path.Combine(Application.persistentDataPath, "dungeons"));
        }

        private string Dir(StorageKind kind)
        {
            return Path.Combine(_root, kind == StorageKind.Saved ? "saved" : kind == StorageKind.Imported ? "imported" : "draft");
        }

        private string DungeonPath(StorageKind kind, string key)
        {
            return Path.Combine(Dir(kind), Prefix + key + DungeonExt);
        }

        private string ProofPath(StorageKind kind, string key)
        {
            return Path.Combine(Dir(kind), Prefix + key + ProofExt);
        }

        public bool TryWrite(StorageKind kind, string key, string dungeonJson, string proofJson)
        {
            if (!StorageKey.IsValid(key) || dungeonJson == null)
            {
                return false;
            }

            if ((kind != StorageKind.Draft) != (proofJson != null))
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(Dir(kind));
                // 증명을 먼저 쓴다. 중간에 끊겨도 상태는 항상 재생으로 판정하므로 거짓 클리어는 생기지 않는다.
                if (proofJson != null && !WriteAtomic(ProofPath(kind, key), proofJson))
                {
                    return false;
                }

                return WriteAtomic(DungeonPath(kind, key), dungeonJson);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool TryRead(StorageKind kind, string key, out string dungeonJson, out string proofJson)
        {
            dungeonJson = null;
            proofJson = null;
            if (!StorageKey.IsValid(key))
            {
                return false;
            }

            try
            {
                string path = DungeonPath(kind, key);
                if (!File.Exists(path))
                {
                    return false;
                }

                dungeonJson = File.ReadAllText(path, Encoding.UTF8);
                if (kind != StorageKind.Draft && File.Exists(ProofPath(kind, key)))
                {
                    proofJson = File.ReadAllText(ProofPath(kind, key), Encoding.UTF8);
                }

                return true;
            }
            catch (Exception)
            {
                dungeonJson = null;
                proofJson = null;
                return false;
            }
        }

        public IReadOnlyList<string> List(StorageKind kind)
        {
            var keys = new List<string>();
            try
            {
                string dir = Dir(kind);
                if (!Directory.Exists(dir))
                {
                    return keys;
                }

                foreach (string file in Directory.GetFiles(dir, Prefix + "*" + DungeonExt))
                {
                    string name = Path.GetFileName(file);
                    if (name.EndsWith(ProofExt, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string key = name.Substring(Prefix.Length, name.Length - Prefix.Length - DungeonExt.Length);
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

        public bool Delete(StorageKind kind, string key)
        {
            if (!StorageKey.IsValid(key))
            {
                return false;
            }

            try
            {
                string path = DungeonPath(kind, key);
                bool existed = File.Exists(path);
                if (existed)
                {
                    File.Delete(path);
                }

                if (kind != StorageKind.Draft && File.Exists(ProofPath(kind, key)))
                {
                    File.Delete(ProofPath(kind, key));
                }

                return existed;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool WriteAtomic(string path, string content)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, content, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            return true;
        }
    }
}
