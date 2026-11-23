using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 에디터 카메라의 상태와 제스처 처리(docs/specs/_archive/m5-1-editor-ux.md §4.4). 쿼터뷰 각도는 고정이고 지면의 초점과 직교 크기만 바뀐다.
    /// 마우스와 터치는 같은 IEditorPointer로 받는다: Pan 도구(또는 가운데 버튼) 드래그 = 이동, 휠 또는 두 손가락 핀치 = 줌,
    /// 두 손가락 드래그 = 어떤 도구에서든 이동. 방을 고르면 FlyTo로 부드럽게 이동한다. Unity 컴포넌트가 아니라 순수 상태라 EditMode 테스트로 검증한다.
    /// </summary>
    public sealed class EditorCameraRig
    {
        /// <summary>[임시] 줌 범위(직교 크기).</summary>
        public const float MinOrthoSize = 4f;

        public const float MaxOrthoSize = 60f;

        /// <summary>[임시] 휠 한 번에 곱하는 직교 크기 비율(위로 굴리면 확대).</summary>
        public const float WheelZoomStep = 0.9f;

        /// <summary>[임시] 부드러운 이동의 초당 수렴 속도.</summary>
        public const float SmoothRate = 10f;

        private Vector3 _targetFocus;
        private float _targetOrtho;

        /// <summary>[임시] 주 버튼을 누른 채 이만큼(픽셀) 움직이면 클릭이 아니라 카메라 이동 드래그로 친다.</summary>
        public const float DragThresholdPixels = 5f;

        private bool _dragging;
        private Vector2 _lastPosition;
        private bool _armed;
        private bool _primaryPanning;
        private Vector2 _pressPosition;
        private bool _pinching;
        private float _lastTouchDistance;
        private Vector2 _lastTouchMid;

        public EditorCameraRig()
        {
            Snap(Vector3.zero, 12f);
        }

        /// <summary>이번 HandleInput에서 클릭이 확정되었는가(누른 자리에서 움직이지 않고 뗐다).</summary>
        public bool ClickConfirmed { get; private set; }

        /// <summary>확정된 클릭의 화면 좌표(누른 자리).</summary>
        public Vector2 ClickPosition { get; private set; }

        public Vector3 Focus { get; private set; }

        public float OrthoSize { get; private set; }

        /// <summary>프레임이 바뀔 때마다 오른다(화면과 카메라 갱신 판단용).</summary>
        public int Version { get; private set; }

        /// <summary>부드러운 이동 중인가.</summary>
        public bool IsMoving
        {
            get { return (Focus - _targetFocus).sqrMagnitude > 1e-6f || Mathf.Abs(OrthoSize - _targetOrtho) > 1e-4f; }
        }

        public Vector3 TargetFocus
        {
            get { return _targetFocus; }
        }

        public float TargetOrthoSize
        {
            get { return _targetOrtho; }
        }

        public CameraFrame Frame()
        {
            return QuarterViewCamera.FrameAt(Focus, OrthoSize);
        }

        public void Snap(Vector3 focus, float orthoSize)
        {
            focus.y = 0f;
            orthoSize = Mathf.Clamp(orthoSize, MinOrthoSize, MaxOrthoSize);
            Focus = focus;
            OrthoSize = orthoSize;
            _targetFocus = focus;
            _targetOrtho = orthoSize;
            Version++;
        }

        /// <summary>초점과 크기를 목표로 정하고 Tick마다 부드럽게 다가간다.</summary>
        public void FlyTo(Vector3 focus, float orthoSize)
        {
            focus.y = 0f;
            _targetFocus = focus;
            _targetOrtho = Mathf.Clamp(orthoSize, MinOrthoSize, MaxOrthoSize);
        }

        /// <summary>dt초만큼 목표로 다가간다(지수 감쇠). 충분히 가까우면 목표에 붙는다.</summary>
        public void Tick(float dt)
        {
            if (!IsMoving)
            {
                return;
            }

            float k = 1f - Mathf.Exp(-SmoothRate * Mathf.Max(0f, dt));
            Focus = Vector3.Lerp(Focus, _targetFocus, k);
            OrthoSize = Mathf.Lerp(OrthoSize, _targetOrtho, k);
            if ((Focus - _targetFocus).sqrMagnitude < 1e-4f && Mathf.Abs(OrthoSize - _targetOrtho) < 1e-3f)
            {
                Focus = _targetFocus;
                OrthoSize = _targetOrtho;
            }

            Version++;
        }

        /// <summary>화면에서 deltaPixels만큼 끌었을 때 끌린 지면 점이 포인터를 따라오도록 초점을 옮긴다(즉시, 부드러운 이동은 취소).</summary>
        public void PanByPixels(Vector2 deltaPixels, float viewportHeight)
        {
            if (viewportHeight <= 0f)
            {
                return;
            }

            CameraFrame f = Frame();
            Vector3 right = f.Rotation * Vector3.right;
            Vector3 up = f.Rotation * Vector3.up;
            Vector3 forward = f.Rotation * Vector3.forward;
            if (Mathf.Abs(forward.y) < 1e-5f)
            {
                return;
            }

            float unitsPerPixel = 2f * OrthoSize / viewportHeight;
            // 내용이 포인터를 따라가야 하므로 카메라는 반대로 움직인다.
            Vector3 d = -(right * deltaPixels.x + up * deltaPixels.y) * unitsPerPixel;
            float t = -d.y / forward.y;
            Vector3 g = d + forward * t;
            g.y = 0f;
            Focus += g;
            _targetFocus = Focus;
            _targetOrtho = OrthoSize;
            Version++;
        }

        /// <summary>직교 크기에 factor를 곱한다(1보다 작으면 확대). 범위로 자른다.</summary>
        public void ZoomBy(float factor)
        {
            if (factor <= 0f)
            {
                return;
            }

            float size = Mathf.Clamp(OrthoSize * factor, MinOrthoSize, MaxOrthoSize);
            OrthoSize = size;
            _targetOrtho = size;
            _targetFocus = Focus;
            Version++;
        }

        /// <summary>
        /// 이번 프레임의 포인터 입력으로 카메라를 움직인다. 카메라 제스처가 진행 중이면 true(그 프레임에는 칸 클릭으로 치지 않는다).
        /// panTool이 켜져 있으면 주 버튼 드래그가 바로 이동이다. 꺼져 있으면 주 버튼을 누르고 임계값 넘게 움직이면 이동이고,
        /// 움직이지 않고 떼면 ClickConfirmed로 클릭을 알린다. 가운데 버튼 드래그도 이동이다. 두 손가락은 항상 핀치와 이동.
        /// UI 위에서 시작한 드래그는 이동으로 치지 않는다.
        /// </summary>
        public bool HandleInput(IEditorPointer pointer, bool panTool, float viewportW, float viewportH)
        {
            ClickConfirmed = false;
            if (pointer == null)
            {
                return false;
            }

            if (pointer.TouchCount >= 2)
            {
                _armed = false;
                _primaryPanning = false;
                Vector2 a = pointer.TouchA;
                Vector2 b = pointer.TouchB;
                float distance = (a - b).magnitude;
                Vector2 mid = (a + b) * 0.5f;
                if (_pinching)
                {
                    if (distance > 1e-3f && _lastTouchDistance > 1e-3f)
                    {
                        ZoomBy(_lastTouchDistance / distance);
                    }

                    PanByPixels(mid - _lastTouchMid, viewportH);
                }

                _pinching = true;
                _lastTouchDistance = distance;
                _lastTouchMid = mid;
                _dragging = false;
                return true;
            }

            _pinching = false;

            float scroll = pointer.ScrollY;
            if (scroll != 0f && !pointer.IsOverUi)
            {
                ZoomBy(scroll > 0f ? WheelZoomStep : 1f / WheelZoomStep);
            }

            // 편집 도구에서 UI 밖을 누르면 클릭 후보가 된다. 임계값 넘게 움직이면 이동 드래그, 아니면 뗄 때 클릭이 확정된다.
            if (!panTool && pointer.PressedThisFrame && !pointer.IsOverUi)
            {
                _armed = true;
                _primaryPanning = false;
                _pressPosition = pointer.Position;
            }

            if (_armed)
            {
                if (pointer.ReleasedThisFrame)
                {
                    if (!_primaryPanning)
                    {
                        ClickConfirmed = true;
                        ClickPosition = _pressPosition;
                    }

                    _armed = false;
                    _primaryPanning = false;
                }
                else if (!pointer.PrimaryHeld)
                {
                    _armed = false;
                    _primaryPanning = false;
                }
                else if (!_primaryPanning && (pointer.Position - _pressPosition).magnitude >= DragThresholdPixels)
                {
                    _primaryPanning = true;
                    _dragging = true;
                    _lastPosition = _pressPosition;
                }
            }

            bool wantsDrag = pointer.MiddleHeld || (panTool && pointer.PrimaryHeld) || (_armed && _primaryPanning);
            if (wantsDrag && (_dragging || !pointer.IsOverUi))
            {
                if (_dragging)
                {
                    PanByPixels(pointer.Position - _lastPosition, viewportH);
                }

                _dragging = true;
                _lastPosition = pointer.Position;
                return true;
            }

            _dragging = false;
            return false;
        }
    }
}
