using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// High-craft 3D doorway overhead bulkhead lamp bolted flush onto the upper steel lintel face of every
    /// <c>BunkerDoorFrame</c>, breached opening, and <c>ExitGate</c>.
    /// Uses the Blender-forged 2K PBR <c>ExplosionProofLamp.fbx</c> fixture with its native <c>BulbGlass</c>
    /// dome lit directly from inside the iron cage (zero floating spheres, zero crude boxes, zero colliders),
    /// paired with a <see cref="LightType.Spot"/>, soft <see cref="LightType.Point"/>, subtle
    /// <see cref="VolumetricLightShaft"/> cone originating right from the glass dome, and deterministic horror
    /// ballast flicker (<see cref="DoorwayLampFlicker"/>).
    /// </summary>
    public sealed class DoorwayVestibule : MonoBehaviour
    {
        public const float MaxVestibuleDepth = 0.56f;
        public const float ClearHalfWidth = 0.92f;
        public const float ClearHeadroom = 2.58f;
        public const float OpenSpotIntensity = 3.6f;
        public const float OpenSpotRange = 6.8f;
        public const float OpenPointIntensity = 1.45f;
        public const float OpenPointRange = 4.6f;

        private static readonly Dictionary<string, Material> cachedBulbMaterials = new Dictionary<string, Material>();

        /// <summary>
        /// Attaches a real 3D caged <c>ExplosionProofLamp</c> overhead fixture bolted flush onto the steel
        /// doorframe lintel at <paramref name="midpoint"/> facing <paramref name="inward"/> into the room.
        /// Every doorway is powered ON; ~35% (and locked/closed doors) sputter ominously.
        /// </summary>
        public static GameObject Attach(
            Transform parent,
            Vector3 midpoint,
            Vector3 inward,
            RoomArchetypeId archetype,
            bool isLockedOrClosed)
        {
            Vector3 flatInward = new Vector3(inward.x, 0f, inward.z);
            if (flatInward.sqrMagnitude < 0.0001f)
            {
                flatInward = Vector3.forward;
            }
            else
            {
                flatInward.Normalize();
            }

            var root = new GameObject($"DoorwayLamp_{archetype}");
            root.layer = GrayboxLayers.TallWall;
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.position = midpoint;
            root.transform.rotation = Quaternion.LookRotation(flatInward, Vector3.up);

            DoorwayVestibule vestibule = root.AddComponent<DoorwayVestibule>();
            vestibule.BuildFixture(midpoint, archetype, isLockedOrClosed);
            return root;
        }

        private void BuildFixture(Vector3 worldMidpoint, RoomArchetypeId archetype, bool isLockedOrClosed)
        {
            Color lampColor = IndicatorColorFor(archetype);
            Material bulbMat = GetHdrBulbMaterial(archetype);

            // Mount a physical dark-iron wall flange + 90° conduit L-bracket arm bolted directly into the
            // solid steel upper doorframe header (y = 3.44m, z = 0.24..0.52m), suspending ExplosionProofLamp
            // vertically downward in its natural upright pendant orientation (zero floating, zero sideways tilt).
            const float bracketY = 3.44f;
            const float lampZ = 0.50f;

            Material bracketMat = GetBracketMetalMaterial();
            // Wall mounting flange bolted flush into BunkerDoorFrame upper steel header
            CreateBracketPart("LampWallFlange", new Vector3(0f, bracketY, 0.34f), new Vector3(0.20f, 0.16f, 0.14f), bracketMat);
            // Horizontal steel conduit arm extending out from the doorframe lintel to the pendant top
            CreateBracketPart("LampConduitArm", new Vector3(0f, bracketY, 0.43f), new Vector3(0.055f, 0.055f, 0.20f), bracketMat);
            // Vertical drop collar meeting the top of ExplosionProofLamp
            CreateBracketPart("LampDropCollar", new Vector3(0f, bracketY - 0.04f, lampZ), new Vector3(0.08f, 0.09f, 0.08f), bracketMat);

            Renderer bulbGlassRenderer = null;
            Renderer filamentRenderer = null;

            GameObject lampPrefab = TerrainArtCatalog.LoadModel("ExplosionProofLamp");
            if (lampPrefab != null)
            {
                var mount = new GameObject("BulkheadLampMount");
                mount.layer = GrayboxLayers.TallWall;
                mount.transform.SetParent(transform, false);
                mount.transform.localPosition = new Vector3(0f, bracketY - 0.06f, lampZ);
                mount.transform.localRotation = Quaternion.identity; // Natural vertical hanging orientation
                mount.transform.localScale = Vector3.one * 0.70f;

                GameObject fixture = Instantiate(lampPrefab, mount.transform, false);
                fixture.name = "ExplosionProofDoorLamp";
                TerrainArtCatalog.ApplyPropMaterials(fixture);

                foreach (Transform t in fixture.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = GrayboxLayers.TallWall;
                }

                foreach (Collider c in fixture.GetComponentsInChildren<Collider>(true))
                {
                    DestroyImmediate(c);
                }

                // Light up the fixture's own native BulbGlass dome & InnerFilament inside the iron cage
                foreach (Renderer r in fixture.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    string objName = r.gameObject.name;
                    bool isBulbMesh = objName.IndexOf("BulbGlass", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || objName.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        bool isEmissiveMat = mats[i] != null &&
                            (mats[i].name.IndexOf("InnerFilament", System.StringComparison.OrdinalIgnoreCase) >= 0
                             || mats[i].name.IndexOf("Filament", System.StringComparison.OrdinalIgnoreCase) >= 0
                             || mats[i].name.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) >= 0);
                        if (isBulbMesh || isEmissiveMat)
                        {
                            mats[i] = bulbMat;
                            changed = true;
                            if (isBulbMesh)
                            {
                                bulbGlassRenderer = r;
                            }
                            else
                            {
                                filamentRenderer = r;
                            }
                        }
                    }
                    if (changed)
                    {
                        r.sharedMaterials = mats;
                    }
                }
            }

            // World-accurate light origin right inside the hanging BulbGlass dome (0.20m below bracket collar)
            Vector3 bulbOrigin = new Vector3(0f, bracketY - 0.24f, lampZ);

            // 1. Downward cone SpotLight originating directly from the hanging BulbGlass dome onto doorframe & threshold
            var spotObj = new GameObject("DoorLamp_SpotLight");
            spotObj.transform.SetParent(transform, false);
            spotObj.transform.localPosition = bulbOrigin;
            spotObj.transform.localRotation = Quaternion.Euler(82f, 0f, 0f);
            Light spot = spotObj.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = lampColor;
            spot.intensity = OpenSpotIntensity;
            spot.range = OpenSpotRange;
            spot.spotAngle = 92f;
            spot.shadows = LightShadows.None;

            // Subtle physical volumetric haze cone emerging directly from the hanging glass cage
            VolumetricLightShaft.AttachToSpotlight(spotObj.transform, length: 2.55f, topRadius: 0.08f, bottomRadius: 0.96f, color: lampColor, peakAlpha: 0.048f);

            // 2. Soft local PointLight at the glass dome so the iron cage & surrounding steel lintel catch colored specular light
            var pointObj = new GameObject("DoorLamp_FillLight");
            pointObj.transform.SetParent(transform, false);
            pointObj.transform.localPosition = bulbOrigin + new Vector3(0f, -0.05f, 0.14f);
            Light point = pointObj.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = lampColor;
            point.intensity = OpenPointIntensity;
            point.range = OpenPointRange;
            point.shadows = LightShadows.None;

            // 3. Deterministic horror ballast flicker: 100% of doors stay powered ON, while ~35% sputter ominously
            int hash = HashPosition(worldMidpoint, transform.forward);
            bool flickers = isLockedOrClosed || (Mathf.Abs(hash) % 100) < 35;
            DoorwayLampFlicker flicker = gameObject.AddComponent<DoorwayLampFlicker>();
            flicker.Configure(
                spot,
                point,
                bulbGlassRenderer,
                filamentRenderer != bulbGlassRenderer ? filamentRenderer : null,
                lampColor,
                OpenSpotIntensity,
                OpenPointIntensity,
                flickers,
                (Mathf.Abs(hash) % 1000) * 0.037f);
        }

        private static int HashPosition(Vector3 pos, Vector3 dir)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + Mathf.RoundToInt(pos.x * 10f);
                h = h * 31 + Mathf.RoundToInt(pos.z * 10f);
                h = h * 31 + Mathf.RoundToInt(dir.x * 10f);
                h = h * 31 + Mathf.RoundToInt(dir.z * 10f);
                return h;
            }
        }

        private static Material bracketMetalMat;

        private void CreateBracketPart(string partName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = partName;
            part.layer = GrayboxLayers.TallWall;
            DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            Renderer r = part.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static Material GetBracketMetalMaterial()
        {
            if (bracketMetalMat == null)
            {
                bracketMetalMat = new Material(TerrainArtCatalog.GetPbrMaterial(
                    "Props/Prop_CastIron", new Color(0.18f, 0.20f, 0.22f), 0.78f, 0.42f, false, 1.0f));
                bracketMetalMat.name = "DoorLamp_BracketIron";
            }
            return bracketMetalMat;
        }

        public static Color IndicatorColorFor(RoomArchetypeId archetype)
        {
            // High-chroma industrial signal-glass colors so each room archetype remains unmistakably distinct
            // even after ACES filmic tonemapping and Chapter 1's 0.62 archival desaturation.
            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    return new Color(1.00f, 0.34f, 0.04f); // Deep candle amber-orange
                case RoomArchetypeId.QuarantineWard:
                    return new Color(0.08f, 1.00f, 0.26f); // Vivid bio-clinical emerald green
                case RoomArchetypeId.Observatory:
                    return new Color(0.14f, 1.00f, 0.46f); // 1965 CRT phosphor green
                case RoomArchetypeId.SubterraneanLavatory:
                    return new Color(0.04f, 0.92f, 1.00f); // Damp fluorescent cyan-teal
                case RoomArchetypeId.BlackoutSubstation:
                    return new Color(1.00f, 0.06f, 0.04f); // High-voltage emergency crimson red
                case RoomArchetypeId.FloodedPump:
                    return new Color(0.08f, 0.42f, 1.00f); // Deep marine cobalt blue
                case RoomArchetypeId.DrillingTunnel:
                    return new Color(1.00f, 0.46f, 0.02f); // Mining sodium-orange
                case RoomArchetypeId.VentilationAtrium:
                    return new Color(0.26f, 0.72f, 1.00f); // Cold shaft ice-blue
                case RoomArchetypeId.CagedInspection:
                    return new Color(1.00f, 0.84f, 0.04f); // Caution signal yellow
                default:
                    return new Color(1.00f, 0.68f, 0.26f); // 1965 warm incandescent tungsten
            }
        }

        private static Material GetHdrBulbMaterial(RoomArchetypeId archetype)
        {
            string key = $"DoorLampBulb_{archetype}";
            if (cachedBulbMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Color c = IndicatorColorFor(archetype);
            var mat = new Material(Shader.Find("Standard")) { name = key, color = c };
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Glossiness", 0.88f);
            mat.EnableKeyword("_EMISSION");
            // Warm frosted-glass HDR glow inside the iron cage (balanced to avoid blocky Kawase halo)
            mat.SetColor("_EmissionColor", c.linear * 2.35f);
            mat.enableInstancing = true;
            cachedBulbMaterials[key] = mat;
            return mat;
        }
    }

    /// <summary>
    /// Subtle analog 1965 ballast flicker for doorway lamps: steady lamps gently breathe (±4%),
    /// while faulty horror lamps periodically sputter down to 22–45% with crisp double-blinks
    /// (never permanently dark, so every doorway remains clearly identifiable).
    /// </summary>
    public sealed class DoorwayLampFlicker : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Light spotLight;
        private Light pointLight;
        private Renderer primaryBulb;
        private Renderer secondaryBulb;
        private Color baseLinearEmission;
        private float baseSpotIntensity;
        private float basePointIntensity;
        private bool faultyFlicker;
        private float phase;
        private MaterialPropertyBlock mpb;

        public void Configure(
            Light spot,
            Light point,
            Renderer bulbA,
            Renderer bulbB,
            Color lampColor,
            float spotIntensity,
            float pointIntensity,
            bool isFaulty,
            float seedPhase)
        {
            spotLight = spot;
            pointLight = point;
            primaryBulb = bulbA;
            secondaryBulb = bulbB;
            baseLinearEmission = lampColor.linear * 2.35f;
            baseSpotIntensity = spotIntensity;
            basePointIntensity = pointIntensity;
            faultyFlicker = isFaulty;
            phase = seedPhase;
            mpb = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float t = Time.time + phase;
            float mult;

            if (!faultyFlicker)
            {
                mult = 0.96f + 0.04f * Mathf.Sin(t * 2.7f);
            }
            else
            {
                float cycle = Mathf.Repeat(t, 4.6f);
                if (cycle < 0.09f)
                {
                    mult = 0.24f;
                }
                else if (cycle < 0.17f)
                {
                    mult = 1.06f;
                }
                else if (cycle < 0.28f)
                {
                    mult = 0.34f;
                }
                else if (cycle > 2.40f && cycle < 2.52f)
                {
                    mult = 0.42f;
                }
                else
                {
                    mult = 0.92f + 0.08f * Mathf.PerlinNoise(t * 9.5f, phase);
                }
            }

            if (spotLight != null)
            {
                spotLight.intensity = baseSpotIntensity * mult;
            }
            if (pointLight != null)
            {
                pointLight.intensity = basePointIntensity * mult;
            }

            if (mpb != null)
            {
                mpb.SetColor(EmissionColorId, baseLinearEmission * mult);
                if (primaryBulb != null)
                {
                    primaryBulb.SetPropertyBlock(mpb);
                }
                if (secondaryBulb != null)
                {
                    secondaryBulb.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
