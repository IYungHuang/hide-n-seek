using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Post-Animator <c>LateUpdate</c> driver for secondary-motion spring bone chains (capes / coat hems).
    /// Runs after <see cref="PlayerBodyView"/> (150) and <see cref="BodyPartSolver"/> (10000), and before test probes (11000).
    /// Respects <see cref="GrayboxGame.IsSimulationRunning"/>, resets bones to bind pose each frame to prevent twist drift,
    /// and pushes nodes clear of analytical torso, shoulder, thigh, and shin capsules with zero PhysX overhead.
    /// </summary>
    [DefaultExecutionOrder(10100)]
    public sealed class SpringBoneGroup : MonoBehaviour
    {
        private static readonly string[] ChainPrefixes = { "Cape_L_", "Cape_C_", "Cape_R_" };
        private static readonly string[] CoatHemPrefixes = { "CoatHem_FL_", "CoatHem_L_", "CoatHem_BL_", "CoatHem_BR_", "CoatHem_R_", "CoatHem_FR_" };
        private static readonly string[] BeltTiePrefixes = { "BeltTie_L_", "BeltTie_R_" };
        private const int BonesPerChain = 4;

        public SoftMaterialKind MaterialKind = SoftMaterialKind.HeavyCanvas;
        public SoftPhysicsMaterial PhysicsMaterial;
        public Vector3 ExternalWind;
        public bool AutoCollectObstacles = true;
        public string[] CustomChainPrefixes;
        public bool AutoInitializeOnStart;
        public SoftMaterialSpec ActiveMaterial { get; private set; }
        public SoftAcousticSpec ActiveAcousticSpec => PhysicsMaterial != null ? PhysicsMaterial.ToAcousticSpec() : SoftAcousticCatalog.For(MaterialKind);
        public SpringBoneSolver Solver { get; private set; }
        public int ChainCount => chains != null ? chains.Length : 0;
        public float TipSpeed { get; private set; }
        public bool IsFloorContacting { get; private set; }

        private Transform[][] chains;
        private Quaternion[][] restLocalRotations;
        private Vector3[][] localAimAxes;
        private Vector3[] tipLocalOffsets;

        private SpringVec3[][] restWorldNodes;
        private readonly SpringCapsule[] colliders = new SpringCapsule[24];
        private readonly SpringBox[] obstacleBoxes = new SpringBox[16];
        private int colliderCount;

        private Transform floorRoot;
        private Transform hips;
        private Transform spine;
        private Transform chest;
        private Transform neck;
        private Transform leftUpperArm;
        private Transform rightUpperArm;
        private Transform leftUpperLeg;
        private Transform leftLowerLeg;
        private Transform leftFoot;
        private Transform rightUpperLeg;
        private Transform rightLowerLeg;
        private Transform rightFoot;

        private Vector3 chestBackLocal = Vector3.back;
        private Vector3 hipsBackLocal = Vector3.back;
        private float modelScale = 1f;
        private float? floorYOverride;
        private Vector3 prevCenterTipWorld;
        private bool hasPrevTip;
        private bool initialized;

        private void Start()
        {
            if (AutoInitializeOnStart && !initialized)
            {
                Initialize(gameObject, GetComponentInParent<Animator>(), transform.root);
            }
        }

        public void SetFloorY(float floorY) => floorYOverride = floorY;

        public void SetExternalWind(Vector3 worldAccel) => ExternalWind = worldAccel;

        public void SetPhysicsMaterial(SoftPhysicsMaterial material)
        {
            PhysicsMaterial = material;
            if (material != null)
            {
                MaterialKind = material.BaseKind;
            }

            if (initialized && Solver != null)
            {
                ActiveMaterial = PhysicsMaterial != null ? PhysicsMaterial.ToSpec() : SoftMaterialCatalog.For(MaterialKind);
                Solver.Config = SpringBoneConfig.FromSpec(ActiveMaterial);
            }
        }

        /// <summary>
        /// Spawns a standalone cloth attachment from <c>Resources/</c> without binding to any character rig.
        /// </summary>
        public static SpringBoneGroup SpawnStandalone(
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

            GameObject instance = Object.Instantiate(prefab, parent);
            instance.name = prefab.name;
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = localRotation ?? Quaternion.identity;

            if (!string.IsNullOrEmpty(resourceMaterialPath))
            {
                Material mat = Resources.Load<Material>(resourceMaterialPath);
                if (mat != null)
                {
                    foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = mat;
                    }
                }
            }

            SpringBoneGroup group = instance.GetComponent<SpringBoneGroup>() ?? instance.AddComponent<SpringBoneGroup>();
            group.MaterialKind = material;
            group.SetFloorY(0f);
            group.Initialize(instance, bodyColliderAnimator, null);
            return group;
        }

        /// <summary>
        /// Initializes a <see cref="SpringBoneGroup"/> on <paramref name="capeRoot"/> while the character is standing in bind alignment.
        /// </summary>
        public static SpringBoneGroup Attach(GameObject capeRoot, Animator characterAnimator, Transform floorRoot)
        {
            if (capeRoot == null)
            {
                return null;
            }

            SpringBoneGroup group = capeRoot.GetComponent<SpringBoneGroup>() ?? capeRoot.AddComponent<SpringBoneGroup>();
            group.Initialize(capeRoot, characterAnimator, floorRoot);
            return group;
        }

        private void Initialize(GameObject capeRoot, Animator characterAnimator, Transform floor)
        {
            floorRoot = floor != null ? floor : capeRoot.transform;
            modelScale = characterAnimator != null ? Mathf.Max(0.01f, characterAnimator.transform.lossyScale.y) : 1f;

            var byName = new Dictionary<string, Transform>();
            foreach (Transform t in capeRoot.GetComponentsInChildren<Transform>(true))
            {
                byName[t.name] = t;
            }

            string[] activePrefixes = (CustomChainPrefixes != null && CustomChainPrefixes.Length > 0)
                ? CustomChainPrefixes
                : ChainPrefixes;

            var builtChains = new List<Transform[]>();
            for (int c = 0; c < activePrefixes.Length; c++)
            {
                var list = new List<Transform>();
                for (int b = 1; b <= BonesPerChain; b++)
                {
                    if (byName.TryGetValue(activePrefixes[c] + b, out Transform bone))
                    {
                        list.Add(bone);
                    }
                }

                if (list.Count >= 2)
                {
                    builtChains.Add(list.ToArray());
                }
            }

            if (builtChains.Count == 0 && (CustomChainPrefixes == null || CustomChainPrefixes.Length == 0))
            {
                for (int c = 0; c < CoatHemPrefixes.Length; c++)
                {
                    var list = new List<Transform>();
                    for (int b = 1; b <= BonesPerChain; b++)
                    {
                        if (byName.TryGetValue(CoatHemPrefixes[c] + b, out Transform bone))
                        {
                            list.Add(bone);
                        }
                    }

                    if (list.Count >= 2)
                    {
                        builtChains.Add(list.ToArray());
                    }
                }
            }

            int skirtChainCount = builtChains.Count;
            for (int c = 0; c < BeltTiePrefixes.Length; c++)
            {
                var list = new List<Transform>();
                for (int b = 1; b <= BonesPerChain; b++)
                {
                    if (byName.TryGetValue(BeltTiePrefixes[c] + b, out Transform bone))
                    {
                        list.Add(bone);
                    }
                }

                if (list.Count >= 2)
                {
                    builtChains.Add(list.ToArray());
                }
            }

            if (builtChains.Count == 0)
            {
                enabled = false;
                return;
            }

            chains = builtChains.ToArray();
            int cCount = chains.Length;
            restLocalRotations = new Quaternion[cCount][];
            localAimAxes = new Vector3[cCount][];
            tipLocalOffsets = new Vector3[cCount];
            restWorldNodes = new SpringVec3[cCount][];

            for (int c = 0; c < cCount; c++)
            {
                int bCount = chains[c].Length;
                restLocalRotations[c] = new Quaternion[bCount];
                localAimAxes[c] = new Vector3[bCount];
                restWorldNodes[c] = new SpringVec3[bCount + 1];

                for (int i = 0; i < bCount; i++)
                {
                    Transform bone = chains[c][i];
                    restLocalRotations[c][i] = bone.localRotation;

                    Vector3 worldSeg;
                    if (i + 1 < bCount)
                    {
                        worldSeg = chains[c][i + 1].position - bone.position;
                    }
                    else
                    {
                        // Terminal bone: extrapolate along previous bone segment direction & length.
                        Vector3 prevSeg = bone.position - chains[c][i - 1].position;
                        worldSeg = prevSeg.sqrMagnitude > 1e-8f ? prevSeg : Vector3.down * 0.175f;
                        tipLocalOffsets[c] = bone.InverseTransformVector(worldSeg);
                    }

                    Vector3 localDir = bone.InverseTransformDirection(worldSeg);
                    localAimAxes[c][i] = localDir.sqrMagnitude > 1e-8f ? localDir.normalized : Vector3.up;
                }
            }

            CaptureBindRestNodes();

            ActiveMaterial = PhysicsMaterial != null ? PhysicsMaterial.ToSpec() : SoftMaterialCatalog.For(MaterialKind);
            var links = new List<SpringLink>();
            if (skirtChainCount >= 2)
            {
                for (int c = 0; c < skirtChainCount - 1; c++)
                {
                    int nodeCount = Mathf.Min(restWorldNodes[c].Length, restWorldNodes[c + 1].Length);
                    for (int i = 1; i < nodeCount; i++)
                    {
                        float d = SpringVec3.Distance(restWorldNodes[c][i], restWorldNodes[c + 1][i]);
                        links.Add(new SpringLink(c, i, c + 1, i, d, ActiveMaterial.LateralMinRatio, ActiveMaterial.LateralMaxRatio));
                        if (i + 1 < nodeCount)
                        {
                            float diagA = SpringVec3.Distance(restWorldNodes[c][i], restWorldNodes[c + 1][i + 1]);
                            float diagB = SpringVec3.Distance(restWorldNodes[c + 1][i], restWorldNodes[c][i + 1]);
                            links.Add(new SpringLink(c, i, c + 1, i + 1, diagA, ActiveMaterial.LateralMinRatio, ActiveMaterial.LateralMaxRatio));
                            links.Add(new SpringLink(c + 1, i, c, i + 1, diagB, ActiveMaterial.LateralMinRatio, ActiveMaterial.LateralMaxRatio));
                        }
                    }
                }
            }

            Solver = new SpringBoneSolver(restWorldNodes, links.ToArray(), SpringBoneConfig.FromSpec(ActiveMaterial));
            CacheCharacterColliders(characterAnimator);
            initialized = true;
        }

        private void CacheCharacterColliders(Animator anim)
        {
            if (anim == null)
            {
                return;
            }

            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest) ?? spine;
            neck = anim.GetBoneTransform(HumanBodyBones.Neck) ?? chest;
            leftUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftUpperLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightUpperLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);

            Transform midCapeBone = chains[chains.Length / 2][0];
            Vector3 spineOrigin = chest != null ? chest.position : anim.transform.position;
            Vector3 toCape = Vector3.ProjectOnPlane(midCapeBone.position - spineOrigin, Vector3.up);
            Vector3 worldBack = toCape.sqrMagnitude > 1e-6f
                ? toCape.normalized
                : -(floorRoot != null ? floorRoot.forward : anim.transform.forward);
            if (chest != null)
            {
                Vector3 local = chest.InverseTransformDirection(worldBack);
                if (local.sqrMagnitude > 1e-6f)
                {
                    chestBackLocal = local.normalized;
                }
            }

            if (hips != null)
            {
                Vector3 local = hips.InverseTransformDirection(worldBack);
                if (local.sqrMagnitude > 1e-6f)
                {
                    hipsBackLocal = local.normalized;
                }
            }
        }

        private void OnEnable()
        {
            if (initialized)
            {
                SnapToRest();
            }
        }

        /// <summary>Resets all simulated cape bones and velocities to their animated rest pose.</summary>
        public void SnapToRest()
        {
            if (!initialized || Solver == null)
            {
                return;
            }

            ResetBonesToRestLocal();
            CaptureBindRestNodes();
            Solver.SnapToPose(restWorldNodes);
        }

        /// <summary>Returns the simulated world position of node <paramref name="node"/> in chain <paramref name="chain"/>.</summary>
        public Vector3 GetNodeWorldPosition(int chain, int node)
        {
            if (!initialized || Solver == null)
            {
                return Vector3.zero;
            }

            return ToVector3(Solver.GetNode(chain, node));
        }

        /// <summary>Copies the active analytical body colliders into <paramref name="buffer"/> and returns the count.</summary>
        public int GetColliderSnapshot(SpringCapsule[] buffer)
        {
            if (!initialized || buffer == null)
            {
                return 0;
            }

            BuildColliders();
            int n = Mathf.Min(colliderCount, buffer.Length);
            for (int i = 0; i < n; i++)
            {
                buffer[i] = colliders[i];
            }

            return n;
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

            ResetBonesToRestLocal();
            CaptureBindRestNodes();
            BuildColliders();

            int boxCount = 0;
            if (AutoCollectObstacles)
            {
                SoftObstacleCollider.CollectNearby(
                    transform.position,
                    1.6f * modelScale,
                    colliders,
                    ref colliderCount,
                    obstacleBoxes,
                    ref boxCount);
            }

            float floorY = floorYOverride ?? (floorRoot != null ? floorRoot.position.y : 0f);
            Vector3 totalWind = ExternalWind + SoftWindZone.SampleTotalWind(transform.position, Time.time);
            var wind = new SpringVec3(totalWind.x, totalWind.y, totalWind.z);
            Solver.Step(Time.deltaTime, restWorldNodes, colliders, colliderCount, floorY, wind, obstacleBoxes, boxCount);

            if (chains.Length > 0)
            {
                int midChain = chains.Length / 2;
                int tipNode = restWorldNodes[midChain].Length - 1;
                Vector3 tipWorld = ToVector3(Solver.GetNode(midChain, tipNode));
                float dt = Mathf.Max(1e-4f, Time.deltaTime);
                TipSpeed = hasPrevTip ? Vector3.Distance(tipWorld, prevCenterTipWorld) / dt : 0f;
                prevCenterTipWorld = tipWorld;
                hasPrevTip = true;
                IsFloorContacting = tipWorld.y <= floorY + Solver.Config.NodeRadius + 0.02f;
            }

            for (int c = 0; c < chains.Length; c++)
            {
                Transform[] chain = chains[c];
                for (int i = 0; i < chain.Length; i++)
                {
                    Transform bone = chain[i];
                    Vector3 currentAim = bone.TransformDirection(localAimAxes[c][i]);
                    Vector3 targetPos = ToVector3(Solver.GetNode(c, i + 1));
                    Vector3 targetDir = targetPos - bone.position;
                    if (currentAim.sqrMagnitude > 1e-6f && targetDir.sqrMagnitude > 1e-6f)
                    {
                        bone.rotation = Quaternion.FromToRotation(currentAim.normalized, targetDir.normalized) * bone.rotation;
                    }
                }
            }
        }

        private void ResetBonesToRestLocal()
        {
            for (int c = 0; c < chains.Length; c++)
            {
                for (int i = 0; i < chains[c].Length; i++)
                {
                    chains[c][i].localRotation = restLocalRotations[c][i];
                }
            }
        }

        private void CaptureBindRestNodes()
        {
            for (int c = 0; c < chains.Length; c++)
            {
                Transform[] chain = chains[c];
                int bCount = chain.Length;
                for (int i = 0; i < bCount; i++)
                {
                    restWorldNodes[c][i] = ToSpringVec3(chain[i].position);
                }

                Transform last = chain[bCount - 1];
                restWorldNodes[c][bCount] = ToSpringVec3(last.TransformPoint(tipLocalOffsets[c]));
            }
        }

        private void BuildColliders()
        {
            colliderCount = 0;
            float s = modelScale;

            if (spine != null && neck != null)
            {
                Vector3 backDir = chest != null ? chest.TransformDirection(chestBackLocal).normalized : Vector3.back;
                AddCapsule(spine.position + backDir * (0.048f * s), neck.position + backDir * (0.028f * s), 0.168f * s);
                if (hips != null)
                {
                    Vector3 midBack = (spine.position + hips.position) * 0.5f + backDir * (0.058f * s);
                    AddCapsule(midBack, midBack, 0.168f * s);
                }
            }

            if (hips != null)
            {
                Vector3 pelvisBack = hips.TransformDirection(hipsBackLocal).normalized;
                Vector3 center = hips.position + pelvisBack * (0.060f * s);
                AddCapsule(center, center, 0.172f * s);
            }

            if (leftUpperArm != null)
            {
                AddCapsule(leftUpperArm.position, leftUpperArm.position, PartRadii.Survivor.UpperArm * s);
            }

            if (rightUpperArm != null)
            {
                AddCapsule(rightUpperArm.position, rightUpperArm.position, PartRadii.Survivor.UpperArm * s);
            }

            if (leftUpperLeg != null && leftLowerLeg != null)
            {
                AddCapsule(leftUpperLeg.position, leftLowerLeg.position, PartRadii.Survivor.UpperLeg * s);
            }

            if (rightUpperLeg != null && rightLowerLeg != null)
            {
                AddCapsule(rightUpperLeg.position, rightLowerLeg.position, PartRadii.Survivor.UpperLeg * s);
            }

            if (leftLowerLeg != null && leftFoot != null)
            {
                AddCapsule(leftLowerLeg.position, leftFoot.position, PartRadii.Survivor.LowerLeg * s);
            }

            if (rightLowerLeg != null && rightFoot != null)
            {
                AddCapsule(rightLowerLeg.position, rightFoot.position, PartRadii.Survivor.LowerLeg * s);
            }
        }

        private void AddCapsule(Vector3 a, Vector3 b, float radius)
        {
            if (colliderCount >= colliders.Length)
            {
                return;
            }

            colliders[colliderCount++] = new SpringCapsule(ToSpringVec3(a), ToSpringVec3(b), radius);
        }

        private static SpringVec3 ToSpringVec3(Vector3 v) => new SpringVec3(v.x, v.y, v.z);
        private static Vector3 ToVector3(SpringVec3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
