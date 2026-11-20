using UnityEngine;

namespace DBV.Unity
{
    /// <summary>플레이 모드에서는 Destroy, 편집 모드(EditMode 테스트)에서는 DestroyImmediate를 쓴다.</summary>
    public static class ViewObjects
    {
        public static void Dispose(Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(o);
            }
            else
            {
                Object.DestroyImmediate(o);
            }
        }
    }
}
