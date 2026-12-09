using System;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;

namespace DBV.Core.Dungeon.Share
{
    /// <summary>
    /// 가져오기 게이트 (docs/specs/_archive/m6-share.md §4.4). 입력은 전혀 신뢰하지 않는다. 순서대로 검사하고 첫 실패에서 저장소를 건드리지 않고 돌아온다.
    /// 자원(Ledger)은 쓰지도 주지도 않는다. 어떤 입력에도 예외를 밖으로 내지 않는다.
    /// </summary>
    public static class ShareImporter
    {
        public static ImportResult Import(string text, IDungeonStorage storage, IClock clock)
        {
            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            if (clock == null)
            {
                throw new ArgumentNullException("clock");
            }

            var result = new ImportResult();
            try
            {
                Run(text, storage, clock, result);
            }
            catch (Exception)
            {
                // 방어선: 규칙상 오면 안 되는 경로. 예외 대신 보수적으로 거부한다.
                result.Error = ShareError.BadEnvelope;
                result.Key = null;
            }

            return result;
        }

        private static void Run(string text, IDungeonStorage storage, IClock clock, ImportResult result)
        {
            // 1 크기(다듬기 전에 본다: 공백으로 부풀린 입력도 같은 한도) 와 형식
            if (text != null && text.Length > ShareLimits.MaxShareCodeChars)
            {
                result.Error = ShareError.TooLarge;
                return;
            }

            string trimmed = text == null ? string.Empty : text.Trim();
            string envelopeJson;
            if (trimmed.StartsWith(ShareLimits.CodePrefix, StringComparison.Ordinal))
            {
                if (trimmed.Length > ShareLimits.MaxShareCodeChars)
                {
                    result.Error = ShareError.TooLarge;
                    return;
                }

                // 2 코드 디코딩
                ShareError decoded = ShareCodec.TryDecode(trimmed, out envelopeJson);
                if (decoded != ShareError.None)
                {
                    result.Error = decoded;
                    return;
                }
            }
            else if (trimmed.StartsWith("{", StringComparison.Ordinal))
            {
                envelopeJson = trimmed;
            }
            else
            {
                result.Error = ShareError.UnknownFormat;
                return;
            }

            // 3 봉투 읽기
            string dungeonJson;
            string proofJson;
            ShareError split = ShareEnvelope.TrySplit(envelopeJson, out dungeonJson, out proofJson, out result.ReadErrors);
            if (split != ShareError.None)
            {
                result.Error = split;
                return;
            }

            // 4 던전 읽기 + 구조 검증(기존 규칙 그대로)
            DungeonLoadResult loaded = DungeonLoader.Load(dungeonJson);
            if (!loaded.Success)
            {
                result.ReadErrors = loaded.ReadErrors;
                result.ValidationErrors = loaded.ValidationErrors;
                result.Error = ShareError.InvalidDungeon;
                return;
            }

            ClearProof proof;
            ProofReadError proofError;
            if (!ClearProofJson.TryRead(proofJson, out proof, out proofError))
            {
                // 모양이 깨진 증명은 봉투 오류, 이동 기록 자체가 틀린 것은 클리어 실패.
                result.Error = proofError == ProofReadError.TooLarge ? ShareError.TooLarge
                    : proofError == ProofReadError.InvalidMoves ? ShareError.NotCleared
                    : ShareError.BadEnvelope;
                return;
            }

            // 5 솔버, 6 증명 재생
            ShareError verdict = ShareVerify.Check(loaded.Data, proof, clock, result);
            if (verdict != ShareError.None)
            {
                result.Error = verdict;
                return;
            }

            // 7 키 (던전 id는 신뢰하지 않으므로 쓰지 않는다), 8 쓰기
            string hash = ShareEnvelope.ContentHash(loaded.Data);
            string key = ShareEnvelope.ImportedKey(hash);
            if (!storage.TryWrite(StorageKind.Imported, key, DungeonWriter.Write(loaded.Data), ClearProofJson.Write(proof)))
            {
                result.Error = ShareError.StorageFailed;
                return;
            }

            result.ContentHash = hash;
            result.Key = key;
        }
    }
}
