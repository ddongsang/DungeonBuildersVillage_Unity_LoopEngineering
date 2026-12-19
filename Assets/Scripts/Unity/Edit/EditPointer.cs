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

        /// <summary>이번 프레임에 주 버튼(왼쪽, 손가락 하나)을 뗐는가. 칸 클릭은 누른 자리에서 움직이지 않고 뗄 때 확정된다.</summary>
        bool ReleasedThisFrame { get; }

        /// <summary>이번 프레임에 취소(오른쪽 버튼 또는 Esc)를 눌렀는가.</summary>
        bool CancelPressedThisFrame { get; }

        /// <summary>포인터가 UI(버튼 등) 위에 있는가. 그러면 칸 클릭으로 치지 않는다.</summary>
        bool IsOverUi { get; }

        /// <summary>주 버튼(마우스 왼쪽, 손가락 하나)을 누르고 있는가.</summary>
        bool PrimaryHeld { get; }

        /// <summary>가운데 버튼(휠 클릭)을 누르고 있는가.</summary>
        bool MiddleHeld { get; }

        /// <summary>이번 프레임의 휠 스크롤(위로 굴리면 양수). 줌 방향만 쓴다.</summary>
        float ScrollY { get; }

        /// <summary>화면에 닿아 있는 손가락 수.</summary>
        int TouchCount { get; }

        /// <summary>손가락 두 개의 화면 좌표(TouchCount가 2 이상일 때 의미가 있다).</summary>
        Vector2 TouchA { get; }

        Vector2 TouchB { get; }

        /// <summary>이번 프레임에 회전 키(R)를 눌렀는가. 편집 모드에서 선택한 엔티티를 90도 돌린다.</summary>
        bool RotatePressedThisFrame { get; }

        /// <summary>연속 놓기 키(Ctrl)를 누르고 있는가. 클릭이 확정되는 프레임에 켜져 있으면 엔티티를 놓은 뒤에도 도구가 유지된다.</summary>
        bool RepeatHeld { get; }
    }

    /// <summary>Input System의 마우스, 키보드, 터치로 읽는 실제 구현(마우스와 터치를 같은 포인터 입력으로 다룬다).</summary>
    public sealed class InputSystemEditorPointer : IEditorPointer
    {
        public Vector2 Position
        {
            get
            {
                if (Mouse.current != null)
                {
                    return Mouse.current.position.ReadValue();
                }

                return Touchscreen.current != null ? Touchscreen.current.primaryTouch.position.ReadValue() : Vector2.zero;
            }
        }

        public bool PressedThisFrame
        {
            get
            {
                bool mouse = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
                bool touch = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
                return mouse || touch;
            }
        }

        public bool ReleasedThisFrame
        {
            get
            {
                bool mouse = Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
                bool touch = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasReleasedThisFrame;
                return mouse || touch;
            }
        }

        public bool PrimaryHeld
        {
            get
            {
                bool mouse = Mouse.current != null && Mouse.current.leftButton.isPressed;
                bool touch = Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;
                return mouse || touch;
            }
        }

        public bool MiddleHeld
        {
            get { return Mouse.current != null && Mouse.current.middleButton.isPressed; }
        }

        public float ScrollY
        {
            get { return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f; }
        }

        public int TouchCount
        {
            get
            {
                if (Touchscreen.current == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < Touchscreen.current.touches.Count; i++)
                {
                    if (Touchscreen.current.touches[i].isInProgress)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public Vector2 TouchA
        {
            get { return NthTouch(0); }
        }

        public Vector2 TouchB
        {
            get { return NthTouch(1); }
        }

        private static Vector2 NthTouch(int n)
        {
            if (Touchscreen.current == null)
            {
                return Vector2.zero;
            }

            int seen = 0;
            for (int i = 0; i < Touchscreen.current.touches.Count; i++)
            {
                if (Touchscreen.current.touches[i].isInProgress)
                {
                    if (seen == n)
                    {
                        return Touchscreen.current.touches[i].position.ReadValue();
                    }

                    seen++;
                }
            }

            return Vector2.zero;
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

        public bool RotatePressedThisFrame
        {
            get { return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame; }
        }

        public bool RepeatHeld
        {
            get
            {
                return Keyboard.current != null
                    && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed);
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
            Vector3 p;
            if (!TryScreenToGround(frame, screenPoint, viewportW, viewportH, out p))
            {
                return false;
            }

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

        /// <summary>화면 점을 지면(y = 0)의 월드 점으로 바꾼다. 화면 좌표는 왼쪽 아래 원점. 계산할 수 없으면 false.</summary>
        public static bool TryScreenToGround(CameraFrame frame, Vector2 screenPoint, float viewportW, float viewportH, out Vector3 ground)
        {
            ground = Vector3.zero;
            Ray ray;
            if (!TryScreenToRay(frame, screenPoint, viewportW, viewportH, out ray) || ray.direction.y > -1e-5f)
            {
                return false;
            }

            ground = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);
            return true;
        }

        /// <summary>화면 점을 지나는 시선. 직교면 화면 평면에서 앞으로, 원근이면 카메라 위치에서 나간다.</summary>
        public static bool TryScreenToRay(CameraFrame frame, Vector2 screenPoint, float viewportW, float viewportH, out Ray ray)
        {
            ray = default(Ray);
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
            if (frame.Perspective)
            {
                float tanV = Mathf.Tan(frame.FieldOfView * 0.5f * Mathf.Deg2Rad);
                ray = new Ray(frame.Position, forward + right * (nx * tanV * aspect) + up * (ny * tanV));
                return true;
            }

            ray = new Ray(frame.Position + right * (nx * frame.OrthoSize * aspect) + up * (ny * frame.OrthoSize), forward);
            return true;
        }
    }
}
