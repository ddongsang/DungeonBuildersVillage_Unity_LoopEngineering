using System.Collections.Generic;
using DBV.Core.Dungeon.Combat;
using DBV.Core.Dungeon.Play;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 전투 계층을 화면에 옮긴다 (docs/specs/_archive/combat-and-look.md §4.2, §4.5). 규칙은 없다: CombatSession의 위치/상태를 그대로 그린다.
    /// 적 오브젝트는 RoomView가 만든 엔티티 오브젝트를 움직이고, 예고 범위와 보스 징표는 따로 만든다(RoomView.ObjectCount에 세지 않는다).
    /// </summary>
    public sealed class CombatView
    {
        private sealed class Tracked
        {
            public GameObject Go;
            public Vector3 Offset;
            public Quaternion BaseRotation;
            public Vector3 BaseScale;
            public CharacterAnimator Anim;
            public int LastHp;
            public EnemyState LastState;
        }

        private readonly Transform _fx;
        private readonly Dictionary<string, Tracked> _tracked = new Dictionary<string, Tracked>();
        private readonly Dictionary<string, GameObject> _telegraphs = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _tokens = new Dictionary<string, GameObject>();
        private string _roomId;

        public CombatView(Transform parent)
        {
            _fx = new GameObject("CombatFx").transform;
            _fx.SetParent(parent, false);
        }

        /// <summary>보이는 예고 표시 수(시험용).</summary>
        public int TelegraphCount
        {
            get
            {
                int n = 0;
                foreach (GameObject go in _telegraphs.Values)
                {
                    if (go.activeSelf)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        /// <summary>보이는 보스 징표 수(시험용).</summary>
        public int TokenCount { get { return _tokens.Count; } }

        public GameObject TokenObject(string bossId)
        {
            GameObject go;
            return _tokens.TryGetValue(bossId, out go) ? go : null;
        }

        /// <summary>방을 새로 그렸다(RoomView.Build 직후): 따라다니던 오브젝트와 효과를 모두 버린다.</summary>
        public void Rebuild(string roomId)
        {
            _roomId = roomId;
            _tracked.Clear();
            foreach (GameObject go in _telegraphs.Values)
            {
                Dispose(go);
            }

            foreach (GameObject go in _tokens.Values)
            {
                Dispose(go);
            }

            _telegraphs.Clear();
            _telegraphParts.Clear();
            _tokens.Clear();
        }

        /// <summary>전투 상태를 화면에 맞춘다(매 프레임).</summary>
        public void Sync(RoomView room, CombatSession combat, float dt)
        {
            if (room == null || combat == null)
            {
                return;
            }

            if (room.RoomId != _roomId)
            {
                Rebuild(room.RoomId);
            }

            IReadOnlyList<CombatEnemy> enemies = combat.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                CombatEnemy e = enemies[i];
                if (e.RoomId != _roomId)
                {
                    continue;
                }

                SyncEnemy(room, e, dt);
                SyncTelegraph(e);
                SyncToken(e);
            }
        }

        private void SyncEnemy(RoomView room, CombatEnemy e, float dt)
        {
            Tracked t;
            if (!_tracked.TryGetValue(e.Id, out t))
            {
                GameObject go = room.EntityObject(e.Id);
                if (go == null)
                {
                    return;
                }

                t = new Tracked
                {
                    Go = go,
                    Offset = go.transform.localPosition - RoomLayout.CellToWorld(e.SpawnX, e.SpawnY),
                    BaseRotation = go.transform.localRotation,
                    BaseScale = go.transform.localScale,
                    Anim = CharacterAnimator.Attach(go),
                    LastHp = e.Hp,
                    LastState = e.State
                };
                _tracked[e.Id] = t;
            }

            if (t.Go == null)
            {
                return;
            }

            SyncPose(t, e, dt);
            if (!e.Alive)
            {
                if (t.Anim == null)
                {
                    // 동작이 없으면 쓰러짐을 코드 효과(옆으로 눕힘)로 대신한다.
                    t.Go.transform.localRotation = Quaternion.Euler(0f, YawOf(e.FaceX, e.FaceY), 80f) * t.BaseRotation;
                }

                return;
            }

            t.Go.transform.localPosition = PlayBootstrap.UnitsToWorld(e.X, e.Y) + t.Offset;
            t.Go.transform.localRotation = Quaternion.Euler(0f, YawOf(e.FaceX, e.FaceY), 0f) * t.BaseRotation;
            // 예고 자세: 코드 효과(예고 중 살짝 기울임) [임시]. 적중 효과는 CombatFeel이 이 크기 위에 덧입힌다.
            t.Go.transform.localScale = t.BaseScale;
            if (e.State == EnemyState.Telegraph)
            {
                t.Go.transform.localRotation = t.Go.transform.localRotation * Quaternion.Euler(-12f, 0f, 0f);
            }
        }

        /// <summary>적의 자세: 쓰러짐 > 피격(체력이 줄었을 때) > 공격(타격을 시작했을 때) > 걷기/대기.</summary>
        private static void SyncPose(Tracked t, CombatEnemy e, float dt)
        {
            if (t.Anim != null)
            {
                if (!e.Alive)
                {
                    t.Anim.Request(CharacterAnimator.Pose.Death);
                }
                else
                {
                    if (e.Hp < t.LastHp)
                    {
                        t.Anim.Request(CharacterAnimator.Pose.Hit, true);
                    }
                    else if (e.Hp > t.LastHp)
                    {
                        t.Anim.Request(CharacterAnimator.Pose.Idle, true); // 방에 다시 들어와 되살아남
                    }

                    if (e.State == EnemyState.Strike && t.LastState != EnemyState.Strike)
                    {
                        t.Anim.Request(CharacterAnimator.Pose.Attack, true);
                    }

                    if (t.Anim.OneShotDone)
                    {
                        t.Anim.Request(e.Walking ? CharacterAnimator.Pose.Walk : CharacterAnimator.Pose.Idle);
                    }
                }

                t.Anim.Advance(dt);
            }

            t.LastHp = e.Hp;
            t.LastState = e.State;
        }

        /// <summary>적 오브젝트의 동작(시험용). 동작이 붙지 않았으면 null.</summary>
        public CharacterAnimator AnimatorOf(string enemyId)
        {
            Tracked t;
            return _tracked.TryGetValue(enemyId, out t) ? t.Anim : null;
        }

        /// <summary>[임시] 예고 표시의 테두리 두께(칸).</summary>
        public const float RimCells = 0.07f;

        private sealed class Telegraph
        {
            public Transform Rim;
            public Transform Base;
            public Transform Fill;
            public bool Disc;
            public bool Struck;
        }

        private readonly Dictionary<string, Telegraph> _telegraphParts = new Dictionary<string, Telegraph>();

        /// <summary>적의 예고 표시(시험용). 자식 rim/base/fill. 만든 적이 없으면 null.</summary>
        public GameObject TelegraphObject(string enemyId)
        {
            GameObject go;
            return _telegraphs.TryGetValue(enemyId, out go) ? go : null;
        }

        /// <summary>
        /// 예고 표시(docs/specs/_archive/m6-7-combat-feel.md §4.1): 판정 모양(앞 베기는 직사각형, 내려찍기는 원)의 테두리와 바탕 위에
        /// 채움이 적에서 바깥으로 자라 타격 시점에 가득 찬다. 타격 중에는 전체를 밝게 칠한다.
        /// </summary>
        private void SyncTelegraph(CombatEnemy e)
        {
            GameObject marker;
            _telegraphs.TryGetValue(e.Id, out marker);
            bool strike = e.State == EnemyState.Strike;
            FeelMarker kind = !e.IsBoss ? FeelMarker.NormalSlash : e.Attack == EnemyAttack.Slam ? FeelMarker.BossSlam : FeelMarker.BossSlash;
            if (!e.Alive || (e.State != EnemyState.Telegraph && !strike) || !FeelSetting.GetMarker(kind))
            {
                if (marker != null)
                {
                    marker.SetActive(false);
                }

                return;
            }

            bool disc = e.Attack == EnemyAttack.Slam;
            Telegraph parts;
            _telegraphParts.TryGetValue(e.Id, out parts);
            if (marker == null || parts == null || parts.Disc != disc)
            {
                Dispose(marker);
                marker = new GameObject("telegraph " + e.Id);
                marker.transform.SetParent(_fx, false);
                string art = disc ? ArtManifest.FxTelegraphDisc : ArtManifest.FxTelegraphBox;
                parts = new Telegraph
                {
                    Disc = disc,
                    Rim = Layer(art, "rim", marker.transform, UiTheme.TelegraphRim),
                    Base = Layer(art, "base", marker.transform, UiTheme.TelegraphBase),
                    Fill = Layer(art, "fill", marker.transform, UiTheme.TelegraphFill)
                };
                _telegraphs[e.Id] = marker;
                _telegraphParts[e.Id] = parts;
            }

            marker.SetActive(true);
            if (parts.Struck != strike)
            {
                parts.Struck = strike;
                ArtManifest.SetColor(parts.Rim.gameObject, strike ? UiTheme.TelegraphStrike : UiTheme.TelegraphRim);
                ArtManifest.SetColor(parts.Fill.gameObject, strike ? UiTheme.TelegraphStrike : UiTheme.TelegraphFill);
            }

            Vector3 center = PlayBootstrap.UnitsToWorld(e.X, e.Y);
            marker.transform.localPosition = new Vector3(center.x, 0.03f, center.z);
            float p = strike ? 1f : Mathf.Clamp01(1f - (float)e.StateTicks / TelegraphTicks(e));
            if (disc)
            {
                float d = 2f * CombatTuning.BossSlamRadius / PlayTuning.CellUnits;
                float inner = d - 2f * RimCells;
                marker.transform.localRotation = Quaternion.identity;
                Shape(parts.Rim, d, d, 0f, 0f);
                Shape(parts.Base, inner, inner, 0f, 0.004f);
                Shape(parts.Fill, inner * p, inner * p, 0f, 0.008f);
                return;
            }

            int reach = e.IsBoss ? CombatTuning.BossSlashReach : CombatTuning.EnemyStrikeReach;
            int half = e.IsBoss ? CombatTuning.BossSlashHalfWidth : CombatTuning.EnemyStrikeHalfWidth;
            float len = (float)reach / PlayTuning.CellUnits;
            float width = 2f * half / PlayTuning.CellUnits;
            float innerW = width - 2f * RimCells;
            float innerL = len - 2f * RimCells;
            marker.transform.localRotation = Quaternion.Euler(0f, YawOf(e.FaceX, e.FaceY), 0f);
            Shape(parts.Rim, width, len, len * 0.5f, 0f);
            Shape(parts.Base, innerW, innerL, len * 0.5f, 0.004f);
            Shape(parts.Fill, innerW, innerL * p, RimCells + innerL * p * 0.5f, 0.008f);
        }

        private static int TelegraphTicks(CombatEnemy e)
        {
            if (!e.IsBoss)
            {
                return CombatTuning.EnemyTelegraphTicks;
            }

            return e.Attack == EnemyAttack.Slam ? CombatTuning.BossSlamTelegraphTicks : CombatTuning.BossSlashTelegraphTicks;
        }

        private static Transform Layer(string art, string name, Transform parent, Color color)
        {
            GameObject go = ArtManifest.Create(art, name, parent, Vector3.zero);
            ArtManifest.SetColor(go, color);
            return go.transform;
        }

        private static void Shape(Transform t, float width, float length, float forward, float height)
        {
            t.localScale = new Vector3(width, t.localScale.y, length);
            t.localPosition = new Vector3(0f, height, forward);
        }

        private void SyncToken(CombatEnemy e)
        {
            GameObject token;
            bool has = _tokens.TryGetValue(e.Id, out token);
            if (e.IsBoss && e.TokenVisible)
            {
                if (!has)
                {
                    _tokens[e.Id] = ArtManifest.Create(ArtManifest.MarkerBossToken, "token " + e.Id, _fx, RoomLayout.CellToWorld(e.SpawnX, e.SpawnY));
                }
            }
            else if (has)
            {
                _tokens.Remove(e.Id);
                Dispose(token);
            }
        }

        /// <summary>그리드 방향(-1..1, +y 아래)을 월드 요(도)로. 모델의 앞은 +z(그리드 위쪽 화면 기준 북쪽)다.</summary>
        public static float YawOf(int fx, int fy)
        {
            if (fx == 0 && fy == 0)
            {
                return 180f;
            }

            return Mathf.Atan2(fx, -fy) * Mathf.Rad2Deg;
        }

        private static void Dispose(GameObject go)
        {
            if (go != null)
            {
                go.transform.SetParent(null);
                ViewObjects.Dispose(go);
            }
        }
    }
}
