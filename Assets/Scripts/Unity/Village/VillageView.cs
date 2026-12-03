using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 3D 마을 (docs/specs/_archive/village-3d.md §4.1). VillageLayout을 ArtManifest로 만들고 건물 이름표를 붙인다. 규칙과 상태는 없다.
    /// 오브젝트는 parent 아래 "VillageWorld"에 모이므로 parent를 없애면 같이 없어진다.
    /// </summary>
    public sealed class VillageView
    {
        /// <summary>마을 카메라 피치/요 [임시].</summary>
        public const float PitchDegrees = 45f;
        public const float YawDegrees = 45f;

        private const float Margin = 0.5f;          // [임시] 화면 여백(월드)
        private const float MaxHeight = 2f;         // [임시] 화면에 들어와야 하는 높이
        private const float LabelHeight = 2.3f;     // [임시]
        private const float Distance = 40f;

        private readonly Transform _root;
        private readonly Dictionary<string, TextMesh> _labels = new Dictionary<string, TextMesh>();

        /// <summary>지면과 건물/꾸밈의 수(이름표, 조명 제외).</summary>
        public int ObjectCount { get; private set; }

        public VillageView(Transform parent)
        {
            _root = new GameObject("VillageWorld").transform;
            _root.SetParent(parent, false);

            foreach (Vector2Int cell in VillageLayout.GroundCells())
            {
                ArtManifest.Create(ArtManifest.VillageGround, "ground " + cell.x + "," + cell.y, _root,
                    VillageLayout.HexToWorld(cell.x, cell.y));
                ObjectCount++;
            }

            foreach (VillagePlacement p in VillageLayout.Objects)
            {
                GameObject go = ArtManifest.Create(p.ArtId, p.ArtId, _root, p.World);
                if (p.Yaw != 0f)
                {
                    go.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * go.transform.localRotation;
                }

                ObjectCount++;
                string key = LabelKey(p.ArtId);
                if (key != null)
                {
                    GameObject label = WorldLabels.Make(_root, UiText.Get(key), false, p.World, LabelHeight);
                    label.transform.rotation = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);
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

        /// <summary>씬에 조명이 하나도 없을 때만(코드로만 띄운 경우) 방향광을 만든다.</summary>
        public void EnsureLight()
        {
            if (Object.FindFirstObjectByType<Light>() != null)
            {
                return;
            }

            var go = new GameObject("VillageLight");
            go.transform.SetParent(_root, false);
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            go.AddComponent<Light>().type = LightType.Directional;
        }

        /// <summary>지면 전체가 보이는 고정 쿼터뷰 프레임.</summary>
        public static CameraFrame Frame(float aspect)
        {
            var frame = new CameraFrame();
            frame.Rotation = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);
            frame.Position = -(frame.Rotation * Vector3.forward) * Distance;

            Vector3 right = frame.Rotation * Vector3.right;
            Vector3 up = frame.Rotation * Vector3.up;
            float halfW = 0f;
            float halfH = 0f;
            float half = VillageLayout.HexWidth * 0.5f;
            foreach (Vector2Int cell in VillageLayout.GroundCells())
            {
                Vector3 c = VillageLayout.HexToWorld(cell.x, cell.y);
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(c.x + ((i & 1) == 0 ? -half : half), (i & 4) == 0 ? 0f : MaxHeight,
                        c.z + ((i & 2) == 0 ? -half : half));
                    halfW = Mathf.Max(halfW, Mathf.Abs(Vector3.Dot(corner, right)));
                    halfH = Mathf.Max(halfH, Mathf.Abs(Vector3.Dot(corner, up)));
                }
            }

            if (aspect <= 0f)
            {
                aspect = 16f / 9f;
            }

            frame.OrthoSize = Mathf.Max(halfH, halfW / aspect) + Margin;
            return frame;
        }
    }
}
