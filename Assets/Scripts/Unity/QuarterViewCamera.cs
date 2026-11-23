using UnityEngine;

namespace DBV.Unity
{
    /// <summary>카메라 배치 결과(순수 계산).</summary>
    public struct CameraFrame
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float OrthoSize;
    }

    /// <summary>방 안 칸 좌표와 월드 좌표의 대응, 벽 높이 규칙. 타일 (x, y) -> 월드 (x, 0, -y).</summary>
    public static class RoomLayout
    {
        /// <summary>카메라에 가까운 변의 벽 높이 [임시].</summary>
        public const float LowWallHeight = 0.25f;

        /// <summary>보통 벽 높이 [임시].</summary>
        public const float NormalWallHeight = 1f;

        public static Vector3 CellToWorld(int x, int y)
        {
            return new Vector3(x, 0f, -y);
        }

        /// <summary>
        /// 카메라가 방의 왼쪽 아래(x가 작고 y가 큰) 모서리 쪽에 있으므로, 그 두 변(x == 0 열, y == h-1 행)의 벽은 낮게 그린다.
        /// </summary>
        public static float WallHeight(int x, int y, int roomW, int roomH)
        {
            return (x == 0 || y == roomH - 1) ? LowWallHeight : NormalWallHeight;
        }
    }

    /// <summary>쿼터뷰 고정 카메라. 방 단위로 방 전체가 보이게 위치와 직교 크기를 계산한다.</summary>
    public static class QuarterViewCamera
    {
        /// <summary>카메라 피치(아래로 기울임) [임시].</summary>
        public const float PitchDegrees = 35f;

        /// <summary>카메라 요(방을 비스듬히 봄) [임시].</summary>
        public const float YawDegrees = 45f;

        /// <summary>방 가장자리 여백(칸) [임시].</summary>
        public const float MarginCells = 1f;

        private const float Distance = 40f;

        public static CameraFrame Frame(int roomW, int roomH, float aspect)
        {
            var frame = new CameraFrame();
            frame.Rotation = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);

            Vector3 center = new Vector3((roomW - 1) * 0.5f, 0f, -(roomH - 1) * 0.5f);
            Vector3 forward = frame.Rotation * Vector3.forward;
            Vector3 right = frame.Rotation * Vector3.right;
            Vector3 up = frame.Rotation * Vector3.up;
            frame.Position = center - forward * Distance;

            // 방 상자(바닥~보통 벽 높이)의 여덟 모서리가 화면 안에 들어오는 최소 직교 크기.
            float halfW = 0f;
            float halfH = 0f;
            float half = 0.5f + MarginCells;
            for (int i = 0; i < 8; i++)
            {
                float cx = (i & 1) == 0 ? -half : (roomW - 1) + half;
                float cz = (i & 2) == 0 ? half : -(roomH - 1) - half;
                float cy = (i & 4) == 0 ? 0f : RoomLayout.NormalWallHeight;
                Vector3 offset = new Vector3(cx, cy, cz) - center;
                halfW = Mathf.Max(halfW, Mathf.Abs(Vector3.Dot(offset, right)));
                halfH = Mathf.Max(halfH, Mathf.Abs(Vector3.Dot(offset, up)));
            }

            if (aspect <= 0f)
            {
                aspect = 16f / 9f;
            }

            frame.OrthoSize = Mathf.Max(halfH, halfW / aspect);
            return frame;
        }

        /// <summary>에디터 월드 뷰용 프레임: 지면의 focus 점이 화면 중앙에 오고 직교 크기를 직접 정한다(M5.1 §4.4). 줌이 커져도 지면이 시야 깊이 안에 있도록 거리를 키운다.</summary>
        public static CameraFrame FrameAt(Vector3 focus, float orthoSize)
        {
            var frame = new CameraFrame();
            frame.Rotation = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);
            focus.y = 0f;
            float distance = Mathf.Max(Distance, orthoSize * 3f);
            frame.Position = focus - (frame.Rotation * Vector3.forward) * distance;
            frame.OrthoSize = orthoSize;
            return frame;
        }

        /// <summary>FrameAt 프레임을 카메라에 적용한다. 깊이 범위는 넉넉하게 잡는다.</summary>
        public static void Apply(Camera camera, CameraFrame frame)
        {
            camera.orthographic = true;
            camera.transform.SetPositionAndRotation(frame.Position, frame.Rotation);
            camera.orthographicSize = frame.OrthoSize;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = Mathf.Max(100f, frame.OrthoSize * 12f);
        }

        public static void Apply(Camera camera, int roomW, int roomH)
        {
            camera.orthographic = true;
            CameraFrame f = Frame(roomW, roomH, camera.aspect);
            camera.transform.SetPositionAndRotation(f.Position, f.Rotation);
            camera.orthographicSize = f.OrthoSize;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
        }
    }
}
