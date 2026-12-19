using DBV.Core.Dungeon.Solver;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 던전 시점 한 벌(docs/specs/_archive/viewpoint.md §4.1). 값만 갖는다. 피치는 아래로 기울인 각도, 요는 방을 비스듬히 보는 각도(0이면 정면, 위쪽이 북쪽).
    /// 원근이면 FieldOfView(세로 시야각)를 쓴다.
    /// </summary>
    public sealed class ViewPreset
    {
        public readonly string Name;
        public readonly float Pitch;
        public readonly float Yaw;
        public readonly bool Perspective;
        public readonly float FieldOfView;
        public readonly float MinimapSquash;

        public ViewPreset(string name, float pitch, float yaw, bool perspective, float fieldOfView, float minimapSquash)
        {
            Name = name;
            Pitch = pitch;
            Yaw = yaw;
            Perspective = perspective;
            FieldOfView = fieldOfView;
            MinimapSquash = minimapSquash;
        }

        /// <summary>요가 90도의 배수가 아니면 방을 모서리 쪽에서 보는 시점이다(카메라에 가까운 변이 두 개).</summary>
        public bool Diagonal
        {
            get { return Mathf.Abs(Mathf.Repeat(Yaw + 45f, 90f) - 45f) > 1f; }
        }
    }

    /// <summary>비교용 시점 후보. 값은 모두 [임시]다(사람이 점검으로 고른다).</summary>
    public static class ViewPresets
    {
        /// <summary>지금까지 쓰던 쿼터뷰(직교, 피치 35, 요 45). 미니맵 세로 눌림 0.6은 기존 값 그대로다.</summary>
        public static readonly ViewPreset Quarter = new ViewPreset("Quarter", 35f, 45f, false, 0f, 0.6f);

        public static readonly ViewPreset Top55 = Top("Top55", 55f);
        public static readonly ViewPreset Top60 = Top("Top60", 60f);
        public static readonly ViewPreset Top65 = Top("Top65", 65f);

        /// <summary>원근 후보: 정면 피치 60, 세로 시야각 30 [임시].</summary>
        public static readonly ViewPreset Top60Persp = new ViewPreset("Top60Persp", 60f, 0f, true, 30f, Mathf.Sin(60f * Mathf.Deg2Rad));

        /// <summary>순환 순서. 기본 시점은 ViewSetting.Default가 정한다.</summary>
        public static readonly ViewPreset[] All = { Quarter, Top55, Top60, Top65, Top60Persp };

        private static ViewPreset Top(string name, float pitch)
        {
            return new ViewPreset(name, pitch, 0f, false, 0f, Mathf.Sin(pitch * Mathf.Deg2Rad));
        }
    }

    /// <summary>
    /// 지금 쓰는 시점. 카메라, 벽 가림, 라벨, 키 배치, 미니맵이 모두 여기서 읽는다. 바뀔 때마다 Version이 오르므로
    /// 화면은 Version이 달라졌는지 보고 다시 맞춘다.
    /// </summary>
    public static class ViewSetting
    {
        /// <summary>2026-12-19 사람 점검에서 고른 시점: 원근, 정면, 피치 60(docs/specs/_archive/viewpoint.md §8 Q5).</summary>
        public static ViewPreset Default
        {
            get { return ViewPresets.Top60Persp; }
        }

        private static ViewPreset _current;

        public static ViewPreset Current
        {
            get { return _current ?? Default; }
            set
            {
                ViewPreset next = value ?? Default;
                if (!ReferenceEquals(next, Current))
                {
                    _current = next;
                    Version++;
                }
            }
        }

        /// <summary>시점이 바뀔 때마다 오른다.</summary>
        public static int Version { get; private set; }

        /// <summary>비교용 순환 키(F3)를 쓸 수 있는가: 에디터와 개발 빌드에서만 (spec Q3).</summary>
        public static bool CycleAllowed
        {
            get { return Application.isEditor || Debug.isDebugBuild; }
        }

        /// <summary>다음 후보로 바꾼다. 허용되지 않으면 아무것도 하지 않고 false.</summary>
        public static bool Cycle()
        {
            if (!CycleAllowed)
            {
                return false;
            }

            ViewPreset[] all = ViewPresets.All;
            int index = System.Array.IndexOf(all, Current);
            Current = all[(index + 1) % all.Length];
            return true;
        }

        /// <summary>기본값으로 되돌린다(시험 뒤 정리용).</summary>
        public static void Reset()
        {
            Current = Default;
        }
    }

    /// <summary>키가 가리키는 화면 방향.</summary>
    public enum ScreenKey
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    /// <summary>요에 따른 이동 키 배치(순수 함수, docs/specs/_archive/viewpoint.md §4.2).</summary>
    public static class ViewKeyMap
    {
        /// <summary>화면 기준 키 방향이 가리키는 격자 방향. 요 0이면 위 = 북(Up), 요 45면 위 = 동(Right)이다(키 배치를 요만큼 돌린다).</summary>
        public static MoveDirection Map(ScreenKey key, float yawDegrees)
        {
            int shift = Mathf.FloorToInt(yawDegrees / 90f + 0.5f);
            int index = (((int)key + shift) % 4 + 4) % 4;
            return (MoveDirection)index;
        }

        /// <summary>격자 방향의 이동량(+x 오른쪽, +y 아래).</summary>
        public static void Delta(MoveDirection direction, out int x, out int y)
        {
            x = 0;
            y = 0;
            switch (direction)
            {
                case MoveDirection.Right: x = 1; break;
                case MoveDirection.Left: x = -1; break;
                case MoveDirection.Down: y = 1; break;
                default: y = -1; break;
            }
        }
    }
}
