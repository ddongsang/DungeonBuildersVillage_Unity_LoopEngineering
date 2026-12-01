using System;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;

namespace DBV.Unity
{
    /// <summary>
    /// 마을의 가져오기/삭제/탐험 동작 (docs/specs/_archive/m6-2-share-ui.md §4.4, §4.6). 가져오기 판정은 전부 ShareImporter가 워커에서 하고,
    /// 이 클래스는 입력을 메인 스레드에서 읽어 넘기고 결과를 문구와 목록 갱신으로 바꾼다. 자원(원장)은 받지도 쓰지도 않는다.
    /// </summary>
    public sealed class ShareImportActions
    {
        // 문구는 현재 UI 언어를 따른다(UiText). 시험은 같은 언어로 비교한다.
        public static string BusyText { get { return UiText.Get("share.busy"); } }
        public static string WorkingText { get { return UiText.Get("share.importing"); } }
        public static string FullText { get { return UiText.Get("share.list_full"); } }
        public static string DamagedText { get { return UiText.Get("share.damaged"); } }
        public static string EmptyClipboardText { get { return UiText.Get("share.clipboard_empty"); } }
        public static string DeletedText { get { return UiText.Get("share.deleted"); } }
        public static string AlreadySuffix { get { return UiText.Get("share.already"); } }

        /// <summary>오류 문구에 덧붙이는 첫 오류 한 줄의 최대 글자 수.</summary>
        public const int DetailChars = 60;

        private readonly IDungeonStorage _storage;
        private readonly IClock _clock;
        private readonly IClipboard _clipboard;
        private readonly IShareFiles _files;
        private readonly ShareJobs _jobs;
        private readonly ImportedCatalog _catalog;
        private readonly SceneFlow _flow;

        public ShareImportActions(IDungeonStorage storage, IClock clock, IClipboard clipboard, IShareFiles files, ShareJobs jobs,
            ImportedCatalog catalog, SceneFlow flow)
        {
            _storage = storage;
            _clock = clock;
            _clipboard = clipboard;
            _files = files;
            _jobs = jobs;
            _catalog = catalog;
            _flow = flow;
        }

        /// <summary>클립보드의 공유 코드(또는 봉투 JSON)를 가져온다. 시작하지 못하면 false.</summary>
        public bool PasteCode(Action<string> report, Action onChanged)
        {
            string text = _clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text))
            {
                report(EmptyClipboardText);
                return false;
            }

            return StartImport(text, report, onChanged);
        }

        /// <summary>받은 편지함의 파일 하나를 가져온다.</summary>
        public bool ImportInbox(string fileName, Action<string> report, Action onChanged)
        {
            if (_jobs.Busy)
            {
                report(BusyText);
                return false;
            }

            string text;
            ShareError error;
            if (!_files.TryReadInbox(fileName, out text, out error))
            {
                report(ShareMessages.Describe(error));
                return false;
            }

            return StartImport(text, report, onChanged);
        }

        private bool StartImport(string text, Action<string> report, Action onChanged)
        {
            if (_jobs.Busy)
            {
                report(BusyText);
                return false;
            }

            _catalog.Refresh(_storage);
            if (_catalog.IsFull)
            {
                report(FullText);
                return false;
            }

            int before = _catalog.StoredCount;
            IDungeonStorage storage = _storage;
            IClock clock = _clock;
            bool started = _jobs.TryStart(
                () => ShareImporter.Import(text, storage, clock),
                () => new ImportResult { Error = ShareError.StorageFailed },
                result =>
                {
                    _catalog.Refresh(_storage);
                    report(Describe(result, before));
                    onChanged();
                });
            if (!started)
            {
                report(BusyText);
                return false;
            }

            if (_jobs.Busy)
            {
                report(WorkingText);
            }

            return true;
        }

        private string Describe(ImportResult result, int storedBefore)
        {
            if (!result.Ok)
            {
                string text = ShareMessages.Describe(result.Error);
                string detail = FirstDetail(result);
                return detail == null ? text : text + ": " + detail;
            }

            string name = result.Key;
            string hash = ImportedCatalog.ShortHashOf(result.Key);
            foreach (ImportedEntry entry in _catalog.Entries)
            {
                if (entry.Key == result.Key)
                {
                    name = entry.DisplayName;
                }
            }

            string message = UiText.Format("share.imported", name, hash);
            return _catalog.StoredCount == storedBefore ? message + AlreadySuffix : message;
        }

        private static string FirstDetail(ImportResult result)
        {
            if (result.Error != ShareError.InvalidDungeon)
            {
                return null;
            }

            if (result.ReadErrors != null && result.ReadErrors.Count > 0)
            {
                return DisplayNames.Sanitize(result.ReadErrors[0].ToString(), DetailChars);
            }

            if (result.ValidationErrors != null && result.ValidationErrors.Count > 0)
            {
                return DisplayNames.Sanitize(result.ValidationErrors[0].ToString(), DetailChars);
            }

            return null;
        }

        /// <summary>가져온 던전을 지운다(확인은 호출한 쪽이 이미 받았다). 가져오기가 진행 중이면 거부한다.</summary>
        public bool Delete(string key, Action<string> report, Action onChanged)
        {
            if (_jobs.Busy)
            {
                report(BusyText);
                return false;
            }

            bool deleted = StorageKey.IsValid(key) && _storage.Delete(StorageKind.Imported, key);
            _catalog.Refresh(_storage);
            report(deleted ? DeletedText : DamagedText);
            onChanged();
            return deleted;
        }

        /// <summary>
        /// 가져온 던전을 탐험하러 간다. 목록에 없거나 읽을 수 없으면(디스크 파일이 바뀜) 가지 않고 목록을 새로 읽는다.
        /// </summary>
        public bool Explore(string key, Action<string> report, Action onChanged)
        {
            if (_jobs.Busy)
            {
                report(BusyText);
                return false;
            }

            _catalog.Refresh(_storage);
            bool known = false;
            foreach (ImportedEntry entry in _catalog.Entries)
            {
                if (entry.Key == key)
                {
                    known = true;
                }
            }

            if (!known || !_flow.Explore(key))
            {
                report(DamagedText);
                onChanged();
                return false;
            }

            return true;
        }
    }
}
