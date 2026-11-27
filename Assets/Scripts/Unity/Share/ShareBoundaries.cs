using System.Collections.Generic;
using DBV.Core.Dungeon.Share;

namespace DBV.Unity
{
    /// <summary>
    /// 클립보드 경계 (docs/specs/_archive/m6-2-share-ui.md §4.1). 메인 스레드에서만 부른다. 실구현은 SystemClipboard.
    /// </summary>
    public interface IClipboard
    {
        string GetText();

        void SetText(string text);
    }

    /// <summary>받은 편지함 파일 한 개의 정보. 이름은 신뢰하지 않는 문자열이므로 화면에 쓸 때는 DisplayNames.Sanitize를 거친다.</summary>
    public readonly struct ShareFileInfo
    {
        public readonly string Name;
        public readonly long SizeBytes;

        public ShareFileInfo(string name, long sizeBytes)
        {
            Name = name;
            SizeBytes = sizeBytes;
        }
    }

    /// <summary>
    /// 공유 파일 경계 (고정 폴더 share/export, share/inbox). 구현은 예외 대신 false/오류 코드를 돌려준다.
    /// </summary>
    public interface IShareFiles
    {
        string ExportDirectory { get; }

        string InboxDirectory { get; }

        bool TryWriteExport(string fileName, string text, out string fullPath);

        IReadOnlyList<ShareFileInfo> ListInbox();

        bool TryReadInbox(string fileName, out string text, out ShareError error);
    }
}
