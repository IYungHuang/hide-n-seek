using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum SoftObstacleShape
    {
        Box,
        Capsule
    }

    /// <summary>
    /// Scene obstacle registry for soft-body chains and cloths (walls, doorframes, pillars).
    /// Automatically syncs with attached <see cref="BoxCollider"/> / <see cref="CapsuleCollider"/> when present.
    /// </summary>
    public sealed class SoftObstacleCollider : MonoBehaviour
    {
        private static readonly List<SoftObstacleCollider> activeObstacles = new List<SoftObstacleCollider>();

        public SoftObstacleShape Shape = SoftObstacleShape.Box;
        public Vector3 CenterOffset = Vector3.zero;
        public Vector3 BoxSize = Vector3.one;
        public float CapsuleRadius = 0.3f;
        public float CapsuleHeight = 2.0f;
        public bool AutoSyncFromUnityCollider = true;

        public static IReadOnlyList<SoftObstacleCollider> ActiveObstacles => activeObstacles;

        private void OnEnable()
        {
            if (!activeObstacles.Contains(this))
            {
                activeObstacles.Add(this);
            }
        }

        private void OnDisable()
        {
            activeObstacles.Remove(this);
        }

        public SpringBox ToSpringBox()
        {
            Vector3 localCenter = CenterOffset;
            Vector3 size = BoxSize;
            if (AutoSyncFromUnityCollider && TryGetComponent(out BoxCollider boxCol))
            {
                localCenter = boxCol.center;
                size = boxCol.size;
            }

            Vector3 lossy = transform.lossyScale;
            Vector3 worldCenter = transform.TransformPoint(localCenter);
            var halfExtents = new SpringVec3(
                Mathf.Abs(size.x * lossy.x) * 0.5f,
                Mathf.Abs(size.y * lossy.y) * 0.5f,
                Mathf.Abs(size.z * lossy.z) * 0.5f);

            Vector3 ax = transform.right.normalized;
            Vector3 ay = transform.up.normalized;
            Vector3 az = transform.forward.normalized;

            return new SpringBox(
                new SpringVec3(worldCenter.x, worldCenter.y, worldCenter.z),
                new SpringVec3(ax.x, ax.y, ax.z),
                new SpringVec3(ay.x, ay.y, ay.z),
                new SpringVec3(az.x, az.y, az.z),
                halfExtents);
        }

        public SpringCapsule ToSpringCapsule()
        {
            Vector3 localCenter = CenterOffset;
            float radius = CapsuleRadius;
            float height = CapsuleHeight;
            int direction = 1;

            if (AutoSyncFromUnityCollider && TryGetComponent(out CapsuleCollider capCol))
            {
                localCenter = capCol.center;
                radius = capCol.radius;
                height = capCol.height;
                direction = capCol.direction;
            }

            Vector3 lossy = transform.lossyScale;
            float rScale = direction == 0
                ? Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z))
                : (direction == 1
                    ? Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.z))
                    : Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y)));
            float hScale = direction == 0 ? Mathf.Abs(lossy.x) : (direction == 1 ? Mathf.Abs(lossy.y) : Mathf.Abs(lossy.z));

            float worldR = Mathf.Max(0.01f, radius * rScale);
            float halfSeg = Mathf.Max(0f, (height * hScale) * 0.5f - worldR);

            Vector3 axis = direction == 0 ? transform.right : (direction == 1 ? transform.up : transform.forward);
            axis = axis.normalized;
            Vector3 worldCenter = transform.TransformPoint(localCenter);
            Vector3 a = worldCenter - axis * halfSeg;
            Vector3 b = worldCenter + axis * halfSeg;

            return new SpringCapsule(
                new SpringVec3(a.x, a.y, a.z),
                new SpringVec3(b.x, b.y, b.z),
                worldR);
        }

        public static void CollectNearby(
            Vector3 queryCenter,
            float searchRadius,
            SpringCapsule[] capsuleBuf,
            ref int capsuleCount,
            SpringBox[] boxBuf,
            ref int boxCount)
        {
            for (int i = 0; i < activeObstacles.Count; i++)
            {
                SoftObstacleCollider obs = activeObstacles[i];
                if (obs == null || !obs.isActiveAndEnabled)
                {
                    continue;
                }

                if (obs.Shape == SoftObstacleShape.Box)
                {
                    if (boxBuf == null || boxCount >= boxBuf.Length)
                    {
                        continue;
                    }

                    Vector3 lossy = obs.transform.lossyScale;
                    float approxHalfDiag = obs.AutoSyncFromUnityCollider
                        ? lossy.magnitude * 0.6f
                        : Vector3.Scale(obs.BoxSize, lossy).magnitude * 0.6f;
                    float broadMax = searchRadius + approxHalfDiag + 1.0f;
                    if ((queryCenter - obs.transform.position).sqrMagnitude > broadMax * broadMax)
                    {
                        continue;
                    }

                    SpringBox box = obs.ToSpringBox();
                    var center = new Vector3(box.Center.X, box.Center.Y, box.Center.Z);
                    float diag = new Vector3(box.HalfExtents.X, box.HalfExtents.Y, box.HalfExtents.Z).magnitude;
                    float maxDist = searchRadius + diag;
                    if ((queryCenter - center).sqrMagnitude <= maxDist * maxDist)
                    {
                        boxBuf[boxCount++] = box;
                    }
                }
                else
                {
                    if (capsuleBuf == null || capsuleCount >= capsuleBuf.Length)
                    {
                        continue;
                    }

                    float broadMax = searchRadius + obs.CapsuleHeight * 0.6f + obs.CapsuleRadius + 1.0f;
                    if ((queryCenter - obs.transform.position).sqrMagnitude > broadMax * broadMax)
                    {
                        continue;
                    }

                    SpringCapsule cap = obs.ToSpringCapsule();
                    var a = new Vector3(cap.A.X, cap.A.Y, cap.A.Z);
                    var b = new Vector3(cap.B.X, cap.B.Y, cap.B.Z);
                    Vector3 center = (a + b) * 0.5f;
                    float halfSeg = Vector3.Distance(a, b) * 0.5f;
                    float maxDist = searchRadius + halfSeg + cap.Radius;
                    if ((queryCenter - center).sqrMagnitude <= maxDist * maxDist)
                    {
                        capsuleBuf[capsuleCount++] = cap;
                    }
                }
            }
        }
    }
}
