using System.Collections.Generic;
using DBV.Core.Dungeon.Combat;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 맞는 순간의 효과(docs/specs/_archive/m6-7-combat-feel.md §4.2): 히트 스톱, 흰 반짝임, 눌림, 화면 흔들림, 쇼크웨이브.
    /// 전투 이벤트만 읽고 규칙은 없다. 어떤 효과를 낼지는 FeelSetting이 정한다. 시간은 호출한 쪽이 넘긴다.
    /// </summary>
    public sealed class CombatFeel
    {
        /// <summary>
        /// 한 오브젝트의 색 덧입히기. 흰 반짝(맞은 순간)과 몸 신호(공격 예고 동안 붉게 맥동)가 같은 원래 색을 나눠 쓰므로
        /// 한 곳에서 합쳐 칠하고, 둘 다 끝나면 원래 블록으로 되돌린다.
        /// </summary>
        private sealed class Tint
        {
            public GameObject Target;
            public float FlashLeft;
            public bool Body;
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<MaterialPropertyBlock> Originals = new List<MaterialPropertyBlock>();
            public readonly List<Color> Bases = new List<Color>();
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

        private sealed class Shard
        {
            public GameObject Go;
            public Vector3 Start;
            public Vector3 Direction;
            public float Age;
        }

        private sealed class Sinking
        {
            public Transform Target;
            public Vector3 BaseScale;
            public Vector3 BasePosition;
        }

        /// <summary>조각이 튀는 방향(고정). 일반 적은 하나 걸러 쓴다.</summary>
        private static readonly Vector2[] ShardDirections =
        {
            new Vector2(1f, 0f), new Vector2(0.87f, 0.5f), new Vector2(0.5f, 0.87f), new Vector2(0f, 1f), new Vector2(-0.5f, 0.87f),
            new Vector2(-0.87f, 0.5f), new Vector2(-1f, 0f), new Vector2(-0.87f, -0.5f), new Vector2(-0.5f, -0.87f), new Vector2(0f, -1f),
            new Vector2(0.5f, -0.87f), new Vector2(0.87f, -0.5f)
        };

        private readonly List<Shard> _shards = new List<Shard>();
        private readonly List<Sinking> _sinking = new List<Sinking>();
        private readonly VillageFloaters _numbers;
        private float _time;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly Transform _root;
        private readonly List<Tint> _tints = new List<Tint>();
        private readonly List<Squash> _squashes = new List<Squash>();
        private readonly List<Wave> _waves = new List<Wave>();
        private readonly MaterialPropertyBlock _scratch = new MaterialPropertyBlock();
        private float _shakeAmplitude;
        private float _shakeAge;

        public CombatFeel(Transform parent)
        {
            _root = new GameObject("CombatFeel").transform;
            _root.SetParent(parent, false);
            _numbers = new VillageFloaters(_root, FeelTuning.NumberSeconds, FeelTuning.NumberRise, FeelTuning.NumberScale);
        }

        /// <summary>떠 있는 피해 숫자 수.</summary>
        public int NumberCount { get { return _numbers.Count; } }

        /// <summary>i번째(가장 오래된 것이 0) 피해 숫자.</summary>
        public string NumberAt(int index)
        {
            return _numbers.TextAt(index);
        }

        public int ShardCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _shards.Count; i++)
                {
                    if (_shards[i].Go.activeSelf)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        /// <summary>쓰러진 적을 줄이며 가라앉힌다. remaining은 1(시작)에서 0(사라짐)까지.</summary>
        public void Sink(GameObject target, float remaining)
        {
            if (target == null)
            {
                return;
            }

            Sinking s = null;
            for (int i = 0; i < _sinking.Count && s == null; i++)
            {
                if (_sinking[i].Target == target.transform)
                {
                    s = _sinking[i];
                }
            }

            if (s == null)
            {
                s = new Sinking { Target = target.transform, BaseScale = target.transform.localScale, BasePosition = target.transform.localPosition };
                _sinking.Add(s);
            }

            s.Target.localScale = s.BaseScale * remaining;
            s.Target.localPosition = s.BasePosition + new Vector3(0f, -FeelTuning.SinkDepth * (1f - remaining), 0f);
        }

        /// <summary>남은 히트 스톱 틱.</summary>
        public int HitStopTicks { get; private set; }

        /// <summary>
        /// 입력 경로(PlayBootstrap.Tick())에서 돌리는 중인가. 직접 틱을 넣는 경로(시험, DrivePath)는 히트 스톱을 걸지 않는다.
        /// </summary>
        public bool StopsAllowed { get; set; }

        /// <summary>흰 반짝이 진행 중인 오브젝트 수.</summary>
        public int FlashCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _tints.Count; i++)
                {
                    if (_tints[i].FlashLeft > 0f)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        /// <summary>몸 신호가 켜진 오브젝트 수(시험용).</summary>
        public int BodySignalCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _tints.Count; i++)
                {
                    if (_tints[i].Body)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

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

        /// <summary>플레이어가 마지막으로 맞은 상황(지금의 무적 깜빡임이 어느 행을 따르는지).</summary>
        public FeelSituation LastHurt { get; private set; } = FeelSituation.HurtByNormal;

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
                    GameObject enemy = room.EntityObject(e.Id);
                    Play(s, enemy, e.Alive ? FeelTuning.HitStopHit : FeelTuning.HitStopKill, FeelTuning.ShakeOther);
                    if (enemy != null)
                    {
                        Number(enemy.transform.localPosition, ev.Amount, UiTheme.DamageToEnemy);
                        if (!e.Alive)
                        {
                            Burst(enemy.transform.localPosition, e.IsBoss);
                        }
                    }
                }
                else
                {
                    bool slam = e.IsBoss && e.Attack == EnemyAttack.Slam;
                    FeelSituation s = !e.IsBoss ? FeelSituation.HurtByNormal : slam ? FeelSituation.HurtByBossSlam : FeelSituation.HurtByBossSlash;
                    LastHurt = s;
                    Play(s, player, FeelTuning.HitStopHurt, slam ? FeelTuning.ShakeSlam : FeelTuning.ShakeOther);
                    if (player != null)
                    {
                        Number(player.transform.localPosition, ev.Amount, UiTheme.DamageToPlayer);
                    }
                }
            }
        }

        private void Number(Vector3 at, int amount, Color color)
        {
            _numbers.Spawn(new Vector3(at.x, FeelTuning.NumberHeight, at.z), amount.ToString(), color, _time);
        }

        private void Burst(Vector3 at, bool boss)
        {
            int count = boss ? FeelTuning.ShardsBoss : FeelTuning.ShardsNormal;
            int stride = ShardDirections.Length / count;
            for (int i = 0; i < count; i++)
            {
                Shard shard = null;
                for (int j = 0; j < _shards.Count && shard == null; j++)
                {
                    if (!_shards[j].Go.activeSelf)
                    {
                        shard = _shards[j];
                    }
                }

                if (shard == null)
                {
                    GameObject go = ArtManifest.Create(ArtManifest.FxShard, "shard", _root, Vector3.zero);
                    ArtManifest.SetColor(go, UiTheme.Shard);
                    shard = new Shard { Go = go };
                    _shards.Add(shard);
                }

                Vector2 d = ShardDirections[i * stride];
                shard.Start = new Vector3(at.x, 0.4f, at.z);
                shard.Direction = new Vector3(d.x, 0f, d.y);
                shard.Age = 0f;
                shard.Go.transform.localPosition = shard.Start;
                shard.Go.SetActive(true);
            }
        }

        private void Play(FeelSituation situation, GameObject target, int stopTicks, float shake)
        {
            if (StopsAllowed && FeelSetting.Get(situation, FeelEffect.HitStop))
            {
                HitStopTicks = Mathf.Max(HitStopTicks, stopTicks * FeelSetting.HitStopScale);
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

            for (int i = _tints.Count - 1; i >= 0; i--)
            {
                Tint tint = _tints[i];
                tint.FlashLeft = Mathf.Max(0f, tint.FlashLeft - step);
                if (tint.FlashLeft <= 0f && !tint.Body)
                {
                    Restore(tint);
                    _tints.RemoveAt(i);
                }
                else
                {
                    Paint(tint);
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

            _time += step;
            _numbers.Tick(_time);
            for (int i = 0; i < _shards.Count; i++)
            {
                Shard shard = _shards[i];
                if (!shard.Go.activeSelf)
                {
                    continue;
                }

                shard.Age += step;
                float t = shard.Age / FeelTuning.ShardSeconds;
                if (t >= 1f)
                {
                    shard.Go.SetActive(false);
                    continue;
                }

                shard.Go.transform.localPosition = shard.Start + shard.Direction * (FeelTuning.ShardDistance * t)
                    + new Vector3(0f, FeelTuning.ShardArc * 4f * t * (1f - t), 0f);
            }
        }

        /// <summary>진행 중인 효과를 모두 버리고 바꾼 값을 되돌린다(방 이동, 다시 시작).</summary>
        public void Clear()
        {
            for (int i = 0; i < _tints.Count; i++)
            {
                Restore(_tints[i]);
            }

            _tints.Clear();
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

            for (int i = 0; i < _shards.Count; i++)
            {
                _shards[i].Go.SetActive(false);
            }

            for (int i = 0; i < _sinking.Count; i++)
            {
                if (_sinking[i].Target != null)
                {
                    _sinking[i].Target.localScale = _sinking[i].BaseScale;
                    _sinking[i].Target.localPosition = _sinking[i].BasePosition;
                }
            }

            _sinking.Clear();
            _numbers.Clear();
            HitStopTicks = 0;
            _shakeAmplitude = 0f;
        }

        private void StartFlash(GameObject target)
        {
            Tint tint = TintOf(target);
            tint.FlashLeft = FeelTuning.FlashSeconds;
            Paint(tint);
        }

        /// <summary>
        /// 공격 예고 동안 몸을 붉게 맥동시킨다(몸 신호, docs/specs/_archive/m6-7-combat-feel.md §4.1). 바닥 표시를 끈 공격도 읽히게 한다.
        /// 켜져 있는 동안 매 프레임 불러도 된다.
        /// </summary>
        public void SetBodySignal(GameObject target, bool on)
        {
            if (target == null)
            {
                return;
            }

            if (on)
            {
                Tint tint = TintOf(target);
                tint.Body = true;
                return;
            }

            for (int i = 0; i < _tints.Count; i++)
            {
                if (_tints[i].Target == target)
                {
                    _tints[i].Body = false;
                    return;
                }
            }
        }

        private Tint TintOf(GameObject target)
        {
            for (int i = 0; i < _tints.Count; i++)
            {
                if (_tints[i].Target == target)
                {
                    return _tints[i];
                }
            }

            var tint = new Tint { Target = target };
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

                tint.Renderers.Add(renderer);
                tint.Originals.Add(original);
                tint.Bases.Add(c);
            }

            _tints.Add(tint);
            return tint;
        }

        /// <summary>흰 반짝이 있으면 그것을, 없으면 몸 신호의 맥동을 원래 색에 곱해 칠한다.</summary>
        private void Paint(Tint tint)
        {
            for (int i = 0; i < tint.Renderers.Count; i++)
            {
                Renderer renderer = tint.Renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Color c = tint.Bases[i];
                Color painted = c;
                if (tint.FlashLeft > 0f)
                {
                    painted = c * FeelTuning.FlashFactor;
                }
                else if (tint.Body)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2f * Mathf.PI * FeelTuning.BodySignalHz);
                    painted = c * Color.Lerp(Color.white, UiTheme.TelegraphBody, pulse);
                }

                painted.a = c.a;
                renderer.GetPropertyBlock(_scratch);
                _scratch.SetColor(BaseColorId, painted);
                _scratch.SetColor(ColorId, painted);
                renderer.SetPropertyBlock(_scratch);
            }
        }

        private static void Restore(Tint tint)
        {
            for (int i = 0; i < tint.Renderers.Count; i++)
            {
                Renderer renderer = tint.Renderers[i];
                if (renderer != null)
                {
                    renderer.SetPropertyBlock(tint.Originals[i].isEmpty ? null : tint.Originals[i]);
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
