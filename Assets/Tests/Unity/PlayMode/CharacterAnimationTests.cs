using System.Collections;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DBV.Unity.PlayTests
{
    /// <summary>
    /// docs/specs/_archive/combat-and-look.md §4.5: 실제 카탈로그의 캐릭터 모델에 Rig_Medium 동작이 붙어 뼈가 움직이는가.
    /// 붙지 않으면(리깅 불일치) 이 시험이 실패하고 코드 효과로 대신하라는 신호다.
    /// </summary>
    public class CharacterAnimationTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                ViewObjects.Dispose(_root);
            }
        }

        private static Transform FirstBone(GameObject go)
        {
            SkinnedMeshRenderer skin = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(skin, "the real catalog gives a skinned character");
            Transform best = null;
            foreach (Transform bone in skin.bones)
            {
                if (bone != null && bone.name.ToLowerInvariant().Contains("arm"))
                {
                    return bone;
                }

                best = best ?? bone;
            }

            return best;
        }

        private static float MaxBoneChange(Transform[] bones, Quaternion[] before)
        {
            float max = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    max = Mathf.Max(max, Quaternion.Angle(before[i], bones[i].localRotation));
                }
            }

            return max;
        }

        [UnityTest]
        public IEnumerator Knight_Walks_AndTheBonesMove()
        {
            _root = new GameObject("TestAnim");
            GameObject knight = ArtManifest.Create(ArtManifest.Player, "Player", _root.transform, Vector3.zero);
            Assert.IsNotNull(FirstBone(knight));
            CharacterAnimator anim = CharacterAnimator.Attach(knight);
            Assert.IsNotNull(anim, "clips are in the catalog and the model has a skinned mesh");
            Transform[] bones = knight.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            var before = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                before[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            }

            anim.Request(CharacterAnimator.Pose.Walk);
            for (int i = 0; i < 20; i++)
            {
                anim.Advance(0.03f);
                yield return null;
            }

            Assert.AreEqual(CharacterAnimator.Pose.Walk, anim.Current);
            Assert.Greater(MaxBoneChange(bones, before), 2f, "the walk clip binds to the knight's rig");
        }

        [UnityTest]
        public IEnumerator OneShots_FollowPriority()
        {
            _root = new GameObject("TestAnim");
            GameObject knight = ArtManifest.Create(ArtManifest.Player, "Player", _root.transform, Vector3.zero);
            CharacterAnimator anim = CharacterAnimator.Attach(knight);
            Assert.IsNotNull(anim);
            yield return null;
            anim.Request(CharacterAnimator.Pose.Attack, true);
            anim.Request(CharacterAnimator.Pose.Walk);
            Assert.AreEqual(CharacterAnimator.Pose.Attack, anim.Current, "walking does not cut the swing");
            anim.Request(CharacterAnimator.Pose.Hit, true);
            Assert.AreEqual(CharacterAnimator.Pose.Hit, anim.Current, "a hit outranks the swing");
            anim.Advance(CharacterAnimator.HitSeconds + 0.01f);
            Assert.IsTrue(anim.OneShotDone);
            anim.Request(CharacterAnimator.Pose.Death);
            anim.Request(CharacterAnimator.Pose.Idle);
            Assert.AreEqual(CharacterAnimator.Pose.Death, anim.Current, "stays down until restarted");
            anim.Request(CharacterAnimator.Pose.Idle, true);
            Assert.AreEqual(CharacterAnimator.Pose.Idle, anim.Current);
        }

        [UnityTest]
        public IEnumerator PlayScreen_TurnsOnSunShadows_AndAnimatesThePlayer()
        {
            _root = new GameObject("TestPlay");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            const string Json = "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                                "{\"id\":\"r1\",\"size\":{\"w\":6,\"h\":3},\"tiles\":[\"######\",\"#....#\",\"######\"],\"entities\":[]}]," +
                                "\"links\":[],\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r1\",\"pos\":[4,1],\"type\":\"exit\"}}";
            Assert.IsTrue(b.Initialize(Json, null));
            yield return null;
            Assert.AreEqual(LightShadows.Soft, b.SunLight.shadows);
            Assert.IsNotNull(b.PlayerAnimator);
            b.Tick(1, 0, false);
            b.Pump(0.02f);
            Assert.AreEqual(CharacterAnimator.Pose.Walk, b.PlayerAnimator.Current);
            b.Tick(0, 0, true);
            b.Pump(0.02f);
            Assert.AreEqual(CharacterAnimator.Pose.Attack, b.PlayerAnimator.Current);
        }

        [UnityTest]
        public IEnumerator PlayScreen_TurnsOnFxaa_AndColorGrade()
        {
            _root = new GameObject("TestPlay");
            PlayBootstrap b = _root.AddComponent<PlayBootstrap>();
            b.AutoTick = false;
            const string Json = "{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"t\",\"author\":{\"id\":\"u\",\"name\":\"u\"},\"rooms\":[" +
                                "{\"id\":\"r1\",\"size\":{\"w\":6,\"h\":3},\"tiles\":[\"######\",\"#....#\",\"######\"],\"entities\":[]}]," +
                                "\"links\":[],\"start\":{\"room\":\"r1\",\"pos\":[1,1]},\"goal\":{\"room\":\"r1\",\"pos\":[4,1],\"type\":\"exit\"}}";
            Assert.IsTrue(b.Initialize(Json, null));
            yield return null;
            Assert.IsNotNull(b.ViewCamera);
            Assert.IsTrue(b.CameraUsesFxaa, "camera FXAA and post-processing (docs/specs/_archive/combat-and-look.md §4.5)");
            Assert.IsTrue(b.ColorGradeActive, "global color-grade volume");
        }
    }
}
