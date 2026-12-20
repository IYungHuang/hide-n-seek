using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Resources-loadable catalog referencing the 5 rigged 4K character prefabs under <c>Assets/Art/Characters/</c>
    /// so Standalone macOS builds include them automatically without modifying <c>Graybox.unity</c> or moving LFS assets.
    /// </summary>
    public sealed class EcologyCharacterCatalog : ScriptableObject
    {
        public const string ResourcesPath = "Characters/EcologyCharacterCatalog";

        public GameObject MaleSurvivorBase_v1;
        public GameObject TallNun_v1;
        public GameObject DarkPriest_v1;
        public GameObject HeavyMalePatient_v1;
        public GameObject HeavyFemalePatient_v1;
        public GameObject LeadSuitDriller_v1;
        public GameObject ContainmentStalker_v1;
        public GameObject FemaleSurvivor_v1;

        private static EcologyCharacterCatalog cached;

        public bool HasAllFivePrefabs =>
            MaleSurvivorBase_v1 != null
            && TallNun_v1 != null
            && DarkPriest_v1 != null
            && HeavyMalePatient_v1 != null
            && HeavyFemalePatient_v1 != null;

        public bool HasP0Onis =>
            LeadSuitDriller_v1 != null
            && ContainmentStalker_v1 != null;

        public static EcologyCharacterCatalog Load()
        {
            if (cached == null)
            {
                cached = Resources.Load<EcologyCharacterCatalog>(ResourcesPath);
            }

            return cached;
        }

        public static void ClearCache()
        {
            cached = null;
        }

        public GameObject GetPrefab(EcologyCharacterId id)
        {
            switch (id)
            {
                case EcologyCharacterId.MaleSurvivorBase_v1:
                    return MaleSurvivorBase_v1;
                case EcologyCharacterId.TallNun_v1:
                    return TallNun_v1;
                case EcologyCharacterId.DarkPriest_v1:
                    return DarkPriest_v1;
                case EcologyCharacterId.HeavyMalePatient_v1:
                    return HeavyMalePatient_v1;
                case EcologyCharacterId.HeavyFemalePatient_v1:
                    return HeavyFemalePatient_v1;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Clean grounded silhouette fallback used when <see cref="ResourcesPath"/> is absent in isolated unit tests.
        /// Feet sit at local <c>y = 0</c> and all colliders are stripped so it never interferes with room physics.
        /// </summary>
        public static GameObject CreateFallbackVisual(EcologyCharacterId id, EntityFaction faction, Transform parent)
        {
            float height = id == EcologyCharacterId.TallNun_v1 ? 2.05f
                : id == EcologyCharacterId.DarkPriest_v1 ? 1.90f
                : 1.78f;
            float radius = faction == EntityFaction.DegradedPatient ? 0.34f : 0.27f;

            GameObject root = new GameObject("FallbackVisual_" + id);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "SilhouetteCapsule";
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);

            Collider col = body.GetComponent<Collider>();
            if (col != null)
            {
                Object.Destroy(col);
            }

            MeshRenderer mr = body.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader != null)
                {
                    Material mat = new Material(shader)
                    {
                        name = "EcologyFallback_" + id,
                        color = faction == EntityFaction.DivineDegraded
                            ? new Color(0.14f, 0.13f, 0.16f)
                            : new Color(0.32f, 0.34f, 0.31f)
                    };
                    mat.SetFloat("_Glossiness", 0.22f);
                    mr.sharedMaterial = mat;
                }
            }

            return root;
        }
    }
}
