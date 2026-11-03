using System.Collections;
using System.IO;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand (the user's report, 2026-11-03: a heavy oni's walk looks odd stepping onto the fallen door frame): a Breaker walks
    /// straight across the fallen frame; every 0.05 s the body's height, speeds and the locomotion weights are logged, and every
    /// 0.2 s a side view is shot (needs graphics; folder in HIDENSEEK_SHOTS).
    /// </summary>
    [Explicit("diagnostic with screenshots; run by name")]
    public class FallenFrameWalkShotsTests : GrabArenaTests
    {
        [TearDown]
        public void FrameShotsTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
        }

        private static void Render(Camera camera, string file)
        {
            RenderTexture target = new RenderTexture(640, 560, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(640, 560, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 640, 560), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BreakerWalksAcrossTheFallenFrame()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 639292250058305580UL;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            yield return Seconds(0.3f);
            rig.Observer.Cycle();
            OniController oni = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                o.HoldOff(600f);
                if (o.Archetype == OniArchetype.Breaker) oni = o;
                else o.gameObject.SetActive(false);
            }

            GameObject breach = GameObject.Find("BreachedWallOpening");
            Assert.IsNotNull(breach, "setup: this seed has a breached doorway");
            Vector3 n = breach.transform.forward; n.y = 0f; n.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, n);
            Vector3 mid = breach.transform.position; mid.y = 0f;
            HeavyOniCharacterView view = oni.GetComponentInChildren<HeavyOniCharacterView>();
            Animator animator = oni.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), leftShin = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), rightShin = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            // Knee bend: 0 with the leg straight, the angle between thigh and shin otherwise.
            float Knee(Transform thigh, Transform shin, Transform foot) => Vector3.Angle(shin.position - thigh.position, foot.position - shin.position);
            Camera camera = new GameObject("FrameShotCamera").AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 45f;
            camera.cullingMask = ~0;
            OniFootPlacement placement = animator.GetComponent<OniFootPlacement>();

            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 dir = n * sign;
                Vector3 start = mid - dir * 4f;
                oni.ScriptedPress = Vector3.zero;
                oni.ScriptedFacing = dir;
                oni.transform.rotation = Quaternion.LookRotation(dir);
                oni.MoveTo(start + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
                oni.Rigid.linearVelocity = Vector3.zero;
                Physics.SyncTransforms();
                yield return Seconds(0.5f);
                oni.ScriptedPress = dir * oni.PatrolSpeed;
                var log = new StringBuilder($"FRAMEWALK side {sign}");
                float t0 = Time.time, nextLog = 0f, nextShot = 0f;
                int shot = 0;
                while (Time.time - t0 < 4.5f)
                {
                    yield return null;
                    float t = Time.time - t0;
                    if (t >= nextLog)
                    {
                        nextLog += 0.05f;
                        Vector3 v = oni.Rigid.linearVelocity;
                        Vector3 local = oni.transform.InverseTransformDirection(new Vector3(v.x, 0f, v.z));
                        float feet = oni.PhysicalPosition.y - oni.CurrentHeight * 0.5f;
                        OniLocomotion.Weights w = view.LastMix;
                        log.Append($"\n t {t:F2} along {Vector3.Dot(oni.PhysicalPosition - mid, dir):F2} feet {feet:F2} vy {v.y:F2} right {local.x:F2} fwd {local.z:F2} " +
                                   $"idle {w.Idle:F2} walk {w.Walk:F2} run {w.Run:F2} sideR {w.SideRight:F2} sideL {w.SideLeft:F2} back {w.WalkBack:F2} rate {animator.GetFloat("LocoRate"):F2} " +
                                   $"kneeL {Knee(leftThigh, leftShin, leftFoot):F0} kneeR {Knee(rightThigh, rightShin, rightFoot):F0} footL {leftFoot.position.y - feet:F2} footR {rightFoot.position.y - feet:F2} groundL {(placement != null ? placement.LeftDelta : 0f):F2} groundR {(placement != null ? placement.RightDelta : 0f):F2} sink {(placement != null ? placement.Sink : 0f):F2}");
                    }

                    float alongNow = Vector3.Dot(oni.PhysicalPosition - mid, dir);
                    if (t >= nextShot && alongNow > 0.2f && shot < 12)
                    {
                        nextShot = t + 0.15f;
                        Vector3 p = oni.PhysicalPosition;
                        camera.transform.position = new Vector3(p.x, 0f, p.z) - dir * 2.6f + side * 2.2f + Vector3.up * 1.3f;
                        camera.transform.LookAt(new Vector3(p.x, 0.5f, p.z));
                        Render(camera, Path.Combine(folder, $"framewalk_{(sign > 0 ? "a" : "b")}_{shot:00}.png"));
                        log.Append($"\n SHOT {shot:00} at t {t:F2} kneeL {Knee(leftThigh, leftShin, leftFoot):F0} kneeR {Knee(rightThigh, rightShin, rightFoot):F0} sink {(placement != null ? placement.Sink : 0f):F2}");
                        shot++;
                    }
                }

                Debug.Log(log.ToString());
            }

            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            Object.Destroy(camera.gameObject);
        }
    }
}
