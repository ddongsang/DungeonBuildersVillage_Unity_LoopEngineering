using UnityEngine;

namespace DBV.Unity
{
    /// <summary>카메라 배치 결과(순수 계산).</summary>
    public struct CameraFrame
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float OrthoSize;

        /// <summary>원근 카메라인가(docs/specs/viewpoint.md §4.4). 그렇다면 OrthoSize는 초점 평면에서 화면 세로의 절반 길이다.</summary>
        public bool Perspective;

        public float FieldOfView;
    }

    /// <summary>방 안 칸 좌표와 월드 좌표의 대응, 벽 높이 규칙. 타일 (x, y) -> 월드 (x, 0, -y).</summary>
    public static class RoomLayout
    {
        /// <summary>카메라에 가까운 변의 벽 높이 [임시].</summary>
        public const float LowWallHeight = 0.25f;

        /// <summary>보통 벽 높이 [임시]. 이전 1.0이었으나 M4 점검에서 쿼터뷰 가림이 많다고 해 0.5로 낮췄다(docs/specs/_archive/m4-1-play-ux.md §4.1).</summary>
        public const float NormalWallHeight = 0.5f;

        /// <summary>플레이어 앞(카메라 쪽) 컷어웨이 안의 벽 높이 [임시].</summary>
        public const float CutawayWallHeight = 0.2f;

        /// <summary>컷어웨이 범위(칸) [임시]: 플레이어 칸 기준 카메라 쪽 사분면 -Reach..0, 0..Reach.</summary>
        public const int CutawayReach = 2;

        /// <summary>벽 높이가 목표로 변하는 속도(월드 단위/초) [임시]. 0.3 차이를 0.1초에 바꾼다.</summary>
        public const float WallHeightSpeed = 3f;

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

        /// <summary>
        /// 카메라가 방의 왼쪽 아래(x가 작고 y가 큰) 모서리 쪽에 있으므로, 그 두 변(x == 0 열, y == h-1 행)의 벽은 낮게 그린다.
        /// </summary>
        public static float WallHeight(int x, int y, int roomW, int roomH)
        {
            // 모서리 시점(요 45)은 가까운 두 변을, 정면 시점(요 0)은 남쪽 변 하나만 낮춘다(docs/specs/viewpoint.md §4.3).
            bool near = ViewSetting.Current.Diagonal ? (x == 0 || y == roomH - 1) : y == roomH - 1;
            return near ? LowWallHeight : NormalWallHeight;
        }

        /// <summary>
        /// 플레이어 칸 (playerX, playerY) 기준 카메라 쪽 사분면(-x, +y 방향)에서 -Reach ≤ dx ≤ 0, 0 ≤ dy ≤ Reach 인 벽은 더 낮춘다(컷어웨이).
        /// 보이는 방식일 뿐 이동, 충돌, 솔버에 영향이 없다(docs/specs/_archive/m4-1-play-ux.md §4.1).
        /// </summary>
        public static bool InCutaway(int x, int y, int playerX, int playerY)
        {
            int dx = x - playerX;
            int dy = y - playerY;
            if (!ViewSetting.Current.Diagonal)
            {
                // 정면 시점: 플레이어 칸의 남쪽(카메라 쪽) 줄과 좌우 한 칸씩.
                return dx >= -1 && dx <= 1 && dy >= 0 && dy <= CutawayReach;
            }

            return dx >= -CutawayReach && dx <= 0 && dy >= 0 && dy <= CutawayReach;
        }

        public static float WallHeight(int x, int y, int roomW, int roomH, int playerX, int playerY)
        {
            float h = WallHeight(x, y, roomW, roomH);
            return InCutaway(x, y, playerX, playerY) ? System.Math.Min(h, CutawayWallHeight) : h;
        }

        /// <summary>현재 높이를 목표 높이로 dt초만큼 옮긴다(넘치지 않는다).</summary>
        public static float StepWallHeight(float current, float target, float dt)
        {
            return Mathf.MoveTowards(current, target, WallHeightSpeed * Mathf.Max(0f, dt));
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
