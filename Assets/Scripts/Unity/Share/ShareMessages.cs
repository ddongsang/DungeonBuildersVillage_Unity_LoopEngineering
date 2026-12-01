using DBV.Core.Dungeon.Share;

namespace DBV.Unity
{
    /// <summary>ShareError를 화면 문구로 바꾸는 표 (docs/specs/_archive/m6-2-share-ui.md §4.7). 문구는 UiText 키이고 현재 UI 언어를 따른다. 모든 값에 문구가 있어야 한다(시험이 지킨다).</summary>
    public static class ShareMessages
    {
        public static string Describe(ShareError error)
        {
            switch (error)
            {
                case ShareError.None:
                    return string.Empty;
                case ShareError.TooLarge:
                    return UiText.Get("share.error.too_large");
                case ShareError.UnknownFormat:
                    return UiText.Get("share.error.unknown_format");
                case ShareError.BadEncoding:
                    return UiText.Get("share.error.bad_encoding");
                case ShareError.BadEnvelope:
                    return UiText.Get("share.error.bad_envelope");
                case ShareError.InvalidDungeon:
                    return UiText.Get("share.error.invalid_dungeon");
                case ShareError.NotSolvable:
                    return UiText.Get("share.error.not_solvable");
                case ShareError.NotCleared:
                    return UiText.Get("share.error.not_cleared");
                case ShareError.InvalidId:
                case ShareError.NotFound:
                    return UiText.Get("share.error.no_saved");
                case ShareError.StorageFailed:
                    return UiText.Get("share.error.storage_failed");
                default:
                    return UiText.Get("share.error.failed");
            }
        }
    }
}
