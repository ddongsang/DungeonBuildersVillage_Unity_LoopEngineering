using System;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Share;

namespace DBV.Unity
{
    /// <summary>
    /// 에디터의 내보내기 동작 (docs/specs/_archive/m6-2-share-ui.md §4.3, §4.5). 솔버와 증명 재생은 ShareExporter가 워커에서 하고,
    /// 클립보드와 파일 쓰기는 완료 콜백(메인 스레드)에서 한다. 저장소와 원장은 바꾸지 않는다.
    /// </summary>
    public sealed class ShareExportActions
    {
        // 문구는 현재 UI 언어를 따른다(UiText). 시험은 같은 언어로 비교한다.
        public static string NoSavedText { get { return UiText.Get("share.error.no_saved"); } }
        public static string BusyText { get { return UiText.Get("share.busy"); } }
        public static string WorkingText { get { return UiText.Get("share.exporting"); } }
        public static string UnsavedSuffix { get { return UiText.Get("share.unsaved"); } }

        private readonly IDungeonStorage _storage;
        private readonly IClock _clock;
        private readonly IClipboard _clipboard;
        private readonly IShareFiles _files;
        private readonly ShareJobs _jobs;

        public ShareExportActions(IDungeonStorage storage, IClock clock, IClipboard clipboard, IShareFiles files, ShareJobs jobs)
        {
            _storage = storage;
            _clock = clock;
            _clipboard = clipboard;
            _files = files;
            _jobs = jobs;
        }

        /// <summary>저장된 던전을 공유 코드로 클립보드에 복사한다. 시작하지 못하면 false(이유는 report로 나간다).</summary>
        public bool CopyCode(string savedKey, bool unsavedEdits, Action<string> report)
        {
            return Start(savedKey, unsavedEdits, false, report);
        }

        /// <summary>저장된 던전을 봉투 JSON 파일로 내보낸다.</summary>
        public bool ExportFile(string savedKey, bool unsavedEdits, Action<string> report)
        {
            return Start(savedKey, unsavedEdits, true, report);
        }

        private bool Start(string savedKey, bool unsavedEdits, bool toFile, Action<string> report)
        {
            if (savedKey == null)
            {
                report(NoSavedText);
                return false;
            }

            IDungeonStorage storage = _storage;
            IClock clock = _clock;
            bool started = _jobs.TryStart(
                () => ShareExporter.Export(storage, savedKey, clock),
                () => new ExportResult { Error = ShareError.StorageFailed },
                result => Finish(result, savedKey, unsavedEdits, toFile, report));
            if (!started)
            {
                report(BusyText);
                return false;
            }

            // 즉시 실행기에서는 이미 끝난 뒤이므로, 완료 문구를 덮어쓰지 않게 진행 중일 때만 보인다.
            if (_jobs.Busy)
            {
                report(WorkingText);
            }

            return true;
        }

        private void Finish(ExportResult result, string savedKey, bool unsavedEdits, bool toFile, Action<string> report)
        {
            string text;
            if (!result.Ok)
            {
                text = ShareMessages.Describe(result.Error);
            }
            else if (toFile)
            {
                string name = savedKey + "_" + result.ContentHash.Substring(0, 8) + ".json";
                string path;
                text = _files.TryWriteExport(name, result.EnvelopeJson, out path)
                    ? UiText.Format("share.exported", path)
                    : ShareMessages.Describe(ShareError.StorageFailed);
            }
            else
            {
                _clipboard.SetText(result.Code);
                text = UiText.Format("share.code_copied", result.Code.Length);
            }

            if (result.Ok && unsavedEdits)
            {
                text += UnsavedSuffix;
            }

            report(text);
        }
    }
}
