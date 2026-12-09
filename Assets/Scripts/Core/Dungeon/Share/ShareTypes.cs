using System.Collections.Generic;
using DBV.Core.Dungeon.Edit;

namespace DBV.Core.Dungeon.Share
{
    public enum ShareError
    {
        None = 0,
        TooLarge,
        UnknownFormat,
        BadEncoding,
        BadEnvelope,
        InvalidDungeon,
        NotSolvable,
        NotCleared,
        InvalidId,
        NotFound,
        StorageFailed
    }

    public sealed class ExportResult
    {
        public ShareError Error;

        /// <summary>봉투 JSON(파일로 내보낼 때).</summary>
        public string EnvelopeJson;

        /// <summary>공유 코드(DBV1:...).</summary>
        public string Code;

        /// <summary>던전 내용 해시 전체 64자(docs/specs/_archive/m6-share.md §4.7).</summary>
        public string ContentHash;

        public bool Ok
        {
            get { return Error == ShareError.None; }
        }
    }

    public sealed class ImportResult
    {
        public ShareError Error;

        /// <summary>Imported 저장소의 키(i + 해시 앞 12자). 성공일 때만 있다.</summary>
        public string Key;

        public string ContentHash;
        public ProofResult Proof;
        public List<ReadError> ReadErrors = new List<ReadError>();
        public List<ValidationError> ValidationErrors = new List<ValidationError>();

        public bool Ok
        {
            get { return Error == ShareError.None; }
        }
    }
}
