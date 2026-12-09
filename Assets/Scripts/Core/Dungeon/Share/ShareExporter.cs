using System;
using DBV.Core.Common;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Share
{
    /// <summary>
    /// 내보내기 게이트 (docs/specs/_archive/m6-share.md §4.3). 저장소(Saved)는 읽기만 하고, 읽은 내용을 저장 때와 같은 기존 규칙으로 다시 검증한다
    /// (파일이 바뀌었을 수 있다). 첫 실패에서 돌아온다. 휴면 여부는 보지 않는다.
    /// </summary>
    public static class ShareExporter
    {
        public static ExportResult Export(IDungeonStorage storage, string key, IClock clock)
        {
            if (storage == null)
            {
                throw new ArgumentNullException("storage");
            }

            if (clock == null)
            {
                throw new ArgumentNullException("clock");
            }

            var result = new ExportResult();
            if (!StorageKey.IsValid(key))
            {
                result.Error = ShareError.InvalidId;
                return result;
            }

            string dungeonJson;
            string proofJson;
            if (!storage.TryRead(StorageKind.Saved, key, out dungeonJson, out proofJson))
            {
                result.Error = ShareError.NotFound;
                return result;
            }

            DungeonLoadResult loaded = DungeonLoader.Load(dungeonJson);
            if (!loaded.Success)
            {
                result.Error = ShareError.InvalidDungeon;
                return result;
            }

            ClearProof proof;
            ProofReadError proofError;
            if (proofJson == null || !ClearProofJson.TryRead(proofJson, out proof, out proofError))
            {
                result.Error = ShareError.NotCleared;
                return result;
            }

            ShareError verdict = ShareVerify.Check(loaded.Data, proof, clock, null);
            if (verdict != ShareError.None)
            {
                result.Error = verdict;
                return result;
            }

            string envelope = ShareEnvelope.Build(loaded.Data, proof);
            string code = ShareCodec.Encode(envelope);
            if (code.Length > ShareLimits.MaxShareCodeChars || System.Text.Encoding.UTF8.GetByteCount(envelope) > ShareLimits.MaxShareBytes)
            {
                result.Error = ShareError.TooLarge;
                return result;
            }

            result.EnvelopeJson = envelope;
            result.Code = code;
            result.ContentHash = ShareEnvelope.ContentHash(loaded.Data);
            return result;
        }
    }

    /// <summary>내보내기와 가져오기가 같이 쓰는 검사: 솔버(Unsolvable 거부, Unknown은 증명이 통과하면 허용) 후 증명 재생.</summary>
    internal static class ShareVerify
    {
        public static ShareError Check(DungeonData dungeon, ClearProof proof, IClock clock, ImportResult sink)
        {
            SolveResult solved = DungeonSolver.Solve(dungeon, new SolverOptions(), clock);
            if (solved.Status == SolveStatus.Unsolvable)
            {
                return ShareError.NotSolvable;
            }

            ProofResult verified = ClearProofVerifier.Verify(dungeon, proof);
            if (sink != null)
            {
                sink.Proof = verified;
            }

            return verified.Valid ? ShareError.None : ShareError.NotCleared;
        }
    }
}
