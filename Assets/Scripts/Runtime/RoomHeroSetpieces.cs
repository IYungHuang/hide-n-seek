using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum MegaChamberRole
    {
        None = 0,
        Primary = 1,   // Focal end (e.g. Cathedral Altar end / Deep Ward end)
        Secondary = 2  // Nave / Approach end facing Primary across the merged open edge
    }

    /// <summary>
    /// Spawns narrative, sightline-breaking hero setpieces for D-6 Subterranean Chapel and D-7 Quarantine Ward
    /// (supporting both single-hex rooms and 26m merged multi-hex Mega Chambers)
    /// as children of <see cref="Room"/> so they rotate and move intact with B-029 reconfiguration.
    /// </summary>
    public static class RoomHeroSetpieces
    {
        private static Material chainMat;
        private static Material curtainMat;
        private static Material curtainRailMat;

        public static GameObject SpawnForRoom(
            Room room,
            RoomArchetypeAssignment assignment,
            float ceilingHeight = 5.4f,
            MegaChamberRole megaRole = MegaChamberRole.None,
            float megaAxisYaw = 0f)
        {
            if (room == null)
            {
                return null;
            }

            if (assignment.Archetype != RoomArchetypeId.SubterraneanChapel
                && assignment.Archetype != RoomArchetypeId.QuarantineWard)
            {
                return null;
            }

            HeroPropCatalog catalog = HeroPropCatalog.Load();
            if (catalog == null)
            {
                return null;
            }

            Transform existing = room.transform.Find("HeroSetpiece");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("HeroSetpiece");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;
            float yaw = megaRole != MegaChamberRole.None ? megaAxisYaw : assignment.LayoutRotationStep * 60f;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            if (assignment.Archetype == RoomArchetypeId.SubterraneanChapel)
            {
                BuildSubterraneanChapel(root.transform, catalog, ceilingHeight, megaRole);
            }
            else if (assignment.Archetype == RoomArchetypeId.QuarantineWard)
            {
                BuildQuarantineWard(root.transform, catalog, ceilingHeight, megaRole);
            }

            return root;
        }

        private static void BuildSubterraneanChapel(Transform parent, HeroPropCatalog catalog, float ceilingHeight, MegaChamberRole megaRole)
        {
            bool hasAltar = megaRole != MegaChamberRole.Secondary;

            // 1. Focal point: Stone/iron altar table + bronze chalice on the sanctuary end (+Z)
            if (hasAltar)
            {
                float altarZ = megaRole == MegaChamberRole.Primary ? 2.45f : 1.85f;
                if (catalog.ChapelAltarTable != null)
                {
                    SpawnGroundedProp(catalog.ChapelAltarTable, "Chapel_AltarTable", parent,
                        new Vector3(0f, 0f, altarZ), 180f, new Vector3(1.62f, 1.02f, 0.88f));
                }

                if (catalog.GothicChalice != null)
                {
                    SpawnVisualProp(catalog.GothicChalice, "Chapel_GothicChalice", parent,
                        new Vector3(0.05f, 1.03f, altarZ - 0.03f), 25f);
                }
            }

            // 2. Monumental overhead censer suspended from vaulted ceiling (up to 8.5m!)
            if (catalog.GothicCenser != null)
            {
                EnsureMaterials();
                float anchorY = Mathf.Max(3.6f, ceilingHeight - 0.16f);
                float censerTopY = ceilingHeight > 6.5f ? 3.35f : 2.95f;
                float chainLen = Mathf.Max(0.25f, anchorY - censerTopY);

                var pivot = new GameObject("Chapel_HangingCenserPivot");
                pivot.transform.SetParent(parent, false);
                pivot.transform.localPosition = new Vector3(0.10f, anchorY, megaRole == MegaChamberRole.Secondary ? 0.8f : 0.10f);

                GameObject chain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                chain.name = "CenserChain";
                Object.DestroyImmediate(chain.GetComponent<Collider>());
                chain.transform.SetParent(pivot.transform, false);
                chain.transform.localPosition = new Vector3(0f, -chainLen * 0.5f, 0f);
                chain.transform.localScale = new Vector3(0.028f, chainLen * 0.5f, 0.028f);
                Renderer cr = chain.GetComponent<Renderer>();
                if (cr != null) cr.sharedMaterial = chainMat;

                GameObject censer = Object.Instantiate(catalog.GothicCenser, pivot.transform, false);
                censer.name = "Chapel_GothicCenser";
                censer.transform.localPosition = new Vector3(0f, -chainLen, 0f);
                censer.transform.localRotation = Quaternion.identity;

                pivot.AddComponent<HangingCenserSway>();
            }

            // 3. Pew rows flanking a grand central aisle (+Z faces altar)
            if (catalog.BrokenChurchPew != null)
            {
                if (megaRole == MegaChamberRole.Secondary)
                {
                    // Cathedral nave approach: 4 pews lining the 13m nave toward the open arch
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.30f, 0f, 1.45f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.30f, 0f, 1.45f), 3f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-2.30f, 0f, -0.55f), -5f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(2.30f, 0f, -0.55f), 8f, new Vector3(1.66f, 0.92f, 0.58f));
                }
                else if (megaRole == MegaChamberRole.Primary)
                {
                    // Sanctuary end: 2 front pews framing the altar
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.30f, 0f, -1.10f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.30f, 0f, -1.10f), -4f, new Vector3(1.66f, 0.92f, 0.58f));
                }
                else
                {
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L1", parent,
                        new Vector3(-2.10f, 0f, -0.35f), 0f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R1", parent,
                        new Vector3(2.10f, 0f, -0.35f), 4f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_L2", parent,
                        new Vector3(-2.15f, 0f, -1.95f), -6f, new Vector3(1.66f, 0.92f, 0.58f));
                    SpawnGroundedProp(catalog.BrokenChurchPew, "Chapel_Pew_R2", parent,
                        new Vector3(2.10f, 0f, -1.95f), 9f, new Vector3(1.66f, 0.92f, 0.58f));
                }
            }
        }

        private static void BuildQuarantineWard(Transform parent, HeroPropCatalog catalog, float ceilingHeight, MegaChamberRole megaRole)
        {
            // 1. Staggered hospital beds breaking straight sightlines across the room while leaving wide navigable lanes
            if (catalog.RustyHospitalBed != null)
            {
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_A", parent,
                    new Vector3(-2.05f, 0f, 1.35f), 90f, new Vector3(2.00f, 0.95f, 0.92f));
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_B", parent,
                    new Vector3(2.05f, 0f, -0.25f), -90f, new Vector3(2.00f, 0.95f, 0.92f));
                SpawnGroundedProp(catalog.RustyHospitalBed, "Ward_Bed_C", parent,
                    new Vector3(-1.95f, 0f, -1.85f), 84f, new Vector3(2.00f, 0.95f, 0.92f));
            }

            // 2. Functional bedside medical carts paired logically with beds
            if (catalog.MedicalCart != null)
            {
                SpawnGroundedProp(catalog.MedicalCart, "Ward_Cart_A", parent,
                    new Vector3(-0.75f, 0f, 1.85f), 18f, new Vector3(0.90f, 0.95f, 0.56f));
                SpawnGroundedProp(catalog.MedicalCart, "Ward_Cart_B", parent,
                    new Vector3(0.80f, 0f, -1.35f), -140f, new Vector3(0.90f, 0.95f, 0.56f));
            }

            // 3. Soft sight-blocking pleated hospital curtains tucked beside beds (walk-through, zero collider)
            EnsureMaterials();
            BuildCurtainDivider(parent, "Ward_Curtain_1", new Vector3(-1.35f, 0f, 0.40f), 8f, 1.55f, ceilingHeight);
            BuildCurtainDivider(parent, "Ward_Curtain_2", new Vector3(1.45f, 0f, -1.25f), -12f, 1.50f, ceilingHeight);
        }

        private static void BuildCurtainDivider(Transform parent, string name, Vector3 localPos, float yawDeg, float width, float ceilingHeight)
        {
            const float railY = 2.65f;
            const float bottomY = 0.28f;
            float curtainH = railY - bottomY;

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Overhead track rail
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "CurtainRail";
            Object.DestroyImmediate(rail.GetComponent<Collider>());
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = new Vector3(0f, railY, 0f);
            rail.transform.localScale = new Vector3(width + 0.1f, 0.04f, 0.04f);
            Renderer rr = rail.GetComponent<Renderer>();
            if (rr != null) rr.sharedMaterial = curtainRailMat;

            // Two thin vertical drop rods from ceiling to rail
            float rodH = Mathf.Max(0.2f, ceilingHeight - railY);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rod.name = side < 0 ? "RailDropRod_L" : "RailDropRod_R";
                Object.DestroyImmediate(rod.GetComponent<Collider>());
                rod.layer = GrayboxLayers.Ceiling;
                rod.transform.SetParent(root.transform, false);
                rod.transform.localPosition = new Vector3(side * (width * 0.45f), railY + rodH * 0.5f, 0f);
                rod.transform.localScale = new Vector3(0.02f, rodH * 0.5f, 0.02f);
                Renderer dr = rod.GetComponent<Renderer>();
                if (dr != null) dr.sharedMaterial = curtainRailMat;
            }

            // Soft pleated fabric sheet (zero collider — players and oni can walk straight through while breaking direct sightlines)
            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "CurtainSheet";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(root.transform, false);
            sheet.transform.localPosition = new Vector3(0f, bottomY + curtainH * 0.5f, 0f);
            sheet.transform.localScale = new Vector3(width, curtainH, 0.012f);
            Renderer sr = sheet.GetComponent<Renderer>();
            if (sr != null) sr.sharedMaterial = curtainMat;
        }

        private static GameObject SpawnGroundedProp(
            GameObject prefab,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            float yawDeg,
            Vector3 colliderSize)
        {
            // Neutral root carries position, yaw, and upright collider; child prefab keeps its own FBX axis-conversion rotation (-90 X).
            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject visual = Object.Instantiate(prefab, root.transform, false);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);
            col.size = colliderSize;
            return root;
        }

        private static GameObject SpawnVisualProp(
            GameObject prefab,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            float yawDeg)
        {
            var root = new GameObject(instanceName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject visual = Object.Instantiate(prefab, root.transform, false);
            visual.name = "Model";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = prefab.transform.localRotation;
            return root;
        }

        private static void EnsureMaterials()
        {
            if (chainMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            chainMat = new Material(standard) { name = "Mat_CenserChain", color = new Color(0.20f, 0.16f, 0.12f, 1f) };
            chainMat.SetFloat("_Metallic", 0.78f);
            chainMat.SetFloat("_Glossiness", 0.36f);

            curtainRailMat = new Material(standard) { name = "Mat_CurtainRail", color = new Color(0.45f, 0.48f, 0.47f, 1f) };
            curtainRailMat.SetFloat("_Metallic", 0.75f);
            curtainRailMat.SetFloat("_Glossiness", 0.50f);

            curtainMat = new Material(standard) { name = "Mat_QuarantineCurtain", color = Color.white };
            curtainMat.SetTexture("_MainTex", CreatePleatedCurtainTexture());
            curtainMat.SetFloat("_Metallic", 0.0f);
            curtainMat.SetFloat("_Glossiness", 0.08f);
        }

        private static Texture2D CreatePleatedCurtainTexture()
        {
            const int w = 256;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
            var pixels = new Color32[w * h];
            uint hash = 0x517CC1B7u;
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                // Bottom damp/grime gradient
                float grime = Mathf.Lerp(0.58f, 1.0f, Mathf.SmoothStep(0f, 0.45f, ny));
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    // Vertical fabric pleats
                    float pleat = 0.78f + 0.22f * Mathf.Sin(nx * Mathf.PI * 16f);
                    hash ^= hash << 13; hash ^= hash >> 17; hash ^= hash << 5;
                    float weave = 0.95f + ((hash & 31) / 31f) * 0.10f;
                    float shade = pleat * grime * weave;
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(118f * shade), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(124f * shade), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(104f * shade), 0, 255);
                    pixels[y * w + x] = new Color32(r, g, b, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }

    /// <summary>Subtle pendulum sway for hanging chapel censers.</summary>
    public sealed class HangingCenserSway : MonoBehaviour
    {
        public float AmplitudeDegrees = 4.2f;
        public float PeriodSeconds = 4.4f;
        private float phase;

        private void Awake()
        {
            phase = (transform.position.x * 0.7f + transform.position.z * 1.1f);
        }

        private void Update()
        {
            float t = Time.time * (Mathf.PI * 2f / Mathf.Max(0.5f, PeriodSeconds)) + phase;
            float pitch = Mathf.Sin(t) * AmplitudeDegrees;
            float roll = Mathf.Cos(t * 0.73f) * (AmplitudeDegrees * 0.45f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, roll);
        }
    }
}
