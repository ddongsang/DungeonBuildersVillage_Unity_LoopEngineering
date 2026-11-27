using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DBV.Core.Dungeon.Share;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 고정 폴더 공유 파일 (docs/specs/_archive/m6-2-share-ui.md §4.1): {root}/export 에 쓰고 {root}/inbox 에서 읽는다.
    /// 모든 입출력 오류는 예외 대신 false/오류 코드로 돌려준다. 이름은 폴더 안의 순수 파일 이름만 허용한다.
    /// </summary>
    public sealed class FileShareFiles : IShareFiles
    {
        /// <summary>[임시] 받은 편지함 목록 최대 개수.</summary>
        public const int MaxInboxFiles = 50;

        /// <summary>읽기 전에 보는 파일 크기 한도(바이트). 공유 코드 글자 한도 + BOM 여유. 큰 파일은 열지 않는다.</summary>
        public const long MaxReadBytes = ShareLimits.MaxShareCodeChars + 3;

        private const string JsonExt = ".json";

        private readonly string _exportDir;
        private readonly string _inboxDir;

        public FileShareFiles(string root)
        {
            _exportDir = Path.Combine(root, "export");
            _inboxDir = Path.Combine(root, "inbox");
        }

        /// <summary>Application.persistentDataPath 아래 dungeons/share 폴더.</summary>
        public static FileShareFiles CreateDefault()
        {
            return new FileShareFiles(Path.Combine(Application.persistentDataPath, "dungeons", "share"));
        }

        public string ExportDirectory
        {
            get { return _exportDir; }
        }

        public string InboxDirectory
        {
            get { return _inboxDir; }
        }

        /// <summary>폴더 경로가 아닌 파일 이름 하나인가(경로 이탈 방어).</summary>
        public static bool IsPlainFileName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 200 || name == "." || name == "..")
            {
                return false;
            }

            if (name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0 || name.IndexOf(':') >= 0)
            {
                return false;
            }

            return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        public bool TryWriteExport(string fileName, string text, out string fullPath)
        {
            fullPath = null;
            if (!IsPlainFileName(fileName) || text == null)
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(_exportDir);
                string path = Path.Combine(_exportDir, fileName);
                string temp = path + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temp, path);
                fullPath = path;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public IReadOnlyList<ShareFileInfo> ListInbox()
        {
            var list = new List<ShareFileInfo>();
            try
            {
                if (!Directory.Exists(_inboxDir))
                {
                    return list;
                }

                var names = new List<string>();
                foreach (string file in Directory.GetFiles(_inboxDir))
                {
                    string name = Path.GetFileName(file);
                    if (name.EndsWith(JsonExt, StringComparison.OrdinalIgnoreCase) && IsPlainFileName(name))
                    {
                        names.Add(name);
                    }
                }

                names.Sort(StringComparer.Ordinal);
                foreach (string name in names)
                {
                    if (list.Count >= MaxInboxFiles)
                    {
                        break;
                    }

                    list.Add(new ShareFileInfo(name, new FileInfo(Path.Combine(_inboxDir, name)).Length));
                }
            }
            catch (Exception)
            {
                // 목록을 못 읽으면 지금까지 모은 것만
            }

            return list;
        }

        public bool TryReadInbox(string fileName, out string text, out ShareError error)
        {
            text = null;
            error = ShareError.None;
            if (!IsPlainFileName(fileName))
            {
                error = ShareError.StorageFailed;
                return false;
            }

            try
            {
                string path = Path.Combine(_inboxDir, fileName);
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    error = ShareError.StorageFailed;
                    return false;
                }

                // 큰 파일은 열지 않고 거부한다(메모리를 채우는 입력 방어).
                if (info.Length > MaxReadBytes)
                {
                    error = ShareError.TooLarge;
                    return false;
                }

                text = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch (Exception)
            {
                text = null;
                error = ShareError.StorageFailed;
                return false;
            }
        }
    }
}
