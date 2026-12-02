using System;
using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// ArtManifest ID → 프리팹 목록 (docs/specs/_archive/m6-3-ui-art.md §4.4). 에셋은 Assets/Art/Resources/ArtCatalog.asset이고
    /// Editor 메뉴 DBV/Art/Build Catalog가 만든다. 에셋이 없거나 항목의 프리팹이 비어 있으면 ArtManifest가 플레이스홀더를 쓴다.
    /// </summary>
    public sealed class ArtCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            /// <summary>ArtManifest의 ID(예: "tile.floor").</summary>
            public string Id;

            public GameObject Prefab;

            /// <summary>프리팹 루트에 줄 스케일(모델 크기를 칸 크기에 맞추는 값 [임시]).</summary>
            public Vector3 Scale = Vector3.one;

            /// <summary>칸 바닥 기준 위치에 더하는 오프셋.</summary>
            public Vector3 Offset = Vector3.zero;

            /// <summary>Y축 회전(도).</summary>
            public float YawDegrees;

            /// <summary>true면 모델의 원점이 바닥에 있다(발 밑). false면 원점이 가운데라서 플레이스홀더처럼 높이의 절반만큼 올린다.</summary>
            public bool PivotAtBase = true;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries
        {
            get { return _entries; }
        }

        /// <summary>프리팹이 들어 있는 항목만 돌려준다. 프리팹이 비어 있으면 false(플레이스홀더로 돌아가게).</summary>
        public bool TryGet(string id, out Entry entry)
        {
            foreach (Entry e in _entries)
            {
                if (e != null && e.Id == id && e.Prefab != null)
                {
                    entry = e;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        /// <summary>항목 목록을 통째로 바꾼다(Editor 빌더와 시험이 쓴다).</summary>
        public void SetEntries(IEnumerable<Entry> entries)
        {
            _entries = new List<Entry>(entries);
        }
    }
}
