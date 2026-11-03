using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The user's report (2026-11-03): a Breaker's foot met a small crate and the crate stayed still. The diagnostic
    /// (the user's report, 2026-11-03: a Breaker's foot met a small crate and the crate stayed still): a Breaker walks
    /// straight past a small crate set at several sideways offsets; logs how far the crate moved and how deep the feet went into it.
    /// </summary>
    public class OniKicksCrateDiagTests : PropArenaTests
    {
        [TearDown]
        public void KickTearDown()
        {
            Time.captureFramerate = 0;
        }

        /// <summary>
        /// Crates 0.9 m to the side of the Breaker's path are met only by its swinging feet (capsule radius 0.48, lower-body box from
        /// 0.35 m up): before the shin and foot bodies (OniFeet) the skin went 6 cm into one and it moved 0.00 m. A row of them, so
        /// some stride's swing meets one whatever the stride's phase.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ABreakerWalkingPastSmallCratesKicksThemAside()
        {
            yield return PropArena(1, true);
            // A fixed frame rate: where a stride's foot is when it passes a crate must not depend on how fast the machine runs.
            Time.captureFramerate = 60;
            oni.ApplyArchetype(OniArchetype.Breaker);
            Animator animator = oni.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator, "the test needs the heavy oni's model");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Teleport(rig.Controller, InSpawnRoom(0f, 30f));
            float alone = 0f;
            yield return WalkPast(d => alone = d);
            var crates = new System.Collections.Generic.List<PhysicalProp>();
            var starts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < 5; i++)
            {
                crates.Add(SpawnProp(PropKind.SmallCrate, InSpawnRoom(-1.2f + 0.6f * i, 0.9f)));
            }

            yield return Settled(crates[0], 3f);
            foreach (PhysicalProp c in crates)
            {
                starts.Add(c.transform.position);
            }

            float kicked = 0f;
            yield return WalkPast(d => kicked = d);
            float most = 0f;
            for (int i = 0; i < crates.Count; i++)
            {
                Vector3 moved = crates[i].transform.position - starts[i];
                moved.y = 0f;
                most = Mathf.Max(most, moved.magnitude);
            }

            OniFeet feet = oni.GetComponent<OniFeet>();
            string state = feet == null ? "no OniFeet" : $"{feet.Segments.Count} segments, enabled {feet.isActiveAndEnabled}, "
                + $"active {(feet.Segments.Count > 0 && feet.Segments[0].Body != null && feet.Segments[0].Body.gameObject.activeInHierarchy)}, "
                + $"23-0 ignored {Physics.GetIgnoreLayerCollision(OniFeet.Layer, 0)}, 23-10 ignored {Physics.GetIgnoreLayerCollision(OniFeet.Layer, GrayboxLayers.TallWall)}, "
                + $"body parts {(oni.GetComponentInChildren<BodyParts>() != null)}, frame rate {Time.captureFramerate}";
            Assert.Greater(most, 0.05f, "a foot that went into one moved it (" + state + ")");
            Assert.Less(Mathf.Abs(kicked - alone), 0.1f, $"and 15 kg crates hardly turn a 220 kg body aside (drift {alone:F3} alone, {kicked:F3} past the crates)");
        }

        /// <summary>The oni walks 4 s along +x from 3.5 m before the room's middle; reports where it ends up across its path (m).</summary>
        private IEnumerator WalkPast(System.Action<float> drift)
        {
            oni.ScriptedPress = Vector3.zero;
            oni.MoveTo(InSpawnRoom(-3.5f, 0f) + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right);
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Seconds(0.5f);
            oni.ScriptedFacing = Vector3.right;
            oni.ScriptedPress = Vector3.right * oni.PatrolSpeed;
            yield return Seconds(4f);
            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            drift(oni.PhysicalPosition.z - InSpawnRoom(0f, 0f).z);
        }

        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator DiagBreakerWalksIntoASmallCrate()
        {
            yield return PropArena(1, true);
            oni.ApplyArchetype(OniArchetype.Breaker);
            var log = new StringBuilder("KICKDIAG");
            Animator animator = oni.GetComponentInChildren<Animator>();
            if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform[] feet = animator != null
                ? new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot), animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) }
                : new Transform[0];
            Teleport(rig.Controller, InSpawnRoom(0f, 30f));
            foreach (float side in new[] { 0.7f, 0.8f, 0.85f, 0.9f, 0.95f, 1.0f })
            {
                Vector3 cratePos = InSpawnRoom(0f, side);
                PhysicalProp crate = SpawnProp(PropKind.SmallCrate, cratePos);
                yield return Settled(crate, 3f);
                Vector3 start = crate.transform.position;
                oni.enabled = false;
                oni.MoveTo(InSpawnRoom(-3.5f, 0f) + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
                oni.transform.rotation = Quaternion.LookRotation(Vector3.right);
                oni.Rigid.linearVelocity = Vector3.zero;
                Physics.SyncTransforms();
                oni.enabled = true;
                oni.ScriptedFacing = Vector3.right;
                oni.ScriptedPress = Vector3.right * oni.PatrolSpeed;
                float deepest = 0f;
                string part = "-";
                int meshInside = 0;
                float meshDeepest = 0f;
                float meshLowest = 99f;
                int segTouch = 0;
                float segDeep = 0f, segLag = 0f;
                Mesh baked = new Mesh();
                SkinnedMeshRenderer[] skins = oni.GetComponentsInChildren<SkinnedMeshRenderer>();
                float t0 = Time.time;
                while (Time.time - t0 < 4f)
                {
                    yield return null;
                    Collider box = crate.GetComponentInChildren<Collider>();
                    Bounds cb = box.bounds;
                    foreach (SkinnedMeshRenderer skin in skins)
                    {
                        if (!skin.bounds.Intersects(cb)) continue;
                        skin.BakeMesh(baked, true);
                        Vector3[] verts = baked.vertices;
                        Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                        int frameInside = 0;
                        for (int v = 0; v < verts.Length; v += 3)
                        {
                            Vector3 w = toWorld.MultiplyPoint3x4(verts[v]);
                            if (!cb.Contains(w)) continue;
                            frameInside++;
                            float d = Mathf.Min(w.x - cb.min.x, cb.max.x - w.x, w.z - cb.min.z, cb.max.z - w.z, cb.max.y - w.y);
                            meshDeepest = Mathf.Max(meshDeepest, d);
                            meshLowest = Mathf.Min(meshLowest, w.y);
                        }

                        meshInside = Mathf.Max(meshInside, frameInside);
                    }

                    OniFeet of = oni.GetComponent<OniFeet>();
                    if (of != null)
                    {
                        foreach (OniFeet.Segment seg in of.Segments)
                        {
                            if (Physics.ComputePenetration(seg.Capsule, seg.Body.position, seg.Body.rotation, box, box.transform.position, box.transform.rotation, out _, out float pd))
                            {
                                segTouch++;
                                segDeep = Mathf.Max(segDeep, pd);
                            }

                            Vector3 want = (seg.Part.Start + seg.Part.End) * 0.5f;
                            segLag = Mathf.Max(segLag, Vector3.Distance(want, seg.Body.position));
                        }
                    }

                    foreach (Transform f in feet)
                    {
                        if (f == null) continue;
                        Vector3 closest = box.ClosestPoint(f.position);
                        if ((closest - f.position).sqrMagnitude < 1e-6f)
                        {
                            // Inside: how deep (distance to the nearest face, roughly by the bounds).
                            Bounds b = box.bounds;
                            float depth = Mathf.Min(f.position.x - b.min.x, b.max.x - f.position.x, f.position.z - b.min.z, b.max.z - f.position.z, b.max.y - f.position.y);
                            if (depth > deepest) { deepest = depth; part = f.name; }
                        }
                    }
                }

                Vector3 moved = crate.transform.position - start;
                moved.y = 0f;
                log.Append($"\n crate {side:F1} m to the side: moved {moved.magnitude:F2} m, foot bones {deepest:F2} m in; skin: up to {meshInside} sampled vertices inside in one frame, {meshDeepest:F2} m deep, lowest at {meshLowest:F2} m; foot bodies touched it {segTouch} times, {segDeep:F3} deep, lag up to {segLag:F3}; oni ended {oni.PhysicalPosition.z - InSpawnRoom(0f, 0f).z:F3} across");
                oni.ScriptedPress = Vector3.zero;
                Object.Destroy(crate.gameObject);
                yield return Seconds(0.3f);
            }

            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            Debug.Log(log.ToString());
        }
    }
}
