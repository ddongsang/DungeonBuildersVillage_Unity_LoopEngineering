using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 칸 위에 떠 있는 월드 라벨(TextMesh)을 만든다. 에디터와 플레이 뷰가 같은 모양을 쓴다(스위치/도어 번호, 링크 목적지 라벨).
    /// 쿼터뷰 카메라를 향해 기울여 읽기 쉽게 한다. 글자는 영문 [임시].
    /// </summary>
    public static class WorldLabels
    {
        /// <summary>[임시] 짝 없는 연결 라벨의 경고색(주황).</summary>
        public static readonly Color WarnColor = new Color(1f, 0.55f, 0.1f);

        /// <summary>기본 라벨 높이(칸 바닥 위) [임시].</summary>
        public const float DefaultHeight = 1.4f;

        private const float CharacterSize = 0.1f;
        private const int FontSize = 40;

        public static GameObject Make(Transform parent, string text, bool warn, Vector3 cellWorld, float height = DefaultHeight)
        {
            Font font = UiFonts.Get();
            var go = new GameObject("label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = cellWorld + new Vector3(0f, height, 0f);
            go.transform.rotation = FacingRotation();
            go.AddComponent<LabelFacing>();
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = FontSize;
            tm.characterSize = CharacterSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = warn ? WarnColor : Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return go;
        }

        /// <summary>지금 시점의 카메라를 향한 라벨 회전.</summary>
        public static Quaternion FacingRotation()
        {
            ViewPreset view = ViewSetting.Current;
            return Quaternion.Euler(view.Pitch, view.Yaw, 0f);
        }
    }

    /// <summary>시점이 바뀌면(ViewSetting.Version) 라벨을 새 카메라 쪽으로 다시 돌린다.</summary>
    public sealed class LabelFacing : MonoBehaviour
    {
        private int _version;

        private void Awake()
        {
            _version = ViewSetting.Version;
        }

        private void LateUpdate()
        {
            if (_version != ViewSetting.Version)
            {
                _version = ViewSetting.Version;
                transform.rotation = WorldLabels.FacingRotation();
            }
        }
    }
}
