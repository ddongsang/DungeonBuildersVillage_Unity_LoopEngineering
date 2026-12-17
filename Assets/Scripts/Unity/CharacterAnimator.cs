using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DBV.Unity
{
    /// <summary>
    /// 캐릭터 동작 (docs/specs/_archive/combat-and-look.md §4.5): 대기, 걷기, 공격, 피격, 쓰러짐을 Playables로 섞어 튼다.
    /// 클립은 ArtManifest ID(anim.*)로만 찾는다. 컨트롤러 에셋이 없고, 클립이나 스킨 메시가 없으면 붙지 않는다(그때는 코드 효과만 남는다).
    /// 규칙은 없다: 바라는 자세(Request)를 매 프레임 받아 우선순위에 따라 바꾼다.
    /// </summary>
    public sealed class CharacterAnimator : MonoBehaviour
    {
        public enum Pose
        {
            Idle = 0,
            Walk = 1,
            Attack = 2,
            Hit = 3,
            Death = 4
        }

        private static readonly string[] Ids =
        {
            ArtManifest.AnimIdle, ArtManifest.AnimWalk, ArtManifest.AnimAttack, ArtManifest.AnimHit, ArtManifest.AnimDeath
        };

        /// <summary>[임시] 한 번 하는 동작의 길이(초): 공격은 쿨다운 0.35초 안에, 피격은 짧게. 쓰러짐은 클립 길이 그대로 끝 자세를 유지한다.</summary>
        public const float AttackSeconds = 0.35f;

        public const float HitSeconds = 0.3f;

        /// <summary>[임시] 자세가 바뀔 때 섞는 시간(초).</summary>
        public const float BlendSeconds = 0.1f;

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[5];
        private readonly float[] _lengths = new float[5];
        private readonly float[] _weights = new float[5];
        private float _poseTime;
        private float _lockSeconds;

        public Pose Current { get; private set; }

        /// <summary>지금 자세를 시작한 뒤 지난 시간(초).</summary>
        public float PoseTime { get { return _poseTime; } }

        /// <summary>
        /// 동작을 붙인다. 스킨 메시가 없거나(플레이스홀더) 카탈로그에 클립이 하나라도 없으면 null.
        /// </summary>
        public static CharacterAnimator Attach(GameObject go)
        {
            if (go == null || go.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
            {
                return null;
            }

            for (int i = 0; i < Ids.Length; i++)
            {
                if (ArtManifest.Clip(Ids[i]) == null)
                {
                    return null;
                }
            }

            CharacterAnimator existing = go.GetComponent<CharacterAnimator>();
            if (existing != null)
            {
                return existing;
            }

            var a = go.AddComponent<CharacterAnimator>();
            a.Build();
            return a;
        }

        private void Build()
        {
            Animator animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = gameObject.AddComponent<Animator>();
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create("DBV Character " + name);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Animation", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, Ids.Length);
            for (int i = 0; i < Ids.Length; i++)
            {
                AnimationClip clip = ArtManifest.Clip(Ids[i]);
                _playables[i] = AnimationClipPlayable.Create(_graph, clip);
                _playables[i].SetApplyFootIK(false);
                _lengths[i] = Mathf.Max(0.01f, clip.length);
                _graph.Connect(_playables[i], 0, _mixer, i);
            }

            output.SetSourcePlayable(_mixer);
            Current = Pose.Idle;
            _weights[0] = 1f;
            ApplyWeights();
            _graph.Play();
            Advance(0f);
        }

        /// <summary>
        /// 바라는 자세. 한 번 하는 동작(공격, 피격, 쓰러짐)은 끝날 때까지 같은 우선순위 이하의 요청을 무시한다(쓰러짐 > 피격 > 공격 > 걷기/대기).
        /// 같은 한 번 하는 동작을 다시 하려면 restart를 준다(새 휘두름).
        /// </summary>
        public void Request(Pose pose, bool restart = false)
        {
            if (!_graph.IsValid())
            {
                return;
            }

            if (pose == Current && !restart)
            {
                return;
            }

            if (Current == Pose.Death)
            {
                // 쓰러진 뒤에는 restart로 다시 시작할 때까지 그대로 둔다.
                if (!restart)
                {
                    return;
                }
            }
            else if (_poseTime < _lockSeconds && (int)pose <= (int)Current && !(pose == Current && restart))
            {
                return;
            }

            Current = pose;
            _poseTime = 0f;
            int i = (int)pose;
            _playables[i].SetTime(0);
            switch (pose)
            {
                case Pose.Attack:
                    _lockSeconds = AttackSeconds;
                    _playables[i].SetSpeed(_lengths[i] / AttackSeconds);
                    break;
                case Pose.Hit:
                    _lockSeconds = HitSeconds;
                    _playables[i].SetSpeed(_lengths[i] / HitSeconds);
                    break;
                case Pose.Death:
                    _lockSeconds = float.MaxValue;
                    _playables[i].SetSpeed(1);
                    break;
                default:
                    _lockSeconds = 0f;
                    _playables[i].SetSpeed(1);
                    break;
            }
        }

        /// <summary>한 번 하는 동작이 끝났는가(그때 대기/걷기로 돌아가도 된다).</summary>
        public bool OneShotDone
        {
            get { return Current == Pose.Idle || Current == Pose.Walk || _poseTime >= _lockSeconds; }
        }

        /// <summary>dt초 진행(LateUpdate에서 화면이 부른다. 시험은 직접 부른다).</summary>
        public void Advance(float dt)
        {
            if (!_graph.IsValid())
            {
                return;
            }

            _poseTime += dt;
            float blend = BlendSeconds > 0f ? dt / BlendSeconds : 1f;
            for (int i = 0; i < _weights.Length; i++)
            {
                float target = i == (int)Current ? 1f : 0f;
                _weights[i] = Mathf.MoveTowards(_weights[i], target, blend);
            }

            // 대기/걷기는 반복한다(클립 임포트 설정을 바꾸지 않고 시간을 감는다). 쓰러짐은 끝 자세를 유지한다.
            for (int i = 0; i <= (int)Pose.Walk; i++)
            {
                double t = _playables[i].GetTime();
                if (t > _lengths[i])
                {
                    _playables[i].SetTime(t % _lengths[i]);
                }
            }

            double end = _lengths[(int)Pose.Death] - 0.01;
            if (_playables[(int)Pose.Death].GetTime() > end)
            {
                _playables[(int)Pose.Death].SetTime(end);
            }

            ApplyWeights();
            _graph.Evaluate(dt);
        }

        private void ApplyWeights()
        {
            for (int i = 0; i < _weights.Length; i++)
            {
                _mixer.SetInputWeight(i, _weights[i]);
            }
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }
    }
}
