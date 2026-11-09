using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The concrete of a broken wall that is not a <see cref="Rubble"/> piece (D-082, the user's pick 2026-11-09, option B): a cloud of dust
    /// when it breaks, and a layer of grit on the floor either side that stays until the round is reset. Looks only: no collider, no rule
    /// reads them. All sizes and colours are set values.
    /// </summary>
    public static class RubbleDust
    {
        /// <summary>How far the grit reaches into a room from the wall's face (m), and how long the dust takes to settle (s).</summary>
        public const float GritDepth = 1.5f;
        public const float DustSeconds = 2.8f;

        private const float GritLift = 0.006f;
        private const int GritTexels = 256;
        // Concrete, a beige grey (the smoke's own sheet is neutral; the particle colour tints it).
        private static readonly Color DustColour = new Color(0.78f, 0.74f, 0.67f, 1f);
        private static readonly Color GritColour = new Color(0.58f, 0.56f, 0.52f, 1f);

        private static readonly List<GameObject> shown = new List<GameObject>();
        private static Material gritMaterial;

        /// <summary>The grit layers and dust clouds there are now.</summary>
        public static int Count
        {
            get
            {
                shown.RemoveAll(g => g == null);
                return shown.Count;
            }
        }

        /// <summary>The most opaque a puff of dust starts (the user, 2026-11-09: dust is never as thick as the grenade's smoke).</summary>
        public const float MaxAlpha = 0.35f;

        /// <summary>The puffs of one break: about a quarter of one second of a canister's pour (<see cref="SmokeView.PourPerSecond"/>), in one burst, not a stream.</summary>
        public static readonly int Puffs = Mathf.RoundToInt(SmokeView.PourPerSecond * 0.25f);

        /// <summary>
        /// A cloud of dust out of the whole opening, both ways: <paramref name="middle"/> is the wall's middle, <paramref name="normal"/> across it.
        /// It is drawn with <see cref="SmokeLook"/> (the user, 2026-11-09), in concrete beige-grey, thin and brief; it is only a picture, never in
        /// the smoke field, so nothing is hidden by it.
        /// </summary>
        public static ParticleSystem Burst(Vector3 middle, Vector3 normal, float width, float height)
        {
            GameObject cloud = new GameObject("RubbleDust");
            cloud.transform.SetPositionAndRotation(middle, Quaternion.LookRotation(normal, Vector3.up));
            ParticleSystem ps = cloud.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // a new system plays at once; its duration can only change while stopped
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(DustSeconds * 0.7f, DustSeconds);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(DustColour.r, DustColour.g, DustColour.b, MaxAlpha * 0.6f), new Color(DustColour.r, DustColour.g, DustColour.b, MaxAlpha));
            main.gravityModifier = 0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, Puffs) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, height, 0.3f);
            shape.randomDirectionAmount = 1f;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
            colour.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            SmokeLook.Apply(ps, 0.2f, 0.3f, Mathf.Max(width, height) * 0.5f);
            ps.Play();
            shown.Add(cloud);
            return ps;
        }

        /// <summary>
        /// A layer of grit on <paramref name="room"/>'s floor in front of the wall: <paramref name="foot"/> is the middle of the wall's face at
        /// the floor, <paramref name="inward"/> into the room. It lies under the room, so it moves with it.
        /// </summary>
        public static GameObject Grit(Room room, Vector3 foot, Vector3 inward, float width)
        {
            inward.y = 0f;
            inward.Normalize();
            GameObject grit = GameObject.CreatePrimitive(PrimitiveType.Quad);
            grit.name = "RubbleGrit";
            // At once: the grit is laid in the frame the wall breaks, and a gel's blast in that same frame took its collider for a wall
            // between the charge and the player (Destroy waits for the frame's end).
            Object.DestroyImmediate(grit.GetComponent<Collider>());
            // A quad faces along its -z: laid flat, face up, its +y along the way into the room.
            grit.transform.SetPositionAndRotation(foot + inward * (GritDepth * 0.5f) + Vector3.up * GritLift, Quaternion.LookRotation(Vector3.down, inward));
            grit.transform.localScale = new Vector3(width, GritDepth, 1f);
            if (room != null)
            {
                grit.transform.SetParent(room.transform, true);
            }

            Renderer renderer = grit.GetComponent<Renderer>();
            renderer.sharedMaterial = GritMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shown.Add(grit);
            return grit;
        }

        /// <summary>Takes all of it away (a round reset or a new floor).</summary>
        public static void ClearAll()
        {
            foreach (GameObject each in shown)
            {
                if (each != null)
                {
                    each.SetActive(false);
                    Object.Destroy(each);
                }
            }

            shown.Clear();
        }

        /// <summary>Lit, so the grit is as dark as the floor it lies on (Standard is in Always Included Shaders, every variant kept).</summary>
        private static Material GritMaterial()
        {
            if (gritMaterial == null)
            {
                gritMaterial = new Material(Shader.Find("Standard")) { name = "RubbleGrit", mainTexture = GritTexture(), color = GritColour };
                gritMaterial.SetFloat("_Mode", 2f);
                gritMaterial.SetFloat("_Glossiness", 0f);
                gritMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                gritMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                gritMaterial.SetInt("_ZWrite", 0);
                gritMaterial.DisableKeyword("_ALPHATEST_ON");
                gritMaterial.EnableKeyword("_ALPHABLEND_ON");
                gritMaterial.renderQueue = 3000;
            }

            return gritMaterial;
        }

        /// <summary>Specks of grit, thick by the wall (v = 0) and thinning out into the room; the same every time (a fixed seed).</summary>
        private static Texture2D GritTexture()
        {
            Texture2D texture = new Texture2D(GritTexels, GritTexels, TextureFormat.RGBA32, true) { name = "RubbleGrit", wrapMode = TextureWrapMode.Clamp };
            Color[] texels = new Color[GritTexels * GritTexels];
            System.Random random = new System.Random(0x6217);
            for (int y = 0; y < GritTexels; y++)
            {
                float v = y / (GritTexels - 1f);
                float density = Mathf.Lerp(0.85f, 0f, Mathf.Sqrt(v));
                for (int x = 0; x < GritTexels; x++)
                {
                    float u = x / (GritTexels - 1f);
                    // Thinner toward the two ends of the opening too.
                    float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f);
                    bool speck = random.NextDouble() < density * ends;
                    float shade = 0.75f + (float)random.NextDouble() * 0.5f;
                    texels[y * GritTexels + x] = new Color(shade, shade, shade, speck ? 0.6f + (float)random.NextDouble() * 0.4f : 0f);
                }
            }

            texture.SetPixels(texels);
            texture.Apply(true);
            return texture;
        }
    }
}
