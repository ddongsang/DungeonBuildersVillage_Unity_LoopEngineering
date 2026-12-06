using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 3D 마을 (docs/specs/_archive/village-terrain.md §4.1). 배경 프리팹(없으면 VillageBackdrop이 데이터로)과 게임 건물을 만들고 이름표를 붙인다. 규칙과 상태는 없다.
    /// 오브젝트는 parent 아래 "VillageWorld"에 모이므로 parent를 없애면 같이 없어진다.
    /// </summary>
    public sealed class VillageView
    {
        // 원근 카메라 (§4.4) [임시]
        public const float FieldOfView = 36f;
        public const float PitchDegrees = 30f;
        private const float Distance = 54f;
        private const float ReferenceAspect = 1.6f;   // 이보다 좁으면 거리를 늘린다.
        private static readonly Vector3 Focus = new Vector3(0f, 1f, 14f);

        private const float LabelHeight = 5f;         // [임시]
        private const float LabelScale = 3f;          // [임시] 카메라가 멀어 글자를 키운다.

        private readonly Transform _root;
        private readonly Dictionary<string, TextMesh> _labels = new Dictionary<string, TextMesh>();

        /// <summary>만든 오브젝트의 수(이름표, 조명 제외). 배경 프리팹은 하나로 센다.</summary>
        public int ObjectCount { get; private set; }

        public VillageView(Transform parent)
        {
            _root = new GameObject("VillageWorld").transform;
            _root.SetParent(parent, false);

            if (ArtManifest.HasPrefab(ArtManifest.VillageBackdropId))
            {
                ArtManifest.Create(ArtManifest.VillageBackdropId, ArtManifest.VillageBackdropId, _root, Vector3.zero);
                ObjectCount++;
            }
            else
            {
                ObjectCount += VillageBackdrop.Build(_root, (id, name, group, basePos) => ArtManifest.Create(id, name, group, basePos));
            }

            foreach (VillagePlacement p in VillageLayout.Game)
            {
                VillageBackdrop.Place(ArtManifest.Create(p.ArtId, p.ArtId, _root, p.World), p);
                ObjectCount++;
                string key = LabelKey(p.ArtId);
                if (key != null)
                {
                    GameObject label = WorldLabels.Make(_root, UiText.Get(key), false, p.World, LabelHeight);
                    label.transform.rotation = Quaternion.Euler(PitchDegrees, 0f, 0f);
                    label.transform.localScale = Vector3.one * LabelScale;
                    _labels[p.ArtId] = label.GetComponent<TextMesh>();
                }
            }
        }

        private static string LabelKey(string artId)
        {
            switch (artId)
            {
                case ArtManifest.VillageLumberYard: return "village.building.lumber_yard";
                case ArtManifest.VillageQuarry: return "village.building.quarry";
                default: return null;
            }
        }

        /// <summary>건물 이름표의 지금 문구. 이름표가 없는 ID는 null.</summary>
        public string LabelText(string artId)
        {
            TextMesh label;
            return _labels.TryGetValue(artId, out label) ? label.text : null;
        }

        public void ApplyLanguage()
        {
            Font font = UiFonts.Get();
            foreach (KeyValuePair<string, TextMesh> pair in _labels)
            {
                pair.Value.font = font;
                pair.Value.text = UiText.Get(LabelKey(pair.Key));
                pair.Value.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }

        /// <summary>방향광의 그림자를 켠다. 씬에 조명이 하나도 없으면(코드로만 띄운 경우) 방향광을 만든다. 씬 파일은 고치지 않는다.</summary>
        public void EnsureLight()
        {
            Light light = Object.FindFirstObjectByType<Light>();
            if (light == null)
            {
                var go = new GameObject("VillageLight");
                go.transform.SetParent(_root, false);
                go.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                light = go.AddComponent<Light>();
                light.type = LightType.Directional;
            }

            if (light.type == LightType.Directional)
            {
                light.shadows = LightShadows.Soft;
            }
        }

        /// <summary>마을의 고정 원근 카메라를 적용한다. 화면이 좁으면 뒤로 물러난다.</summary>
        public static void ApplyCamera(Camera camera, float aspect)
        {
            if (aspect <= 0f)
            {
                aspect = 16f / 9f;
            }

            float distance = Distance * Mathf.Max(1f, ReferenceAspect / aspect);
            Quaternion rotation = Quaternion.Euler(PitchDegrees, 0f, 0f);
            camera.orthographic = false;
            camera.fieldOfView = FieldOfView;
            camera.transform.SetPositionAndRotation(Focus - rotation * Vector3.forward * distance, rotation);
            camera.farClipPlane = Mathf.Max(camera.farClipPlane, distance * 4f);
        }
    }
}
