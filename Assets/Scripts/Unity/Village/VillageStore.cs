using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>저장 파일 읽기 결과. Failed는 파일이 있는데 읽지 못한 경우다(새 마을로 덮어쓰면 안 된다).</summary>
    public enum StoreRead
    {
        Missing,
        Ok,
        Failed
    }

    /// <summary>마을 저장 파일 하나의 읽기/쓰기 경계(docs/specs/_archive/village-economy.md §4.4). 입출력 오류는 예외 대신 결과값으로 돌려준다.</summary>
    public interface IVillageStore
    {
        /// <summary>파일이 있으면 내용을 읽고 Ok. 없으면 Missing, 있는데 읽지 못하면 Failed(둘 다 text = null).</summary>
        StoreRead TryRead(out string text);

        bool TryWrite(string text);

        /// <summary>지금 파일을 읽지 않는 이름(village.bad-{stamp}.json)으로 옮긴다. 옮긴 이름을 돌려주고, 실패하면 null.</summary>
        string MoveAside(DateTime utcNow);
    }

    /// <summary>시험용 메모리 저장소. 옮긴 내용은 Aside에 남는다.</summary>
    public sealed class MemoryVillageStore : IVillageStore
    {
        public string Text;
        public string Aside;
        public bool FailReads;
        public bool FailWrites;
        public bool FailMoves;
        public int WriteCount { get; private set; }

        public StoreRead TryRead(out string text)
        {
            text = null;
            if (Text == null)
            {
                return StoreRead.Missing;
            }

            if (FailReads)
            {
                return StoreRead.Failed;
            }

            text = Text;
            return StoreRead.Ok;
        }

        public bool TryWrite(string text)
        {
            if (FailWrites)
            {
                return false;
            }

            Text = text;
            WriteCount++;
            return true;
        }

        public string MoveAside(DateTime utcNow)
        {
            if (FailMoves)
            {
                return null;
            }

            Aside = Text;
            Text = null;
            return FileVillageStore.AsideName(utcNow);
        }
    }

    /// <summary>
    /// 로컬 파일 저장소: {root}/village.json. 쓰기는 임시 파일에 쓴 뒤 교체한다(쓰다 끊겨도 옛 파일이 남는다).
    /// 손상 파일은 덮어쓰지 않고 {root}/village.bad-{yyyyMMddHHmmss}.json으로 옮긴다 [임시].
    /// </summary>
    public sealed class FileVillageStore : IVillageStore
    {
        public const string FileName = "village.json";

        private readonly string _root;

        public FileVillageStore(string root)
        {
            _root = root;
        }

        /// <summary>Application.persistentDataPath 아래 village 폴더 [임시].</summary>
        public static FileVillageStore CreateDefault()
        {
            return new FileVillageStore(Path.Combine(Application.persistentDataPath, "village"));
        }

        public string Root
        {
            get { return _root; }
        }

        public string FilePath
        {
            get { return Path.Combine(_root, FileName); }
        }

        public static string AsideName(DateTime utcNow)
        {
            return "village.bad-" + utcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".json";
        }

        public StoreRead TryRead(out string text)
        {
            text = null;
            try
            {
                if (!File.Exists(FilePath))
                {
                    return StoreRead.Missing;
                }

                text = File.ReadAllText(FilePath, Encoding.UTF8);
                return StoreRead.Ok;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                text = null;
                return StoreRead.Failed;
            }
        }

        public bool TryWrite(string text)
        {
            string temp = FilePath + ".tmp";
            try
            {
                Directory.CreateDirectory(_root);
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    File.Replace(temp, FilePath, null);
                }
                else
                {
                    File.Move(temp, FilePath);
                }

                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException)
                {
                    // 임시 파일 정리 실패는 무시한다(다음 쓰기가 덮어쓴다).
                }

                return false;
            }
        }

        public string MoveAside(DateTime utcNow)
        {
            try
            {
                string name = AsideName(utcNow);
                string target = Path.Combine(_root, name);
                for (int n = 1; File.Exists(target); n++)
                {
                    name = AsideName(utcNow).Replace(".json", "-" + n + ".json");
                    target = Path.Combine(_root, name);
                }

                File.Move(FilePath, target);
                return name;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
