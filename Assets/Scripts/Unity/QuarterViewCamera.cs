using UnityEngine;

namespace DBV.Unity
{
    /// <summary>카메라 배치 결과(순수 계산).</summary>
    public struct CameraFrame
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float OrthoSize;

        /// <summary>원근 카메라인가(docs/specs/_archive/viewpoint.md §4.4). 그렇다면 OrthoSize는 초점 평면에서 화면 세로의 절반 길이다.</summary>
        public bool Perspective;

        public float FieldOfView;
    }

    /// <summary>방 안 칸 좌표와 월드 좌표의 대응, 벽 높이 규칙. 타일 (x, y) -> 월드 (x, 0, -y).</summary>
    public static class RoomLayout
    {
        /// <summary>벽 높이 [임시]. 모든 벽이 같다(2026-12-19 결정, docs/specs/_archive/viewpoint.md §8 Q8). M4 점검에서 1.0을 0.5로 낮췄다.</summary>
        public const float NormalWallHeight = 0.5f;


        /// <summary>
        /// 문/폭탄 벽처럼 통로를 막는 판 모양 모델의 회전(도) [임시]. 판은 기본으로 x축 방향으로 넓다. 좌우 칸이 둘 다 벽이면 0,
        /// 위아래 칸이 둘 다 벽이면 90, 그 밖에는 0이다. 방 밖은 벽으로 본다.
        /// </summary>
        public static float PanelYaw(DBV.Core.Dungeon.RoomData room, int x, int y)
        {
            return DBV.Core.Dungeon.EntityFacing.Auto(room, x, y);
        }

        public static Vector3 CellToWorld(int x, int y)
        {
            return new Vector3(x, 0f, -y);
        }
    }

    /// <summary>쿼터뷰 고정 카메라. 방 단위로 방 전체가 보이게 위치와 직교 크기를 계산한다.</summary>
    public static class QuarterViewCamera
    {
        /// <summary>쿼터뷰 프리셋의 피치(아래로 기울임) [임시]. 실제 카메라는 ViewSetting.Current를 읽는다.</summary>
        public const float PitchDegrees = 35f;

        /// <summary>쿼터뷰 프리셋의 요(방을 비스듬히 봄) [임시].</summary>
        public const float YawDegrees = 45f;

        /// <summary>방 가장자리 여백(칸) [임시].</summary>
        public const float MarginCells = 1f;

        private const float Distance = 40f;

        public static CameraFrame Frame(int roomW, int roomH, float aspect)
        {
            ViewPreset view = ViewSetting.Current;
            var frame = new CameraFrame();
            frame.Rotation = Quaternion.Euler(view.Pitch, view.Yaw, 0f);
            frame.Perspective = view.Perspective;
            frame.FieldOfView = view.FieldOfView;

            Vector3 center = new Vector3((roomW - 1) * 0.5f, 0f, -(roomH - 1) * 0.5f);
            Vector3 forward = frame.Rotation * Vector3.forward;
            Vector3 right = frame.Rotation * Vector3.right;
            Vector3 up = frame.Rotation * Vector3.up;

            if (aspect <= 0f)
            {
                aspect = 16f / 9f;
            }

            // 방 상자(바닥~보통 벽 높이)의 여덟 모서리가 화면 안에 들어오는 최소 크기.
            float halfW = 0f;
            float halfH = 0f;
            float half = 0.5f + MarginCells;
            float tanV = view.Perspective ? Mathf.Tan(view.FieldOfView * 0.5f * Mathf.Deg2Rad) : 1f;
            float tanH = tanV * aspect;
            float distance = 0f;
            for (int i = 0; i < 8; i++)
            {
                float cx = (i & 1) == 0 ? -half : (roomW - 1) + half;
                float cz = (i & 2) == 0 ? half : -(roomH - 1) - half;
                float cy = (i & 4) == 0 ? 0f : RoomLayout.NormalWallHeight;
                Vector3 offset = new Vector3(cx, cy, cz) - center;
                float r = Mathf.Abs(Vector3.Dot(offset, right));
                float u = Mathf.Abs(Vector3.Dot(offset, up));
                halfW = Mathf.Max(halfW, r);
                halfH = Mathf.Max(halfH, u);
                if (view.Perspective)
                {
                    // 카메라 앞 깊이 = 거리 + f 이고 |r| <= 깊이 * tanH, |u| <= 깊이 * tanV 여야 화면 안이다.
                    float f = Vector3.Dot(offset, forward);
                    distance = Mathf.Max(distance, Mathf.Max(u / tanV, r / tanH) - f);
                }
            }

            if (view.Perspective)
            {
                frame.Position = center - forward * distance;
                frame.OrthoSize = distance * tanV;
            }
            else
            {
                frame.Position = center - forward * Distance;
                frame.OrthoSize = Mathf.Max(halfH, halfW / aspect);
            }

            return frame;
        }

        /// <summary>플레이 카메라의 거리 기준 방 크기. 방 크기와 상관없이 이 크기의 방이 꽉 차는 거리로 고정한다 [임시].</summary>
        public const int ReferenceRoomW = 9;

        public const int ReferenceRoomH = 7;

        /// <summary>플레이 카메라가 플레이어를 따라붙는 빠르기(1/초, 클수록 바짝 붙는다) [임시].</summary>
        public const float FollowSharpness = 6f;

        /// <summary>
        /// 플레이 카메라가 바라볼 지면 점. 기준보다 큰 방에서는 플레이어를 따라가되 방 끝에서 멈추고,
        /// 기준 이하인 축은 방 중앙에 고정한다.
        /// </summary>
        public static Vector3 PlayFocus(int roomW, int roomH, Vector3 player)
        {
            float cx = (roomW - 1) * 0.5f;
            float cz = -(roomH - 1) * 0.5f;
            float ex = Mathf.Max(0f, (roomW - ReferenceRoomW) * 0.5f);
            float ez = Mathf.Max(0f, (roomH - ReferenceRoomH) * 0.5f);
            return new Vector3(Mathf.Clamp(player.x, cx - ex, cx + ex), 0f, Mathf.Clamp(player.z, cz - ez, cz + ez));
        }

        /// <summary>플레이용 프레임: 기준 방의 프레임을 focus로 평행 이동한다. 거리와 크기는 방 크기에 따라 달라지지 않는다.</summary>
        public static CameraFrame PlayFrame(Vector3 focus, float aspect)
        {
            CameraFrame frame = Frame(ReferenceRoomW, ReferenceRoomH, aspect);
            var center = new Vector3((ReferenceRoomW - 1) * 0.5f, 0f, -(ReferenceRoomH - 1) * 0.5f);
            frame.Position += new Vector3(focus.x, 0f, focus.z) - center;
            return frame;
        }

        /// <summary>에디터 월드 뷰용 프레임: 지면의 focus 점이 화면 중앙에 오고 직교 크기를 직접 정한다(M5.1 §4.4). 줌이 커져도 지면이 시야 깊이 안에 있도록 거리를 키운다.</summary>
        public static CameraFrame FrameAt(Vector3 focus, float orthoSize)
        {
            ViewPreset view = ViewSetting.Current;
            var frame = new CameraFrame();
            frame.Rotation = Quaternion.Euler(view.Pitch, view.Yaw, 0f);
            frame.Perspective = view.Perspective;
            frame.FieldOfView = view.FieldOfView;
            focus.y = 0f;
            float distance = view.Perspective
                ? orthoSize / Mathf.Tan(view.FieldOfView * 0.5f * Mathf.Deg2Rad)
                : Mathf.Max(Distance, orthoSize * 3f);
            frame.Position = focus - (frame.Rotation * Vector3.forward) * distance;
            frame.OrthoSize = orthoSize;
            return frame;
        }

        /// <summary>FrameAt 프레임을 카메라에 적용한다. 깊이 범위는 넉넉하게 잡는다.</summary>
        public static void Apply(Camera camera, CameraFrame frame)
        {
            camera.orthographic = !frame.Perspective;
            if (frame.Perspective)
            {
                camera.fieldOfView = frame.FieldOfView;
            }
            else
            {
                camera.orthographicSize = frame.OrthoSize;
            }

            camera.transform.SetPositionAndRotation(frame.Position, frame.Rotation);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = Mathf.Max(100f, frame.OrthoSize * 12f);
        }

        public static void Apply(Camera camera, int roomW, int roomH)
        {
            Apply(camera, Frame(roomW, roomH, camera.aspect));
            camera.farClipPlane = 100f;
        }
    }
}
