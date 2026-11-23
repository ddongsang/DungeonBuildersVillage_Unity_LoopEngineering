using System.Collections.Generic;

namespace DBV.Core.Dungeon.Edit
{
    public enum DraftError
    {
        None = 0,
        InvalidId,
        StorageFailed,
        NotFound,
        Unreadable,
        InvalidDungeon
    }

    public enum ProofState
    {
        /// <summary>증명 파일이 없다.</summary>
        Missing,

        /// <summary>파일은 있지만 읽을 수 없거나 재생해도 클리어가 아니다.</summary>
        Invalid,

        Valid
    }

    public sealed class DraftLoadResult
    {
        public DraftError Error;
        public DungeonEditor Editor;
    }

    public sealed class OpenSavedResult
    {
        public DraftError Error;
        public DungeonEditor Editor;
        public ClearProof Proof;
        public ProofState ProofState;
    }

    /// <summary>초안 저장/불러오기(비용 없음, 게이트 없음)와 저장본 열기 (docs/specs/_archive/m5-editor.md §4.4).</summary>
    public static class DungeonDrafts
    {
        public static DraftError Save(DungeonData data, IDungeonStorage storage)
        {
            if (data == null || !StorageKey.IsValid(data.Id))
            {
                return DraftError.InvalidId;
            }

            return storage.TryWrite(StorageKind.Draft, data.Id, DungeonWriter.Write(data), null)
                ? DraftError.None
                : DraftError.StorageFailed;
        }

        /// <summary>DungeonReader만 쓴다(Validator 없음). 미완성 스위치 같은 초안도 읽힌다.</summary>
        public static DraftLoadResult Load(IDungeonStorage storage, string key)
        {
            var result = new DraftLoadResult();
            string json;
            string proofJson;
            if (!StorageKey.IsValid(key) || !storage.TryRead(StorageKind.Draft, key, out json, out proofJson))
            {
                result.Error = DraftError.NotFound;
                return result;
            }

            DungeonData data;
            List<ReadError> errors;
            if (!DungeonReader.TryRead(json, out data, out errors))
            {
                result.Error = DraftError.Unreadable;
                return result;
            }

            EditorOpenResult opened = DungeonEditor.FromData(data);
            if (opened.Editor == null)
            {
                result.Error = DraftError.InvalidDungeon;
                return result;
            }

            result.Editor = opened.Editor;
            return result;
        }

        /// <summary>저장본(구조 검증까지 통과해야 한다)을 편집기로 열고, 증명을 재생해 상태를 돌려준다.</summary>
        public static OpenSavedResult OpenSaved(IDungeonStorage storage, string key)
        {
            var result = new OpenSavedResult();
            string json;
            string proofJson;
            if (!StorageKey.IsValid(key) || !storage.TryRead(StorageKind.Saved, key, out json, out proofJson))
            {
                result.Error = DraftError.NotFound;
                return result;
            }

            DungeonLoadResult loaded = DungeonLoader.Load(json);
            if (!loaded.Success)
            {
                result.Error = DraftError.Unreadable;
                return result;
            }

            EditorOpenResult opened = DungeonEditor.FromData(loaded.Data);
            if (opened.Editor == null)
            {
                result.Error = DraftError.InvalidDungeon;
                return result;
            }

            result.Editor = opened.Editor;
            if (proofJson == null)
            {
                result.ProofState = ProofState.Missing;
                return result;
            }

            ClearProof proof;
            ProofReadError readError;
            if (!ClearProofJson.TryRead(proofJson, out proof, out readError))
            {
                result.ProofState = ProofState.Invalid;
                return result;
            }

            result.Proof = proof;
            result.ProofState = ClearProofVerifier.Verify(loaded.Data, proof).Valid ? ProofState.Valid : ProofState.Invalid;
            return result;
        }
    }
}
