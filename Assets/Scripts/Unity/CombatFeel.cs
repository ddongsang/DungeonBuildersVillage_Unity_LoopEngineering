using System.Collections.Generic;
using DBV.Core.Dungeon.Combat;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 맞는 순간의 효과(docs/specs/m6-7-combat-feel.md §4.2): 히트 스톱, 흰 반짝임, 눌림, 화면 흔들림, 쇼크웨이브.
    /// 전투 이벤트만 읽고 규칙은 없다. 어떤 효과를 낼지는 FeelSetting이 정한다. 시간은 호출한 쪽이 넘긴다.
    /// </summary>
    public sealed class CombatFeel
    {
        private sealed class Flash
        {
            public GameObject Target;
            public float Left;
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<MaterialPropertyBlock> Originals = new List<MaterialPropertyBlock>();
        }

        private sealed class Squash
        {
            public Transform Target;
            public Vector3 BaseScale;
            public float Left;
        }

        private sealed class Wave
        {
            public GameObject Go;
            public MeshFilter Mesh;
            public float Age;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Transform _root;
        private readonly List<Flash> _flashes = new List<Flash>();
        private readonly List<Squash> _squashes = new List<Squash>();
        private readonly List<Wave> _waves = new List<Wave>();
        private readonly MaterialPropertyBlock _scratch = new MaterialPropertyBlock();
        private float _shakeAmplitude;
        private float _shakeAge;

        public CombatFeel(Transform parent)
        {
            _root = new GameObject("CombatFeel").transform;
            _root.SetParent(parent, false);
        }

        /// <summary>남은 히트 스톱 틱.</summary>
        public int HitStopTicks { get; private set; }

        /// <summary>
        /// 입력 경로(PlayBootstrap.Tick())에서 돌리는 중인가. 직접 틱을 넣는 경로(시험, DrivePath)는 히트 스톱을 걸지 않는다.
        /// </summary>
        public bool StopsAllowed { get; set; }

        public int FlashCount { get { return _flashes.Count; } }

        public int SquashCount { get { return _squashes.Count; } }

        public int ShockwaveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _waves.Count; i++)
                {
                    if (_waves[i].Go.activeSelf)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        /// <summary>흔들림의 카메라 화면 평면 오프셋(x 오른쪽, y 위, 칸).</summary>
        public Vector2 ShakeOffset
        {
            get
            {
                if (_shakeAmplitude <= 0f || _shakeAge >= FeelTuning.ShakeSeconds)
                {
                    return Vector2.zero;
                }

                float a = _shakeAmplitude * (1f - _shakeAge / FeelTuning.ShakeSeconds);
                float w = 2f * Mathf.PI * FeelTuning.ShakeHz * _shakeAge;
                return new Vector2(Mathf.Sin(w), Mathf.Cos(w * 1.3f)) * a;
            }
        }

        /// <summary>히트 스톱 한 틱을 쓴다. 멈춰야 하면 true.</summary>
        public bool ConsumeHitStop()
        {
            if (HitStopTicks <= 0)
            {
                return false;
            }

            HitStopTicks--;
            return true;
        }

        public void Handle(IReadOnlyList<CombatEvent> events, CombatSession combat, RoomView room, GameObject player)
        {
            for (int i = 0; i < events.Count; i++)
            {
                CombatEvent ev = events[i];
                if (ev.Type != CombatEventType.EnemyHit && ev.Type != CombatEventType.PlayerHurt)
                {
                    continue;
                }

                CombatEnemy e = combat.Find(ev.EnemyId);
                if (e == null)
                {
                    continue;
                }

                if (ev.Type == CombatEventType.EnemyHit)
                {
                    FeelSituation s = e.IsBoss ? FeelSituation.HitBoss : FeelSituation.HitNormal;
                    Play(s, room.EntityObject(e.Id), e.Alive ? FeelTuning.HitStopHit : FeelTuning.HitStopKill, FeelTuning.ShakeOther);
                }
                else
                {
                    bool slam = e.IsBoss && e.Attack == EnemyAttack.Slam;
                    FeelSituation s = !e.IsBoss ? FeelSituation.HurtByNormal : slam ? FeelSituation.HurtByBossSlam : FeelSituation.HurtByBossSlash;
                    Play(s, player, FeelTuning.HitStopHurt, slam ? FeelTuning.ShakeSlam : FeelTuning.ShakeOther);
                }
            }
        }

        private void Play(FeelSituation situation, GameObject target, int stopTicks, float shake)
        {
            if (StopsAllowed && FeelSetting.Get(situation, FeelEffect.HitStop))
            {
                HitStopTicks = Mathf.Max(HitStopTicks, stopTicks);
            }

            if (FeelSetting.Get(situation, FeelEffect.Shake))
            {
                _shakeAmplitude = ShakeOffset == Vector2.zero ? shake : Mathf.Max(_shakeAmplitude, shake);
                _shakeAge = 0f;
            }

            if (target == null)
            {
                return;
            }

            if (FeelSetting.Get(situation, FeelEffect.Flash))
            {
                StartFlash(target);
            }

            if (FeelSetting.Get(situation, FeelEffect.Knockback))
            {
                StartSquash(target.transform);
            }

            if (FeelSetting.Get(situation, FeelEffect.Shockwave))
            {
                StartWave(target.transform.localPosition);
            }
        }

        /// <summary>효과 시간을 dt만큼 진행하고 화면에 입힌다. 히트 스톱 중에는 흔들림만 흐른다. 적 자세를 맞춘 뒤에 부른다.</summary>
        public void Advance(float dt)
        {
            _shakeAge += dt;
            float step = HitStopTicks > 0 ? 0f : dt;

            for (int i = _flashes.Count - 1; i >= 0; i--)
            {
                _flashes[i].Left -= step;
                if (_flashes[i].Left <= 0f)
                {
                    Restore(_flashes[i]);
                    _flashes.RemoveAt(i);
                }
            }

            for (int i = _squashes.Count - 1; i >= 0; i--)
            {
                Squash q = _squashes[i];
                q.Left -= step;
                if (q.Target == null)
                {
                    _squashes.RemoveAt(i);
                    continue;
                }

                if (q.Left <= 0f)
                {
                    q.Target.localScale = q.BaseScale;
                    _squashes.RemoveAt(i);
                    continue;
                }

                // 앞뒤(맞는 방향)로 눌리고 옆으로 퍼졌다가 돌아온다.
                float r = Mathf.Lerp(1f, FeelTuning.SquashRatio, q.Left / FeelTuning.SquashSeconds);
                q.Target.localScale = Vector3.Scale(q.BaseScale, new Vector3(1f / r, 1f, r));
            }

            for (int i = 0; i < _waves.Count; i++)
            {
                Wave w = _waves[i];
                if (!w.Go.activeSelf)
                {
                    continue;
                }

                w.Age += step;
                float t = w.Age / FeelTuning.ShockwaveSeconds;
                if (t >= 1f)
                {
                    w.Go.SetActive(false);
                    continue;
                }

                Shape(w, t);
            }
        }

        /// <summary>진행 중인 효과를 모두 버리고 바꾼 값을 되돌린다(방 이동, 다시 시작).</summary>
        public void Clear()
        {
            for (int i = 0; i < _flashes.Count; i++)
            {
                Restore(_flashes[i]);
            }

            _flashes.Clear();
            for (int i = 0; i < _squashes.Count; i++)
            {
                if (_squashes[i].Target != null)
                {
                    _squashes[i].Target.localScale = _squashes[i].BaseScale;
                }
            }

            _squashes.Clear();
            for (int i = 0; i < _waves.Count; i++)
            {
                _waves[i].Go.SetActive(false);
            }

            HitStopTicks = 0;
            _shakeAmplitude = 0f;
        }

        private void StartFlash(GameObject target)
        {
            for (int i = 0; i < _flashes.Count; i++)
            {
                if (_flashes[i].Target == target)
                {
                    _flashes[i].Left = FeelTuning.FlashSeconds;
                    return;
                }
            }

            var flash = new Flash { Target = target, Left = FeelTuning.FlashSeconds };
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                var original = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original);
                Color c;
                if (original.HasColor(BaseColorId))
                {
                    c = original.GetColor(BaseColorId);
                }
                else if (renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(BaseColorId))
                {
                    c = renderer.sharedMaterial.GetColor(BaseColorId);
                }
                else
                {
                    continue;
                }

                Color bright = c * FeelTuning.FlashFactor;
                bright.a = c.a;
                renderer.GetPropertyBlock(_scratch);
                _scratch.SetColor(BaseColorId, bright);
                _scratch.SetColor(ColorId, bright);
                renderer.SetPropertyBlock(_scratch);
                flash.Renderers.Add(renderer);
                flash.Originals.Add(original);
            }

            _flashes.Add(flash);
        }

        private static void Restore(Flash flash)
        {
            for (int i = 0; i < flash.Renderers.Count; i++)
            {
                Renderer renderer = flash.Renderers[i];
                if (renderer != null)
                {
                    renderer.SetPropertyBlock(flash.Originals[i].isEmpty ? null : flash.Originals[i]);
                }
            }
        }

        private void StartSquash(Transform target)
        {
            for (int i = 0; i < _squashes.Count; i++)
            {
                if (_squashes[i].Target == target)
                {
                    _squashes[i].Left = FeelTuning.SquashSeconds;
                    return;
                }
            }

            _squashes.Add(new Squash { Target = target, BaseScale = target.localScale, Left = FeelTuning.SquashSeconds });
        }

        private void StartWave(Vector3 at)
        {
            Wave wave = null;
            for (int i = 0; i < _waves.Count && wave == null; i++)
            {
                if (!_waves[i].Go.activeSelf)
                {
                    wave = _waves[i];
                }
            }

            if (wave == null)
            {
                GameObject go = ArtManifest.Create(ArtManifest.FxShockwave, "shockwave", _root, Vector3.zero);
                ArtManifest.SetColor(go, UiTheme.Shockwave);
                wave = new Wave { Go = go, Mesh = go.GetComponent<MeshFilter>() };
                _waves.Add(wave);
            }

            wave.Age = 0f;
            wave.Go.transform.localPosition = new Vector3(at.x, FeelTuning.ShockwaveHeight, at.z);
            wave.Go.SetActive(true);
            Shape(wave, 0f);
        }

        /// <summary>진행률 t(0~1)에 맞춰 고리를 키우고 얇게 만든다.</summary>
        private static void Shape(Wave wave, float t)
        {
            float radius = Mathf.Lerp(0.2f, 1f, t) * FeelTuning.ShockwaveRadius;
            wave.Go.transform.localScale = new Vector3(radius, 1f, radius);
            wave.Mesh.sharedMesh = ArtManifest.RingMesh(Mathf.Min(ArtManifest.RingSteps - 1, (int)(t * ArtManifest.RingSteps)));
        }
    }
}
