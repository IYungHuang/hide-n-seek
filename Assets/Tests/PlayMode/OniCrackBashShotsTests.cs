using System.Collections;
using System.IO;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand (Task 5b): a Breaker, a Standard and a Stalker stand at a cracked wall and bash it; the test measures how far the fist or toe
    /// reaches ahead of the body at the clip's contact moment (baked skin near the hand or foot, in the oni's frame, against the wall's face)
    /// and renders the wind-up, the contact and the recovery from the side and from the front corner to PNG files (needs a graphics device,
    /// so no -nographics; folder in the HIDENSEEK_SHOTS environment variable). Looking at them is the check; the log lines
    /// <c>BASHREACH</c> are the measurement the archetype data was set from.
    /// </summary>
    [Explicit("writes screenshots and measurements; run by name")]
    public class OniCrackBashShotsTests : CrackArenaTests
    {
        private Camera camera;
        private string folder;

        private void Render(string file, int w, int h)
        {
            RenderTexture target = new RenderTexture(w, h, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(w, h, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
            Debug.Log("[BashShots] " + file);
        }

        /// <summary>Furthest the skin near <paramref name="root"/> (within <paramref name="radius"/>) goes along <paramref name="axis"/>, as a distance from <paramref name="origin"/>.</summary>
        private static float FrontOf(OniController o, Transform root, float radius, Vector3 origin, Vector3 axis)
        {
            float best = float.NegativeInfinity;
            Mesh baked = new Mesh();
            Vector3 center = root.position;
            foreach (SkinnedMeshRenderer skin in o.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                foreach (Vector3 v in baked.vertices)
                {
                    Vector3 world = toWorld.MultiplyPoint3x4(v);
                    if ((world - center).sqrMagnitude <= radius * radius)
                    {
                        best = Mathf.Max(best, Vector3.Dot(world - origin, axis));
                    }
                }
            }

            Object.Destroy(baked);
            return best;
        }

        /// <summary>How far ahead of the oni's axis its colliders (capsule, chest, shoulders, legs, hands when out) reach along its own facing.</summary>
        private static float BodyFront(OniController o)
        {
            Vector3 forward = o.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            float best = float.NegativeInfinity;
            foreach (Collider c in o.BodyColliders)
            {
                if (c != null && c.enabled)
                {
                    best = Mathf.Max(best, Vector3.Dot(c.ClosestPoint(o.transform.position + forward * 50f) - o.transform.position, forward));
                }
            }

            return best;
        }

        private static float PhaseOf(Animator animator)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName("CrackBash") && !animator.IsInTransition(0) ? (state.normalizedTime % 1f) * state.length : -1f;
        }

        [UnityTest]
        public IEnumerator BashShots()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            foreach (OniArchetype kind in new[] { OniArchetype.Breaker, OniArchetype.Standard, OniArchetype.Stalker })
            {
                OniController shut = null;
                CrackedWall crack = null;
                Room dead = null, across = null;
                yield return ShutIn(kind, (o, c, a, b) => { shut = o; crack = c; dead = a; across = b; }, true);
                Light sun = new GameObject("ShotSun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1f;
                sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
                RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
                RenderSettings.fog = false;
                camera = new GameObject("ShotCamera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 60f;
                camera.fieldOfView = 45f;
                camera.enabled = false;
                Animator animator = shut.GetComponentInChildren<Animator>();

                Vector3 mid = (dead.Center + across.Center) * 0.5f;
                Vector3 axis = across.Center - dead.Center;
                axis.y = 0f;
                axis.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, axis);
                Vector3 face = mid - axis * 0.25f;
                Transform fist = animator.GetBoneTransform(kind == OniArchetype.Stalker ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand);
                float contact = shut.CrackContactSeconds;
                float[] moments = { contact - 0.3f, contact, Mathf.Min(contact + 0.25f, CrackRules.KickSeconds - 0.05f) };
                string[] names = { "windup", "contact", "recovery" };
                int next = 0;
                float bestReach = float.NegativeInfinity, bestPhase = -1f, bestHeight = 0f;
                float start = Time.time;
                while (Time.time - start < 25f && next < moments.Length)
                {
                    yield return null;
                    float phase = PhaseOf(animator);
                    // The second blow on, when the first one's fade-in is long over (the punch restarts each blow, so its normalized time never passes 1).
                    if (phase < 0f || shut.CrackBlows < 1 || animator.IsInTransition(0))
                    {
                        continue;
                    }

                    float reach = FrontOf(shut, fist, (kind == OniArchetype.Stalker ? 0.45f : 0.3f) * OniLooks.For(kind).Scale, shut.transform.position, axis);
                    if (reach > bestReach)
                    {
                        bestReach = reach;
                        bestPhase = phase;
                        bestHeight = fist.position.y - dead.Center.y;
                    }

                    if (phase >= moments[next])
                    {
                        Vector3 target = shut.PhysicalPosition + axis * 0.5f + Vector3.up * 0.1f;
                        camera.cullingMask = ~0;
                        // The side the room leaves free (the other room's walls and the hexagon's corners stand in the way of a camera outside it).
                        float free = 4.4f;
                        Vector3 sideDir = side;
                        float other = 4.4f;
                        if (Physics.Raycast(target + Vector3.up * 0.9f, side, out RaycastHit hitA, 4.4f)) { free = hitA.distance - 0.3f; }
                        if (Physics.Raycast(target + Vector3.up * 0.9f, -side, out RaycastHit hitB, 4.4f)) { other = hitB.distance - 0.3f; }
                        if (other > free) { sideDir = -side; free = other; }
                        camera.transform.position = target + sideDir * Mathf.Max(free, 1.5f) + Vector3.up * 0.9f;
                        camera.transform.LookAt(target);
                        Render(Path.Combine(folder, $"bash_{kind}_{names[next]}_side.png"), 900, 900);
                        camera.transform.position = target - axis * 3.6f + side * 2.4f + Vector3.up * 1.4f;
                        camera.transform.LookAt(target);
                        Render(Path.Combine(folder, $"bash_{kind}_{names[next]}_front.png"), 900, 900);
                        // Straight down onto the wall's face: whether the fist or foot stops at it or goes in reads without perspective.
                        Vector3 atFace = face + Vector3.up * 0.05f;
                        camera.transform.position = new Vector3(atFace.x, shut.PhysicalPosition.y + 3.2f, atFace.z) + axis * -0.6f;
                        camera.transform.rotation = Quaternion.LookRotation(Vector3.down, axis);
                        Render(Path.Combine(folder, $"bash_{kind}_{names[next]}_top.png"), 900, 900);
                        float body = BodyFront(shut);
                        float faceAt = Vector3.Dot(face - shut.transform.position, axis);
                        Debug.Log($"BASHSHOT {kind} {names[next]} phase {phase:F3} fistReach {reach:F3} bodyFront {body:F3} faceDistance {faceAt:F3} fistToFace {faceAt - reach:F3} bodyToFace {faceAt - body:F3}");
                        next++;
                    }
                }

                float scale = OniLooks.For(kind).Scale;
                Debug.Log($"BASHREACH {kind} contactHeight {bestHeight:F3} perScale {bestHeight / scale:F3} scale {scale:F2} contactPhase {bestPhase:F3} (data {contact:F3}) maxReach {bestReach:F3} perScale {bestReach / scale:F3} standOff {shut.CrackStandOff:F3}");
                Assert.AreEqual(3, next, kind + " reached all three moments");
                Object.Destroy(camera.gameObject);
                Object.Destroy(sun.gameObject);
            }
        }

        /// <summary>
        /// The bash clips sampled frame by frame on each kind's own model, in place (the animator off, the oni standing still): per frame how far
        /// the skin near the hand (the foot, for the kick) goes ahead of the oni's axis. The frame of the furthest reach is the clip's contact
        /// moment, and that reach at scale 1 is <see cref="OniArchetypeDefinition.CrackBashReach"/>; both are set from this log (<c>BASHCLIP</c>).
        /// </summary>
        [UnityTest]
        public IEnumerator MeasureBashClips()
        {
            foreach (OniArchetype kind in new[] { OniArchetype.Standard, OniArchetype.Breaker, OniArchetype.Stalker })
            {
                OniController shut = null;
                yield return ShutIn(kind, (o, c, a, b) => { shut = o; }, true);
                Animator animator = shut.GetComponentInChildren<Animator>();
                string stateName = "CrackBash";
                AnimationClip clip = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == (kind == OniArchetype.Stalker ? "Stalker_CrackKick" : "HeavyOni_CrackBash"));
                Assert.IsNotNull(clip, kind + " has the bash clip; the controller has: " + string.Join(", ", animator.runtimeAnimatorController.animationClips.Select(c => c.name)));
                shut.enabled = false;
                foreach (MonoBehaviour b in animator.GetComponents<MonoBehaviour>())
                {
                    b.enabled = false;
                }

                // The animator as the game runs it (no root motion: the hips' travel along the clip is not applied), stepped by hand one frame
                // at a time: into the state first (the cross-fade is 0.15 s), then one clip frame per step.
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.speed = 1f;
                animator.SetBool("CrackBash", true);
                float step = 1f / clip.frameRate;
                for (int i = 0; i < 15; i++)
                {
                    animator.Update(step);
                }

                Transform end = animator.GetBoneTransform(kind == OniArchetype.Stalker ? HumanBodyBones.RightFoot : HumanBodyBones.RightHand);
                Vector3 axis = shut.transform.forward;
                axis.y = 0f;
                axis.Normalize();
                float scale = OniLooks.For(kind).Scale;
                float best = float.NegativeInfinity;
                int frames = Mathf.RoundToInt(clip.length * clip.frameRate);
                var line = new System.Text.StringBuilder();
                float bestPhase = -1f;
                for (int f = 0; f < frames; f++)
                {
                    animator.Update(step);
                    AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                    Assert.IsTrue(info.IsName("CrackBash") && !animator.IsInTransition(0), kind + " is in the bash state");
                    float phase = (info.normalizedTime % 1f) * clip.length;
                    float reach = FrontOf(shut, end, (kind == OniArchetype.Stalker ? 0.45f : 0.3f) * scale, shut.transform.position, axis);
                    float wrist = Vector3.Dot(end.position - animator.GetBoneTransform(HumanBodyBones.Hips).position, axis);
                    Vector3 rel = end.position - animator.GetBoneTransform(HumanBodyBones.Hips).position;
                    line.Append($" {phase:F2}:{reach:F2}/{wrist:F2}/{Vector3.Dot(rel, Vector3.Cross(Vector3.up, axis)):F2}/{rel.y:F2}");
                    if (reach > best)
                    {
                        best = reach;
                        bestPhase = phase;
                    }
                }

                Debug.Log($"BASHCLIP {kind} length {clip.length:F3} fps {clip.frameRate} frames {frames} scale {scale:F2} contactSeconds {bestPhase:F3} reach {best:F3} perScale {best / scale:F3} bodyFront {BodyFront(shut):F3} | phase:skinReach/boneReach{line}");
            }
        }

        /// <summary>
        /// How deep any part of the oni's skin goes past the wall's face while it bashes, over two blows in play (baked meshes every frame,
        /// against the face on the oni's side of the crack): log line <c>BASHDEPTH</c> with the deepest vertex, its bone and the clip phase.
        /// </summary>
        [UnityTest]
        public IEnumerator MeasureSkinPastTheWall([Values(OniArchetype.Standard, OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(kind, (o, c, a, b) => { shut = o; crack = c; }, true);
            float start = Time.time;
            while (shut.BashingCrack == null && Time.time - start < 20f)
            {
                yield return null;
            }

            Assert.IsNotNull(shut.BashingCrack, kind + " bashes");
            Vector3 mid = crack.Midpoint;
            Vector3 n = crack.Normal;
            n.y = 0f;
            n.Normalize();
            if (Vector3.Dot(shut.PhysicalPosition - mid, n) < 0f)
            {
                n = -n;
            }

            Animator animator = shut.GetComponentInChildren<Animator>();
            SkinnedMeshRenderer[] skins = shut.GetComponentsInChildren<SkinnedMeshRenderer>();
            Mesh baked = new Mesh();
            float worst = float.NegativeInfinity;
            string where = "";
            float until = Time.time + 12f;
            int frames = 0;
            while (Time.time < until && !crack.IsBroken)
            {
                yield return null;
                if (shut.BashingCrack == null)
                {
                    continue;
                }

                frames++;
                float phase = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f) * animator.GetCurrentAnimatorStateInfo(0).length;
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    skin.BakeMesh(baked, true);
                    Vector3[] vertices = baked.vertices;
                    for (int v = 0; v < vertices.Length; v += 3)
                    {
                        Vector3 world = skin.transform.position + skin.transform.rotation * vertices[v]; // baked with the scale already in
                        // The face of the half wall on the oni's side is 0.25 m from the edge's middle.
                        float depth = 0.25f - Vector3.Dot(world - mid, n);
                        if (depth > worst)
                        {
                            worst = depth;
                            where = $"{skin.name} vertex {v} at height {world.y - (shut.PhysicalPosition.y - shut.Body.Height * 0.5f):F2} phase {phase:F2}";
                        }
                    }
                }
            }

            Object.Destroy(baked);
            Debug.Log($"BASHDEPTH {kind} over {frames} frames, blows {shut.CrackBlows}, deepest {worst:F3} m past the face ({where}); stand-off {Vector3.Dot(shut.PhysicalPosition - mid, n) - 0.25f:F3}");
        }
    }
}
