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

        // 미수령 아이콘 (docs/specs/_archive/village-feedback.md §4.2) [임시]
        private const float PendingIconHeight = 7.6f;
        private const float PendingLabelHeight = 6.4f;
        private const float PendingLabelScale = 2.2f;
        private const float BobAmplitude = 0.3f;
        private const float BobHertz = 2f;

        // 건설 진행 막대와 완료 아이콘 (docs/specs/_archive/village-build-time.md §4.6) [임시]
        private const float BuildBarWidth = 3f;       // ArtManifest의 막대 가로 크기와 같다.
        private const float BuildBarHeight = 1.2f;    // 건물 모델에 가리지 않게 건물 앞쪽 낮은 곳
        private const float BuildBarFrontGap = 0.5f;
        private const float ReadyIconLowHeight = 6.6f; // [temp]
        private const float ReadyIconHeight = 9.6f;   // 미수령 아이콘(7.6)과 겹치지 않는 높이

        private const float PickRadius = 3f;         // [임시] 건물을 누른 것으로 치는 기둥 반지름
        private const float PickHeight = 5f;          // [임시] 모델 높이를 못 잴 때의 기둥 높이
        private const float PickHeightMargin = 0.3f;  // [임시] 잰 모델 높이에 더하는 여유
        private const float IconPickRadius = 1.6f;    // [임시] 건물 위 아이콘을 누른 것으로 치는 반지름

        private readonly Transform _root;
        private readonly Dictionary<BuildingType, Vector3> _centers = new Dictionary<BuildingType, Vector3>();
        private readonly Dictionary<BuildingType, float> _pickHeights = new Dictionary<BuildingType, float>();
        private readonly Dictionary<BuildingType, GameObject> _pendingIcons = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, TextMesh> _pendingLabels = new Dictionary<BuildingType, TextMesh>();
        private readonly Dictionary<BuildingType, float> _pendingBaseY = new Dictionary<BuildingType, float>();
        private readonly Dictionary<BuildingType, long> _pendingAmounts = new Dictionary<BuildingType, long>();
        private readonly Dictionary<string, TextMesh> _labels = new Dictionary<string, TextMesh>();
        private readonly Dictionary<BuildingType, GameObject> _buildings = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, GameObject> _plots = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, TextMesh> _levelLabels = new Dictionary<BuildingType, TextMesh>();
        private readonly Dictionary<BuildingType, string> _artIds = new Dictionary<BuildingType, string>();
        private readonly Dictionary<BuildingType, Renderer[]> _markerRenderers = new Dictionary<BuildingType, Renderer[]>();
        private BuildingType? _hidden;
        private readonly Dictionary<BuildingType, int> _levels = new Dictionary<BuildingType, int>();
        private readonly Dictionary<BuildingType, GameObject> _barBacks = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, GameObject> _barFills = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, float> _barFractions = new Dictionary<BuildingType, float>();
        private readonly Dictionary<BuildingType, GameObject> _readyIcons = new Dictionary<BuildingType, GameObject>();
        private readonly Dictionary<BuildingType, float> _readyBaseY = new Dictionary<BuildingType, float>();

        /// <summary>마을 오브젝트를 모은 루트(떠오르는 글자 등이 이 아래에 붙는다).</summary>
        public Transform Root
        {
            get { return _root; }
        }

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
            _artIds[type] = p.ArtId;
            _buildings[type] = building;
            _centers[type] = p.World;
            _pickHeights[type] = MeasureHeight(building, p.World.y);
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

            AddBuildMarkers(type, building, p);

            var markers = new List<Renderer>();
            markers.AddRange(icon.GetComponentsInChildren<Renderer>(true));
            markers.AddRange(amount.GetComponentsInChildren<Renderer>(true));
            markers.AddRange(_readyIcons[type].GetComponentsInChildren<Renderer>(true));
            _markerRenderers[type] = markers.ToArray();
        }

        private void AddBuildMarkers(BuildingType type, GameObject building, VillagePlacement p)
        {
            var barPos = new Vector3(p.World.x, p.World.y + BuildBarHeight, MeasureFront(building, p.World.z) - BuildBarFrontGap);
            GameObject back = ArtManifest.Create(ArtManifest.VillageBuildBarBack, ArtManifest.VillageBuildBarBack + " " + p.ArtId, _root, barPos);
            back.SetActive(false);
            _barBacks[type] = back;
            GameObject fill = ArtManifest.Create(ArtManifest.VillageBuildBarFill, ArtManifest.VillageBuildBarFill + " " + p.ArtId, _root, barPos);
            fill.SetActive(false);
            _barFills[type] = fill;
            _barFractions[type] = 0f;

            GameObject ready = ArtManifest.Create(ArtManifest.VillageReady, ArtManifest.VillageReady + " " + p.ArtId, _root,
                p.World + new Vector3(0f, ReadyIconHeight, 0f));
            ready.SetActive(false);
            _readyIcons[type] = ready;
            _readyBaseY[type] = ready.transform.localPosition.y;
        }

        /// <summary>
        /// 건설 상태를 화면에 반영한다: 건설 중이면 진행 막대(채움 길이 = progress), 완료 대기면 완료 아이콘.
        /// 매 프레임 불러도 된다(할당 없음). 게임 건물이 아니면 아무 일도 없다.
        /// </summary>
        public void SetBuild(BuildingType type, BuildPhase phase, float progress)
        {
            GameObject back;
            if (!_barBacks.TryGetValue(type, out back))
            {
                return;
            }

            bool building = phase == BuildPhase.Building;
            if (back.activeSelf != building)
            {
                back.SetActive(building);
            }

            float fraction = building ? Mathf.Clamp01(progress) : 0f;
            _barFractions[type] = fraction;
            GameObject fill = _barFills[type];
            bool showFill = fraction > 0f;
            if (fill.activeSelf != showFill)
            {
                fill.SetActive(showFill);
            }

            if (showFill)
            {
                // 왼쪽 끝을 바탕에 맞추고 오른쪽으로 자란다.
                float width = BuildBarWidth * fraction;
                Vector3 scale = fill.transform.localScale;
                scale.x = width;
                fill.transform.localScale = scale;
                Vector3 pos = fill.transform.localPosition;
                pos.x = back.transform.localPosition.x - (BuildBarWidth - width) * 0.5f;
                fill.transform.localPosition = pos;
            }

            bool isReady = phase == BuildPhase.Ready;
            GameObject ready = _readyIcons[type];
            if (isReady)
            {
                // 미수령 아이콘이 있을 때만 그 위로 올린다. 없으면 건물 바로 위에 둬야 어느 터의 것인지 알 수 있다.
                float baseY = _pendingBaseY[type] + (_pendingIcons[type].activeSelf ? ReadyIconHeight : ReadyIconLowHeight) - PendingIconHeight;
                if (!Mathf.Approximately(_readyBaseY[type], baseY))
                {
                    _readyBaseY[type] = baseY;
                    Vector3 position = ready.transform.localPosition;
                    position.y = baseY;
                    ready.transform.localPosition = position;
                }
            }

            if (ready.activeSelf != isReady)
            {
                ready.SetActive(isReady);
            }
        }

        /// <summary>
        /// 메뉴가 열린 건물은 이름표, 레벨 표시, 위쪽 아이콘을 감춘다(메뉴 이름표와 버튼이 같은 일을 하고, 아이콘은 이름표에 가린다). null이면 모두 보인다.
        /// 아이콘은 렌더러만 꺼서 보일지 말지의 상태(activeSelf)는 그대로 둔다.
        /// </summary>
        public void HideMarkersOf(BuildingType? hidden)
        {
            _hidden = hidden;
            foreach (KeyValuePair<BuildingType, TextMesh> pair in _levelLabels)
            {
                bool show = hidden != pair.Key;
                Renderer[] markers = _markerRenderers[pair.Key];
                for (int i = 0; i < markers.Length; i++)
                {
                    markers[i].enabled = show;
                }

                if (pair.Value.gameObject.activeSelf != show)
                {
                    pair.Value.gameObject.SetActive(show);
                }

                TextMesh name;
                if (_labels.TryGetValue(_artIds[pair.Key], out name) && name.gameObject.activeSelf != show)
                {
                    name.gameObject.SetActive(show);
                }
            }
        }

        /// <summary>건물 위 아이콘과 수치가 그려지는지(시험 훅). 아이콘의 켜짐 상태와는 별개다.</summary>
        public bool IconsRendered(BuildingType type)
        {
            Renderer[] markers = _markerRenderers[type];
            return markers.Length > 0 && markers[0].enabled;
        }

        /// <summary>이름표와 레벨 표시가 보이는지(시험 훅).</summary>
        public bool LabelsShown(BuildingType type)
        {
            return _levelLabels[type].gameObject.activeSelf && _labels[_artIds[type]].gameObject.activeSelf;
        }

        public bool BuildBarShown(BuildingType type)
        {
            GameObject back;
            return _barBacks.TryGetValue(type, out back) && back.activeSelf;
        }

        /// <summary>진행 막대의 채움 비율 0~1(시험 훅). 건설 중이 아니면 0.</summary>
        public float BuildBarFill(BuildingType type)
        {
            float fraction;
            return _barFractions.TryGetValue(type, out fraction) ? fraction : 0f;
        }

        public bool ReadyIconShown(BuildingType type)
        {
            GameObject icon;
            return _readyIcons.TryGetValue(type, out icon) && icon.activeSelf;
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

            foreach (KeyValuePair<BuildingType, GameObject> pair in _readyIcons)
            {
                if (pair.Value.activeSelf)
                {
                    Vector3 pos = pair.Value.transform.localPosition;
                    pos.y = _readyBaseY[pair.Key] + bob;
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

        /// <summary>
        /// 화면 레이가 어느 게임 건물 자리를 가리키는지 찾는다(docs/specs/_archive/village-feedback.md §4.3). 콜라이더 없이,
        /// 레이와 건물 지면 높이 평면의 교점이 건물 중심에서 PickRadius(XZ) 안인지 본다. 여럿이면 가까운 것. 없으면 false.
        /// </summary>
        public bool PickBuilding(Ray ray, out BuildingType type)
        {
            type = BuildingType.LumberYard;
            bool found = false;
            float best = PickRadius * PickRadius;
            foreach (KeyValuePair<BuildingType, Vector3> pair in _centers)
            {
                float d2 = SquaredDistanceToColumn(ray, pair.Value, _pickHeights[pair.Key]);
                if (d2 <= best)
                {
                    best = d2;
                    type = pair.Key;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// 레이가 보이는 완료 아이콘이나 미수령 아이콘을 가리키는지 찾는다. ready가 true면 완료 아이콘이다(docs/specs/m6-8-ui-skin.md §4.6).
        /// </summary>
        public bool PickIcon(Ray ray, out BuildingType type, out bool ready)
        {
            foreach (KeyValuePair<BuildingType, GameObject> pair in _readyIcons)
            {
                if (_hidden != pair.Key && pair.Value.activeSelf && Hits(ray, pair.Value.transform.position))
                {
                    type = pair.Key;
                    ready = true;
                    return true;
                }
            }

            ready = false;
            foreach (KeyValuePair<BuildingType, GameObject> pair in _pendingIcons)
            {
                if (_hidden != pair.Key && pair.Value.activeSelf && Hits(ray, pair.Value.transform.position))
                {
                    type = pair.Key;
                    return true;
                }
            }

            type = BuildingType.LumberYard;
            return false;
        }

        private static bool Hits(Ray ray, Vector3 point)
        {
            return Vector3.Cross(ray.direction.normalized, point - ray.origin).sqrMagnitude <= IconPickRadius * IconPickRadius;
        }

        /// <summary>아이콘의 월드 위치(시험이 화면 좌표를 만들 때 쓴다).</summary>
        public Vector3 IconPosition(BuildingType type, bool ready)
        {
            GameObject icon;
            return (ready ? _readyIcons : _pendingIcons).TryGetValue(type, out icon) ? icon.transform.position : Vector3.zero;
        }

        /// <summary>건물 모델의 실제 높이(지면 기준). 건물을 만든 직후 한 번만 잰다. 렌더러가 없으면 PickHeight.</summary>
        private static float MeasureHeight(GameObject building, float groundY)
        {
            Renderer[] renderers = building.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return PickHeight;
            }

            float top = float.MinValue;
            foreach (Renderer r in renderers)
            {
                top = Mathf.Max(top, r.bounds.max.y);
            }

            return Mathf.Max(1f, top - groundY + PickHeightMargin);
        }

        /// <summary>건물 모델의 카메라 쪽(-z) 끝. 렌더러가 없으면 중심.</summary>
        private static float MeasureFront(GameObject building, float centerZ)
        {
            float front = centerZ;
            foreach (Renderer r in building.GetComponentsInChildren<Renderer>())
            {
                front = Mathf.Min(front, r.bounds.min.z);
            }

            return front;
        }

        /// <summary>건물을 누르는 기둥의 높이(시험 훅).</summary>
        public float BuildingPickHeight(BuildingType type)
        {
            float height;
            return _pickHeights.TryGetValue(type, out height) ? height : 0f;
        }

        /// <summary>레이(반직선)와 세로 선분(base에서 위로 height) 사이 거리의 제곱. 꼭대기를 눌러도 건물로 치려고 지면 한 점이 아니라 기둥으로 잰다.</summary>
        private static float SquaredDistanceToColumn(Ray ray, Vector3 baseCenter, float height)
        {
            Vector3 u = ray.direction.normalized;
            Vector3 v = new Vector3(0f, height, 0f);
            Vector3 w0 = ray.origin - baseCenter;
            float b = Vector3.Dot(u, v);
            float c = Vector3.Dot(v, v);
            float d = Vector3.Dot(u, w0);
            float e = Vector3.Dot(v, w0);
            float denom = c - b * b;                       // u는 길이 1이라 a = 1
            float t = denom > 1e-6f ? Mathf.Clamp01((e - b * d) / denom) : 0f;
            float s = Mathf.Max(0f, b * t - d);
            Vector3 onRay = ray.origin + u * s;
            Vector3 onColumn = baseCenter + v * t;
            return (onRay - onColumn).sqrMagnitude;
        }

        /// <summary>건물 자리의 월드 중심(시험이 화면 좌표를 만들 때 쓴다). 게임 건물이 아니면 Vector3.zero.</summary>
        public Vector3 BuildingCenter(BuildingType type)
        {
            Vector3 center;
            return _centers.TryGetValue(type, out center) ? center : Vector3.zero;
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
