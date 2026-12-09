using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using DBV.Core.Dungeon.Edit;

namespace DBV.Core.Dungeon.Share
{
    /// <summary>봉투 만들기와 읽기, 내용 해시(docs/specs/_archive/m6-share.md §4.1, §4.7).</summary>
    public static class ShareEnvelope
    {
        /// <summary>{ schemaVersion, dungeon, proof } JSON. 던전과 증명은 정규화된 쓰기 결과를 쓴다.</summary>
        public static string Build(DungeonData dungeon, ClearProof proof)
        {
            return "{\n  \"schemaVersion\": " + ShareLimits.SchemaVersion + ",\n  \"dungeon\": " + DungeonWriter.Write(dungeon) +
                   ",\n  \"proof\": " + ClearProofJson.Write(proof) + "\n}";
        }

        /// <summary>던전 내용 해시: 정규화한 던전 JSON의 UTF-8 SHA-256, 소문자 16진 64자. 증명은 넣지 않는다.</summary>
        public static string ContentHash(DungeonData dungeon)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(DungeonWriter.Write(dungeon));
            byte[] hash;
            using (var sha = SHA256.Create())
            {
                hash = sha.ComputeHash(bytes);
            }

            var sb = new StringBuilder(64);
            foreach (byte b in hash)
            {
                sb.Append(b.ToString("x2"));
            }

            return sb.ToString();
        }

        public static string ImportedKey(string contentHash)
        {
            return ShareLimits.ImportedKeyPrefix + contentHash.Substring(0, ShareLimits.ImportedKeyHashChars);
        }

        /// <summary>
        /// 봉투를 던전 JSON과 증명 JSON 문자열로 쪼갠다. 안쪽 읽기는 기존 DungeonReader/ClearProofJson이 맡는다(규칙 복제 없음).
        /// 실패하면 TooLarge 또는 BadEnvelope.
        /// </summary>
        public static ShareError TrySplit(string envelopeJson, out string dungeonJson, out string proofJson, out List<ReadError> errors)
        {
            dungeonJson = null;
            proofJson = null;
            errors = new List<ReadError>();
            if (envelopeJson == null)
            {
                return ShareError.BadEnvelope;
            }

            if (Encoding.UTF8.GetByteCount(envelopeJson) > ShareLimits.MaxShareBytes)
            {
                return ShareError.TooLarge;
            }

            return DungeonReader.TryReadEnvelope(envelopeJson, ShareLimits.MaxShareBytes, ShareLimits.SchemaVersion, out dungeonJson, out proofJson, out errors)
                ? ShareError.None
                : ShareError.BadEnvelope;
        }
    }
}
