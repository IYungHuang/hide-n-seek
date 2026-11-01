using System.Diagnostics;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// After every character has played and posed its animation (default execution order 0), this pushes each limb's end -- forearm
    /// and hand, shin and foot -- out of the other characters' parts and out of walls, door leaves and props (D-060, spec 5.5). It is
    /// looks only (D-039): the parts are data, the rules never read a bone, and nothing here touches a rule capsule.
    /// <para>
    /// The push is the measured overlap plus <see cref="ContactGap"/> and nothing else: the hand target moves along the contact
    /// normal by that much and a two-bone solve over upper arm and forearm (thigh and shin) carries the limb there, the elbow
    /// or knee staying on the side it was bent to. Head and torso are obstacles for the others but are never moved.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class BodyPartSolver : MonoBehaviour
    {
        /// <summary>How far outside a surface a pushed limb ends up, metres.</summary>
        public const float ContactGap = 0.01f;

        /// <summary>Only characters closer than this (hips to hips) are checked against each other.</summary>
        public const float Range = 3f;

        private const int Iterations = 8;
        private const float QueryMargin = 0.05f;
        private const float ProbeParking = -5000f;

        /// <summary>Tests switch this off to see what the animation does on its own.</summary>
        public static bool Enabled = true;

        private static BodyPartSolver instance;
        private static CapsuleCollider probe;
        private static readonly Collider[] buffer = new Collider[48];

        /// <summary>Time the last solve took, and the running total over <see cref="SolvedFrames"/>, in milliseconds.</summary>
        public static double LastMilliseconds;
        public static double TotalMilliseconds;
        public static int SolvedFrames;

        /// <summary>Time the players' hand pull-back (<see cref="PlayerBodyView"/>) has taken in total, which runs in the body's own LateUpdate and so is not in <see cref="TotalMilliseconds"/>.</summary>
        public static double PullBackTotalMilliseconds;

        public static void ResetCost()
        {
            TotalMilliseconds = 0;
            PullBackTotalMilliseconds = 0;
            SolvedFrames = 0;
        }

        public static void Ensure()
        {
            if (instance == null)
            {
                instance = new GameObject("BodyPartSolver").AddComponent<BodyPartSolver>();
            }

            if (probe == null)
            {
                // The probe is only a shape handed to Physics.ComputePenetration, which wants an enabled collider in the same physics
                // scene. So it is a trigger (every query here ignores triggers), parked far below the maze where no ray goes.
                var probeObject = new GameObject("BodyPartProbe");
                probeObject.transform.SetParent(instance.transform, false);
                probeObject.transform.position = new Vector3(0f, ProbeParking, 0f);
                probe = probeObject.AddComponent<CapsuleCollider>();
                probe.isTrigger = true;
            }
        }

        private void LateUpdate()
        {
            Solve();
        }

        public static void Solve()
        {
            if (!Enabled)
            {
                return;
            }

            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < BodyParts.All.Count; i++)
            {
                BodyParts character = BodyParts.All[i];
                if (character != null && character.isActiveAndEnabled)
                {
                    character.RefreshAll();
                }
            }

            for (int i = 0; i < BodyParts.All.Count; i++)
            {
                BodyParts character = BodyParts.All[i];
                if (character == null || !character.isActiveAndEnabled)
                {
                    continue;
                }

                for (int limb = 0; limb < 4; limb++)
                {
                    SolveLimb(character, limb);
                }

                character.AfterSolve?.Invoke();
            }

            LastMilliseconds = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            TotalMilliseconds += LastMilliseconds;
            SolvedFrames++;
        }

        private static void SolveLimb(BodyParts character, int limb)
        {
            BodyPartShape lower = character.LimbParts[limb, 0];
            BodyPartShape end = character.LimbParts[limb, 1];
            if (lower == null || end == null)
            {
                return;
            }

            Transform upperBone = character.LimbBones[limb, 0];
            Transform lowerBone = character.LimbBones[limb, 1];
            Transform endBone = character.LimbBones[limb, 2];
            for (int i = 0; i < Iterations; i++)
            {
                float depth = Deepest(character, limb, lower, end, out Vector3 normal);
                if (depth <= 0f)
                {
                    return;
                }

                Quaternion keep = endBone.rotation;
                PlayerBodyView.SolveTwoBone(upperBone, lowerBone, endBone, endBone.position + normal * (depth + ContactGap));
                endBone.rotation = keep;
                character.RefreshLimb(limb);
            }
        }

        /// <summary>The deepest overlap of either part with anything it must stay out of, and the way out; 0 when clear.</summary>
        private static float Deepest(BodyParts character, int limb, BodyPartShape lower, BodyPartShape end, out Vector3 normal)
        {
            normal = Vector3.zero;
            float deepest = 0f;
            Vector3 lowerStart = lower.CachedStart;
            Vector3 lowerEnd = lower.CachedEnd;
            Vector3 endStart = end.CachedStart;
            Vector3 endEnd = end.CachedEnd;
            Vector3 centre = (lowerStart + endEnd) * 0.5f;
            float reach = Mathf.Max(Vector3.Distance(centre, lowerStart), Vector3.Distance(centre, endEnd)) + Mathf.Max(lower.Radius, end.Radius) + QueryMargin;

            bool leg = limb >= 2;
            float floorTop = character.transform.position.y + 0.1f;
            int count = Physics.OverlapSphereNonAlloc(centre, reach, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = buffer[i];
                if (!IsObstacle(character, collider) || (leg && collider.bounds.max.y <= floorTop))
                {
                    continue;
                }

                Bounds box = collider.bounds;
                if (box.SqrDistance(lower.CachedCentre) <= lower.CachedHalfSpan * lower.CachedHalfSpan)
                {
                    Test(lowerStart, lowerEnd, lower.Radius, collider, ref deepest, ref normal);
                }

                if (box.SqrDistance(end.CachedCentre) <= end.CachedHalfSpan * end.CachedHalfSpan)
                {
                    Test(endStart, endEnd, end.Radius, collider, ref deepest, ref normal);
                }
            }

            Vector3 hips = character.Hips.position;
            for (int c = 0; c < BodyParts.All.Count; c++)
            {
                BodyParts other = BodyParts.All[c];
                if (other == character || other == null || !other.isActiveAndEnabled || (other.Hips.position - hips).sqrMagnitude > Range * Range)
                {
                    continue;
                }

                Vector3 away = character.transform.position - other.transform.position;
                for (int p = 0; p < other.Parts.Count; p++)
                {
                    BodyPartShape theirs = other.Parts[p];
                    TestPair(lower, theirs, away, ref deepest, ref normal);
                    TestPair(end, theirs, away, ref deepest, ref normal);
                }
            }

            return deepest;
        }

        /// <summary>Two parts of different characters; a cheap sphere test first, since most pairs are far apart.</summary>
        private static void TestPair(BodyPartShape mine, BodyPartShape theirs, Vector3 away, ref float deepest, ref Vector3 normal)
        {
            float reach = mine.CachedHalfSpan + theirs.CachedHalfSpan;
            if ((mine.CachedCentre - theirs.CachedCentre).sqrMagnitude > reach * reach)
            {
                return;
            }

            Test(mine.CachedStart, mine.CachedEnd, mine.Radius, theirs.CachedStart, theirs.CachedEnd, theirs.Radius, away, ref deepest, ref normal);
        }

        /// <summary>True for a collider a body part must stay out of: solid, not a character's body capsule (another character is the physics engine's to handle), and not one the character's own collider ignores (a turnstile it is passing). A mesh collider counts too: against a surface mesh the penetration test works, only inside a closed one it finds nothing.</summary>
        public static bool IsObstacle(BodyParts character, Collider collider)
        {
            if (collider == null || collider.isTrigger || collider.GetComponentInParent<IPhysicalBody>() != null)
            {
                return false;
            }

            return character.Own == null || !Physics.GetIgnoreCollision(character.Own, collider);
        }

        /// <summary>Capsule <paramref name="a"/>-<paramref name="b"/> of radius <paramref name="r"/> against a collider: how deep, and the way out.</summary>
        public static void Test(Vector3 a, Vector3 b, float r, Collider collider, ref float deepest, ref Vector3 normal)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            Quaternion rotation = length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, axis / length) : Quaternion.identity;
            probe.radius = r;
            probe.height = length + 2f * r;
            Vector3 position = (a + b) * 0.5f;
            Transform t = collider.transform;
            if (Physics.ComputePenetration(probe, position, rotation, collider, t.position, t.rotation, out Vector3 direction, out float distance) && distance > deepest)
            {
                deepest = distance;
                normal = direction;
            }
        }

        /// <summary>Capsule against capsule; <paramref name="fallback"/> is the way out when the two axes touch exactly.</summary>
        public static void Test(Vector3 a0, Vector3 a1, float ra, Vector3 b0, Vector3 b1, float rb, Vector3 fallback, ref float deepest, ref Vector3 normal)
        {
            ClosestPoints(a0, a1, b0, b1, out Vector3 onA, out Vector3 onB);
            Vector3 apart = onA - onB;
            float distance = apart.magnitude;
            float depth = ra + rb - distance;
            if (depth <= deepest)
            {
                return;
            }

            deepest = depth;
            if (distance > 1e-5f)
            {
                normal = apart / distance;
            }
            else
            {
                fallback.y = 0f;
                normal = fallback.sqrMagnitude > 1e-8f ? fallback.normalized : Vector3.forward;
            }
        }

        /// <summary>Closest points between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).</summary>
        public static void ClosestPoints(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s;
            float t;
            if (a <= 1e-9f && e <= 1e-9f)
            {
                s = 0f;
                t = 0f;
            }
            else if (a <= 1e-9f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-9f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }
    }
}
