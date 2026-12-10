using System.Collections.Generic;
using DBV.Core.Village;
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
        private const float LevelLabelHeight = 3.6f;  // [임시] 이름표 바로 아래
        private const float LevelLabelScale = 2.2f;   // [임시]

        // 미수령 아이콘 (docs/specs/village-feedback.md §4.2) [임시]
        private const float PendingIconHeight = 7.6f;
        private const float PendingLabelHeight = 6.4f;
        private const float PendingLabelScale = 2.2f;
        private const float BobAmplitude = 0.3f;
        private const float BobHertz = 2f;

        private readonly Transform _root;
        private readonly Dictionary<BuildingType, GameObject> _pendingIcons = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, TextMesh> _pendingLabels = new Dictionary<BuildingType, TextMesh>();
        private readonly Dictionary<BuildingType, float> _pendingBaseY = new Dictionary<BuildingType, float>();
        private readonly Dictionary<BuildingType, long> _pendingAmounts = new Dictionary<BuildingType, long>();
        private readonly Dictionary<string, TextMesh> _labels = new Dictionary<string, TextMesh>();
        private readonly Dictionary<BuildingType, GameObject> _buildings = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, GameObject> _plots = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, TextMesh> _levelLabels = new Dictionary<BuildingType, TextMesh>();
        private readonly Dictionary<BuildingType, int> _levels = new Dictionary<BuildingType, int>();

        /// <summary>만든 오브젝트의 수(이름표, 조명, 미건설 빈 터 제외). 배경 프리팹은 하나로 센다.</summary>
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
                GameObject made = ArtManifest.Create(p.ArtId, p.ArtId, _root, p.World);
                VillageBackdrop.Place(made, p);
                ObjectCount++;
                BuildingType type;
                if (TryBuilding(p.ArtId, out type))
                {
                    AddBuildingSlot(type, made, p);
                }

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

        /// <summary>
        /// 게임 건물 자리마다 미건설 빈 터와 레벨 표시를 만든다(docs/specs/_archive/village-economy.md §4.5). 빈 터는 SetLevel 전까지 꺼져 있다.
        /// </summary>
        private void AddBuildingSlot(BuildingType type, GameObject building, VillagePlacement p)
        {
            _buildings[type] = building;
            GameObject plot = ArtManifest.Create(ArtManifest.VillagePlot, ArtManifest.VillagePlot + " " + p.ArtId, _root, p.World);
            VillageBackdrop.Place(plot, p);
            plot.SetActive(false);
            _plots[type] = plot;

            GameObject label = WorldLabels.Make(_root, string.Empty, false, p.World, LevelLabelHeight);
            label.name = "level " + p.ArtId;
            label.transform.rotation = Quaternion.Euler(PitchDegrees, 0f, 0f);
            label.transform.localScale = Vector3.one * LevelLabelScale;
            _levelLabels[type] = label.GetComponent<TextMesh>();
            _levels[type] = -1;

            string iconId = type == BuildingType.LumberYard ? ArtManifest.VillagePendingWood : ArtManifest.VillagePendingStone;
            GameObject icon = ArtManifest.Create(iconId, iconId + " " + p.ArtId, _root, p.World + new Vector3(0f, PendingIconHeight, 0f));
            icon.SetActive(false);
            _pendingIcons[type] = icon;
            _pendingBaseY[type] = icon.transform.localPosition.y;
            _pendingAmounts[type] = 0;

            GameObject amount = WorldLabels.Make(_root, string.Empty, false, p.World, PendingLabelHeight);
            amount.name = "pending " + p.ArtId;
            amount.transform.rotation = Quaternion.Euler(PitchDegrees, 0f, 0f);
            amount.transform.localScale = Vector3.one * PendingLabelScale;
            amount.SetActive(false);
            _pendingLabels[type] = amount.GetComponent<TextMesh>();
        }

        /// <summary>건물 위 미수령 아이콘의 양을 정한다. 양이 1 이상이고 건물이 지어졌을 때(레벨 1 이상)만 보인다. 게임 건물이 아니면 아무 일도 없다.</summary>
        public void SetPending(BuildingType type, long amount)
        {
            long shown;
            if (!_pendingAmounts.TryGetValue(type, out shown))
            {
                return;
            }

            if (shown != amount)
            {
                _pendingAmounts[type] = amount;
                _pendingLabels[type].text = UiText.Format("village.pending.icon", amount);
            }

            UpdatePendingVisible(type);
        }

        private void UpdatePendingVisible(BuildingType type)
        {
            int level;
            bool show = _pendingAmounts[type] > 0 && _levels.TryGetValue(type, out level) && level > 0;
            if (_pendingIcons[type].activeSelf != show)
            {
                _pendingIcons[type].SetActive(show);
                _pendingLabels[type].gameObject.SetActive(show);
            }
        }

        /// <summary>아이콘 흔들림. 매 프레임 부른다(할당 없음).</summary>
        public void Tick(float time)
        {
            float bob = Mathf.Sin(time * BobHertz * Mathf.PI * 2f) * BobAmplitude;
            foreach (KeyValuePair<BuildingType, GameObject> pair in _pendingIcons)
            {
                if (pair.Value.activeSelf)
                {
                    Vector3 pos = pair.Value.transform.localPosition;
                    pos.y = _pendingBaseY[pair.Key] + bob;
                    pair.Value.transform.localPosition = pos;
                }
            }
        }

        public bool PendingIconShown(BuildingType type)
        {
            GameObject icon;
            return _pendingIcons.TryGetValue(type, out icon) && icon.activeSelf;
        }

        public string PendingIconText(BuildingType type)
        {
            TextMesh label;
            return _pendingLabels.TryGetValue(type, out label) ? label.text : null;
        }

        private static bool TryBuilding(string artId, out BuildingType type)
        {
            switch (artId)
            {
                case ArtManifest.VillageLumberYard:
                    type = BuildingType.LumberYard;
                    return true;
                case ArtManifest.VillageQuarry:
                    type = BuildingType.Quarry;
                    return true;
                default:
                    type = BuildingType.LumberYard;
                    return false;
            }
        }

        /// <summary>건물 레벨을 화면에 반영한다. 레벨 0이면 모델 대신 빈 터를 보이고, 레벨 표시를 바꾼다. 같은 값이면 아무것도 하지 않는다.</summary>
        public void SetLevel(BuildingType type, int level)
        {
            int shown;
            if (!_levels.TryGetValue(type, out shown) || shown == level)
            {
                return;
            }

            _levels[type] = level;
            _buildings[type].SetActive(level > 0);
            _plots[type].SetActive(level == 0);
            _levelLabels[type].text = LevelText(level);
            UpdatePendingVisible(type);
        }

        private static string LevelText(int level)
        {
            return level > 0 ? UiText.Format("village.level", level) : UiText.Get("village.unbuilt");
        }

        /// <summary>건물의 레벨 표시 문구. 아직 SetLevel을 부르지 않았으면 빈 문자열, 게임 건물이 아니면 null.</summary>
        public string LevelLabelText(BuildingType type)
        {
            TextMesh label;
            return _levelLabels.TryGetValue(type, out label) ? label.text : null;
        }

        /// <summary>건물 모델이 보이면 true(레벨 1 이상), 빈 터가 보이면 false.</summary>
        public bool IsBuildingShown(BuildingType type)
        {
            return _buildings[type].activeSelf;
        }

        public bool IsPlotShown(BuildingType type)
        {
            return _plots[type].activeSelf;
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

            foreach (KeyValuePair<BuildingType, TextMesh> pair in _levelLabels)
            {
                pair.Value.font = font;
                pair.Value.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                int level = _levels[pair.Key];
                if (level >= 0)
                {
                    pair.Value.text = LevelText(level);
                }
            }

            foreach (KeyValuePair<BuildingType, TextMesh> pair in _pendingLabels)
            {
                pair.Value.font = font;
                pair.Value.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                pair.Value.text = UiText.Format("village.pending.icon", _pendingAmounts[pair.Key]);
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
