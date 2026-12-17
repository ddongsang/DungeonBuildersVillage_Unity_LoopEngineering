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
            // 적중 깜빡임과 예고 자세: 코드 효과(크기 맥동, 예고 중 살짝 기울임) [임시].
            float pulse = e.FlashTicks > 0 ? 1.18f : 1f;
            t.Go.transform.localScale = t.BaseScale * pulse;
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

        private void SyncTelegraph(CombatEnemy e)
        {
            GameObject marker;
            _telegraphs.TryGetValue(e.Id, out marker);
            bool show = e.Alive && e.State == EnemyState.Telegraph;
            if (!show)
            {
                if (marker != null)
                {
                    marker.SetActive(false);
                }

                return;
            }

            if (marker == null)
            {
                marker = ArtManifest.Create(ArtManifest.MarkerSelection, "telegraph " + e.Id, _fx, Vector3.zero);
                ArtManifest.MultiplyColor(marker, UiTheme.TelegraphTint); // 바닥 원판을 붉게 물들여 예고 범위로 쓴다(코드 효과)
                _telegraphs[e.Id] = marker;
            }

            marker.SetActive(true);
            Vector3 center = PlayBootstrap.UnitsToWorld(e.X, e.Y);
            if (e.Attack == EnemyAttack.Slam)
            {
                float d = 2f * CombatTuning.BossSlamRadius / PlayTuning.CellUnits;
                marker.transform.localScale = new Vector3(d, 0.02f, d);
                marker.transform.localRotation = Quaternion.identity;
                marker.transform.localPosition = new Vector3(center.x, 0.03f, center.z);
                return;
            }

            int reach = e.IsBoss ? CombatTuning.BossSlashReach : CombatTuning.EnemyStrikeReach;
            int half = e.IsBoss ? CombatTuning.BossSlashHalfWidth : CombatTuning.EnemyStrikeHalfWidth;
            float len = (float)reach / PlayTuning.CellUnits;
            Vector3 dir = new Vector3(e.FaceX, 0f, -e.FaceY).normalized;
            marker.transform.localScale = new Vector3(2f * half / PlayTuning.CellUnits, 0.02f, len);
            marker.transform.localRotation = Quaternion.Euler(0f, YawOf(e.FaceX, e.FaceY), 0f);
            Vector3 p = center + dir * (len * 0.5f);
            marker.transform.localPosition = new Vector3(p.x, 0.03f, p.z);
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
