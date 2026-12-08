using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Standalone post-Animator <c>LateUpdate</c> driver for active soft-body chains (whips &amp; tentacles).
    /// Completely character-agnostic and ready to mount onto any socket or stand on demand.
    /// </summary>
    [DefaultExecutionOrder(10100)]
    public sealed class ActiveSoftChain : MonoBehaviour
    {
        public SoftMaterialKind MaterialKind = SoftMaterialKind.RubberWhip;
        public SoftPhysicsMaterial PhysicsMaterial;
        public Vector3 ExternalWind;
        public bool AutoCollectObstacles = true;
        public SoftMaterialSpec ActiveMaterial => PhysicsMaterial != null ? PhysicsMaterial.ToSpec() : SoftMaterialCatalog.For(MaterialKind);
        public SoftAcousticSpec ActiveAcousticSpec => PhysicsMaterial != null ? PhysicsMaterial.ToAcousticSpec() : SoftAcousticCatalog.For(MaterialKind);
        public ActiveSoftChainSolver Solver { get; private set; }
        public int NodeCount => Solver != null ? Solver.NodeCount : 0;
        public Vector3 TipWorldPosition => Solver != null ? ToVector3(Solver.GetNode(Solver.NodeCount - 1)) : transform.position;
        public float TipSpeed => Solver != null ? Solver.CurrentTipSpeed : 0f;
        public bool IsFloorContacting { get; private set; }

        private Transform[] simBones;
        private Quaternion[] restLocalRotations;
        private Vector3[] localAimAxes;
        private Vector3 tipLocalOffset;
        private SpringVec3[] restWorldNodes;
        private SpringCapsule[] colliders = new SpringCapsule[0];
        private int colliderCount;
        private readonly SpringCapsule[] mergedCapsules = new SpringCapsule[24];
        private readonly SpringBox[] obstacleBoxes = new SpringBox[16];
        private Animator bodyAnimator;
        private float bodyModelScale = 1f;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform head;
        private Transform leftUpperArm;
        private Transform rightUpperArm;
        private float floorY = -100f;
        private bool initialized;

        public static ActiveSoftChain Spawn(
            string resourceModelPath,
            string resourceMaterialPath,
            Transform parent,
            SoftMaterialKind material,
            Vector3 localPosition = default,
            Quaternion? localRotation = null,
            Animator bodyColliderAnimator = null)
        {
            GameObject prefab = Resources.Load<GameObject>(resourceModelPath);
            if (prefab == null)
            {
                return null;
            }

            GameObject obj = Instantiate(prefab, parent);
            obj.name = prefab.name;
            obj.transform.localPosition = localPosition;
            obj.transform.localRotation = localRotation ?? Quaternion.identity;

            Material mat = Resources.Load<Material>(resourceMaterialPath);
            foreach (SkinnedMeshRenderer smr in obj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (mat != null)
                {
                    smr.sharedMaterial = mat;
                }

                smr.updateWhenOffscreen = true;
            }

            ActiveSoftChain chain = obj.AddComponent<ActiveSoftChain>();
            chain.SetMaterial(material);
            if (bodyColliderAnimator != null)
            {
                chain.BindBodyColliders(bodyColliderAnimator);
            }

            return chain;
        }

        public void BindBodyColliders(Animator characterAnimator)
        {
            bodyAnimator = characterAnimator;
            if (bodyAnimator == null)
            {
                hips = spine = chest = head = leftUpperArm = rightUpperArm = null;
                bodyModelScale = 1f;
                return;
            }

            bodyModelScale = Mathf.Max(0.01f, bodyAnimator.transform.lossyScale.y);
            hips = bodyAnimator.GetBoneTransform(HumanBodyBones.Hips);
            spine = bodyAnimator.GetBoneTransform(HumanBodyBones.Spine);
            chest = bodyAnimator.GetBoneTransform(HumanBodyBones.UpperChest)
                    ?? bodyAnimator.GetBoneTransform(HumanBodyBones.Chest);
            head = bodyAnimator.GetBoneTransform(HumanBodyBones.Head);
            leftUpperArm = bodyAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = bodyAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        private void Awake()
        {
            if (!initialized)
            {
                Initialize();
            }
        }

        public void Initialize()
        {
            if (initialized)
            {
                return;
            }

            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                byName[t.name] = t;
            }

            var bones = new List<Transform>();
            for (int i = 1; i <= 32; i++)
            {
                if (byName.TryGetValue($"Soft_{i}", out Transform b))
                {
                    bones.Add(b);
                }
                else
                {
                    break;
                }
            }

            if (bones.Count < 2)
            {
                enabled = false;
                return;
            }

            simBones = bones.ToArray();
            int bCount = simBones.Length;
            restLocalRotations = new Quaternion[bCount];
            localAimAxes = new Vector3[bCount];
            restWorldNodes = new SpringVec3[bCount + 1];

            for (int i = 0; i < bCount; i++)
            {
                Transform b = simBones[i];
                restLocalRotations[i] = b.localRotation;

                Vector3 worldSeg = i + 1 < bCount
                    ? simBones[i + 1].position - b.position
                    : b.position - simBones[i - 1].position;
                if (i + 1 == bCount)
                {
                    tipLocalOffset = b.InverseTransformVector(worldSeg);
                }

                Vector3 localDir = b.InverseTransformDirection(worldSeg);
                localAimAxes[i] = localDir.sqrMagnitude > 1e-8f ? localDir.normalized : Vector3.up;
            }

            CaptureRestNodes();
            Solver = new ActiveSoftChainSolver(restWorldNodes, SpringBoneConfig.FromSpec(ActiveMaterial));
            initialized = true;
        }

        public void SetMaterial(SoftMaterialKind material)
        {
            MaterialKind = material;
            PhysicsMaterial = null;
            if (!initialized)
            {
                Initialize();
                return;
            }

            ResetBonesToRest();
            CaptureRestNodes();
            Solver = new ActiveSoftChainSolver(restWorldNodes, SpringBoneConfig.FromSpec(ActiveMaterial));
        }

        public void SetPhysicsMaterial(SoftPhysicsMaterial material)
        {
            PhysicsMaterial = material;
            if (material != null)
            {
                MaterialKind = material.BaseKind;
            }

            if (!initialized)
            {
                Initialize();
                return;
            }

            Solver.Config = SpringBoneConfig.FromSpec(ActiveMaterial);
        }

        public void TriggerWhipCrack(Vector3 forwardWorld, Vector3 upWorld, float duration = 0.65f, float amplitude = 0.42f)
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            Vector3 fwd = forwardWorld.sqrMagnitude > 1e-6f ? forwardWorld.normalized : transform.forward;
            Vector3 up = upWorld.sqrMagnitude > 1e-6f ? upWorld.normalized : transform.up;
            Vector3 side = Vector3.Cross(up, fwd).normalized;
            Solver.TriggerWhipCrack(ToSpringVec3(fwd), ToSpringVec3(up), ToSpringVec3(side), duration, amplitude);
        }

        public void SetTentacleSlither(bool enabled, float amplitude = 0.16f, float frequency = 3.0f, float waveCount = 1.6f, float phaseOffset = 0f)
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            Solver.SetSlither(enabled, amplitude, frequency, waveCount, phaseOffset);
        }

        public void SetReachTarget(Vector3? worldTarget, float strength = 0.85f, float wrapRadius = 0f, float wrapDirection = 1f)
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            Solver.SetReachTarget(
                worldTarget.HasValue ? ToSpringVec3(worldTarget.Value) : (SpringVec3?)null,
                strength,
                wrapRadius,
                wrapDirection);
        }

        public void SetFloorY(float y) => floorY = y;

        public void SetExternalWind(Vector3 worldAccel) => ExternalWind = worldAccel;

        public void SetColliders(SpringCapsule[] buffer, int count)
        {
            colliders = buffer ?? new SpringCapsule[0];
            colliderCount = Mathf.Clamp(count, 0, colliders.Length);
        }

        public void SnapToRest()
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            ResetBonesToRest();
            CaptureRestNodes();
            Solver.SnapToPose(restWorldNodes);
        }

        public Vector3 GetNodeWorldPosition(int index)
        {
            if (!initialized || Solver == null)
            {
                return transform.position;
            }

            return ToVector3(Solver.GetNode(index));
        }

        private void LateUpdate()
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            ResetBonesToRest();
            CaptureRestNodes();

            int mergedCapCount = 0;
            if (colliders != null)
            {
                int copyCount = Mathf.Min(colliderCount, mergedCapsules.Length);
                for (int i = 0; i < copyCount; i++)
                {
                    mergedCapsules[mergedCapCount++] = colliders[i];
                }
            }

            AppendHostBodyColliders(ref mergedCapCount);

            int boxCount = 0;
            if (AutoCollectObstacles)
            {
                SoftObstacleCollider.CollectNearby(
                    transform.position,
                    Solver.TotalLength + 0.75f,
                    mergedCapsules,
                    ref mergedCapCount,
                    obstacleBoxes,
                    ref boxCount);
            }

            Vector3 totalWind = ExternalWind + SoftWindZone.SampleTotalWind(transform.position, Time.time);
            Solver.Step(
                Time.deltaTime,
                restWorldNodes,
                ToSpringVec3(transform.forward),
                ToSpringVec3(transform.up),
                mergedCapsules,
                mergedCapCount,
                floorY,
                ToSpringVec3(totalWind),
                obstacleBoxes,
                boxCount);

            IsFloorContacting = TipWorldPosition.y <= floorY + Solver.Config.NodeRadius + 0.04f;

            for (int i = 0; i < simBones.Length; i++)
            {
                Transform bone = simBones[i];
                Vector3 currentAim = bone.TransformDirection(localAimAxes[i]);
                Vector3 targetDir = ToVector3(Solver.GetNode(i + 1)) - bone.position;
                if (currentAim.sqrMagnitude > 1e-6f && targetDir.sqrMagnitude > 1e-6f)
                {
                    bone.rotation = Quaternion.FromToRotation(currentAim.normalized, targetDir.normalized) * bone.rotation;
                }
            }
        }

        private void ResetBonesToRest()
        {
            for (int i = 0; i < simBones.Length; i++)
            {
                simBones[i].localRotation = restLocalRotations[i];
            }
        }

        private void CaptureRestNodes()
        {
            int bCount = simBones.Length;
            for (int i = 0; i < bCount; i++)
            {
                restWorldNodes[i] = ToSpringVec3(simBones[i].position);
            }

            restWorldNodes[bCount] = ToSpringVec3(simBones[bCount - 1].TransformPoint(tipLocalOffset));
        }

        private void AppendHostBodyColliders(ref int count)
        {
            if (bodyAnimator == null)
            {
                return;
            }

            float s = bodyModelScale;
            if (spine != null && chest != null)
            {
                AddMergedCapsule(ref count, spine.position, chest.position, 0.20f * s);
            }
            else if (chest != null)
            {
                AddMergedCapsule(ref count, chest.position, chest.position, 0.21f * s);
            }

            if (hips != null)
            {
                AddMergedCapsule(ref count, hips.position, hips.position, 0.19f * s);
            }

            if (head != null)
            {
                AddMergedCapsule(ref count, head.position, head.position, 0.15f * s);
            }

            if (leftUpperArm != null)
            {
                AddMergedCapsule(ref count, leftUpperArm.position, leftUpperArm.position, 0.11f * s);
            }

            if (rightUpperArm != null)
            {
                AddMergedCapsule(ref count, rightUpperArm.position, rightUpperArm.position, 0.11f * s);
            }
        }

        private void AddMergedCapsule(ref int count, Vector3 a, Vector3 b, float radius)
        {
            if (count >= mergedCapsules.Length)
            {
                return;
            }

            mergedCapsules[count++] = new SpringCapsule(ToSpringVec3(a), ToSpringVec3(b), radius);
        }

        private static SpringVec3 ToSpringVec3(Vector3 v) => new SpringVec3(v.x, v.y, v.z);
        private static Vector3 ToVector3(SpringVec3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
