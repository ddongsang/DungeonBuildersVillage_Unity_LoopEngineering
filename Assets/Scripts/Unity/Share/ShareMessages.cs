using DBV.Core.Dungeon.Share;

namespace DBV.Unity
{
    /// <summary>ShareError를 화면 문구로 바꾸는 표 (docs/specs/_archive/m6-2-share-ui.md §4.7). 영문 [임시]. 모든 값에 문구가 있어야 한다(시험이 지킨다).</summary>
    public static class ShareMessages
    {
        public static string Describe(ShareError error)
        {
            switch (error)
            {
                case ShareError.None:
                    return string.Empty;
                case ShareError.TooLarge:
                    return "Too large to import";
                case ShareError.UnknownFormat:
                    return "Not a dungeon share code or file";
                case ShareError.BadEncoding:
                    return "Share code is damaged or incomplete";
                case ShareError.BadEnvelope:
                    return "Share data is malformed";
                case ShareError.InvalidDungeon:
                    return "Dungeon data is invalid";
                case ShareError.NotSolvable:
                    return "This dungeon cannot be cleared";
                case ShareError.NotCleared:
                    return "The clear record does not clear this dungeon";
                case ShareError.InvalidId:
                case ShareError.NotFound:
                    return "No saved dungeon to share. Save it first.";
                case ShareError.StorageFailed:
                    return "Could not write the file";
                default:
                    return "Share failed";
            }
        }
    }
}
