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

        /// <summary>미리보기 디더 재질의 진하기(_Fade) [임시]. 메뉴 DBV/Art/Build Preview Materials가 재질에 넣는다(docs/specs/_archive/preview-dither.md §7).</summary>
        public const float PreviewFade = 0.6f;

        /// <summary>미리보기 디더 재질의 셰이더 이름(Assets/Art/Shaders/SG_DitherFade.shadergraph).</summary>
        public const string PreviewShaderName = "Shader Graphs/SG_DitherFade";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        /// <summary>미리보기 디더 재질(아틀라스마다 하나, 텍스처 없는 것 하나). docs/specs/_archive/preview-dither.md §4.4.</summary>
        [SerializeField] private List<Material> _previewMaterials = new List<Material>();

        public IReadOnlyList<Entry> Entries
        {
            get { return _entries; }
        }

        public IReadOnlyList<Material> PreviewMaterials
        {
            get { return _previewMaterials; }
        }

        /// <summary>
        /// 원래 재질의 _BaseMap과 같은 텍스처를 쓰는 미리보기 재질을 찾는다. baseMap이 null이면 텍스처 없는 미리보기 재질.
        /// </summary>
        public bool TryGetPreviewMaterial(Texture baseMap, out Material material)
        {
            foreach (Material m in _previewMaterials)
            {
                if (m == null || !m.HasProperty(BaseMapId))
                {
                    continue;
                }

                Texture t = m.GetTexture(BaseMapId);
                if (baseMap == null ? t == null : t == baseMap)
                {
                    material = m;
                    return true;
                }
            }

            material = null;
            return false;
        }

        /// <summary>미리보기 재질 목록을 통째로 바꾼다(Editor 메뉴와 시험이 쓴다).</summary>
        public void SetPreviewMaterials(IEnumerable<Material> materials)
        {
            _previewMaterials = new List<Material>(materials);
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

        /// <summary>캐릭터 동작 클립(docs/specs/_archive/combat-and-look.md §4.5). ID는 ArtManifest의 anim.*.</summary>
        [Serializable]
        public sealed class ClipEntry
        {
            public string Id;
            public AnimationClip Clip;
        }

        [SerializeField] private List<ClipEntry> _clips = new List<ClipEntry>();

        public IReadOnlyList<ClipEntry> Clips
        {
            get { return _clips; }
        }

        /// <summary>클립이 들어 있는 항목만 돌려준다.</summary>
        public bool TryGetClip(string id, out AnimationClip clip)
        {
            foreach (ClipEntry e in _clips)
            {
                if (e != null && e.Id == id && e.Clip != null)
                {
                    clip = e.Clip;
                    return true;
                }
            }

            clip = null;
            return false;
        }

        /// <summary>UI 스프라이트(docs/specs/_archive/combat-and-look.md §4.6). ID는 ArtManifest의 ui.*.</summary>
        [Serializable]
        public sealed class SpriteEntry
        {
            public string Id;
            public Sprite Sprite;
        }

        [SerializeField] private List<SpriteEntry> _sprites = new List<SpriteEntry>();

        public bool TryGetSprite(string id, out Sprite sprite)
        {
            foreach (SpriteEntry e in _sprites)
            {
                if (e != null && e.Id == id && e.Sprite != null)
                {
                    sprite = e.Sprite;
                    return true;
                }
            }

            sprite = null;
            return false;
        }

        public void SetSprites(IEnumerable<SpriteEntry> sprites)
        {
            _sprites = new List<SpriteEntry>(sprites);
        }

        /// <summary>클립 목록을 통째로 바꾼다(Editor 빌더와 시험이 쓴다).</summary>
        public void SetClips(IEnumerable<ClipEntry> clips)
        {
            _clips = new List<ClipEntry>(clips);
        }
    }
}
