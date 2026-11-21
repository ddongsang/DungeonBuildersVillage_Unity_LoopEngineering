using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DBV.Unity
{
    /// <summary>포인터 입력 추상화. 테스트는 가짜 구현을 쓴다.</summary>
    public interface IEditorPointer
    {
        /// <summary>화면 좌표(왼쪽 아래 원점, 픽셀).</summary>
        Vector2 Position { get; }

        /// <summary>이번 프레임에 주 버튼(왼쪽)을 눌렀는가.</summary>
        bool PressedThisFrame { get; }

        /// <summary>이번 프레임에 취소(오른쪽 버튼 또는 Esc)를 눌렀는가.</summary>
        bool CancelPressedThisFrame { get; }

        /// <summary>포인터가 UI(버튼 등) 위에 있는가. 그러면 칸 클릭으로 치지 않는다.</summary>
        bool IsOverUi { get; }
    }

    /// <summary>Input System 마우스와 키보드로 읽는 실제 구현.</summary>
    public sealed class InputSystemEditorPointer : IEditorPointer
    {
        public Vector2 Position
        {
            get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; }
        }

        public bool PressedThisFrame
        {
            get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; }
        }

        public bool CancelPressedThisFrame
        {
            get
            {
                bool right = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
                bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                return right || esc;
            }
        }

        public bool IsOverUi
        {
            get { return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(); }
        }
    }

    /// <summary>화면 좌표 -> 방 칸 변환(순수 함수). 쿼터뷰 카메라 프레임의 역변환이다.</summary>
    public static class EditPointer
    {
        /// <summary>
        /// 화면 점이 가리키는 칸. 광선을 지면(y = 0, 바닥 타일 윗면)과 교차시켜 가장 가까운 칸을 고른다.
        /// 방 밖이거나 계산할 수 없으면 false. 화면 좌표는 왼쪽 아래 원점이다.
        /// </summary>
        public static bool TryScreenToCell(CameraFrame frame, int roomW, int roomH, Vector2 screenPoint,
            float viewportW, float viewportH, out int cellX, out int cellY)
        {
            cellX = -1;
            cellY = -1;
            if (viewportW <= 0f || viewportH <= 0f)
            {
                return false;
            }

            float aspect = viewportW / viewportH;
            float nx = screenPoint.x / viewportW * 2f - 1f;
            float ny = screenPoint.y / viewportH * 2f - 1f;
            Vector3 right = frame.Rotation * Vector3.right;
            Vector3 up = frame.Rotation * Vector3.up;
            Vector3 forward = frame.Rotation * Vector3.forward;
            if (Mathf.Abs(forward.y) < 1e-5f)
            {
                return false;
            }

            Vector3 origin = frame.Position + right * (nx * frame.OrthoSize * aspect) + up * (ny * frame.OrthoSize);
            float t = -origin.y / forward.y;
            Vector3 p = origin + forward * t;
            int x = Mathf.RoundToInt(p.x);
            int y = Mathf.RoundToInt(-p.z);
            if (x < 0 || y < 0 || x >= roomW || y >= roomH)
            {
                return false;
            }

            cellX = x;
            cellY = y;
            return true;
        }
    }
}
