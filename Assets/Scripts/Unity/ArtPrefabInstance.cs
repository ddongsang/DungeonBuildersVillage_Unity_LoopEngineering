using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 프리팹으로 만든 시각 요소에 ArtManifest가 붙이는 표식. 벽 높이가 바뀔 때(ArtManifest.SetHeight) 스케일과 높이를
    /// 같은 규칙으로 다시 계산하려고 만든 값을 들고 있다. 플레이스홀더에는 붙지 않는다.
    /// </summary>
    public sealed class ArtPrefabInstance : MonoBehaviour
    {
        private Vector3 _scale = Vector3.one;
        private Vector3 _offset;
        private float _baseY;
        private float _centerY;
        private float _nominalHeight = 1f;
        private bool _pivotAtBase = true;

        public void Init(Vector3 scale, Vector3 offset, float baseY, float centerY, float nominalHeight, bool pivotAtBase)
        {
            _scale = scale;
            _offset = offset;
            _baseY = baseY;
            _centerY = centerY;
            _nominalHeight = nominalHeight > 0f ? nominalHeight : 1f;
            _pivotAtBase = pivotAtBase;
        }

        /// <summary>플레이스홀더의 기준 높이 대비 배율로 높이를 바꾼다. 1이면 기준 높이다.</summary>
        public void ApplyFactor(float factor)
        {
            transform.localScale = new Vector3(_scale.x, _scale.y * factor, _scale.z);
            Vector3 p = transform.localPosition;
            float y = _baseY + (_pivotAtBase ? 0f : _centerY * factor) + _offset.y * factor;
            transform.localPosition = new Vector3(p.x, y, p.z);
        }

        public void ApplyHeight(float height)
        {
            ApplyFactor(height / _nominalHeight);
        }
    }
}
