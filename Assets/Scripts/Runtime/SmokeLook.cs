using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The one way smoke and dust are drawn (the user, 2026-11-09: the old flat squares "真的做得很糟糕"): many small puffs from the flipbook
    /// <c>Resources/Smoke/SmokeSheet.png</c> (tools/smoke_sheet.py), blended between frames, turned and stirred by the particle noise, in
    /// <c>HideNSeek/SmokeParticle</c>, which lights them like the room, softens them where they meet walls and floors and thins them right
    /// in front of the lens. The caller sets the main module, emission, shape, size and colour over life: those are what make a grenade's
    /// cloud and a wall's dust different. Looks only: no rule reads a particle (SmokeCloud's sight rule is its radius and its time).
    /// </summary>
    public static class SmokeLook
    {
        public const int SheetColumns = 8;
        public const int SheetRows = 8;

        private static readonly int CloudBaseId = Shader.PropertyToID("_CloudBase");
        private static Material material;
        private static Texture2D sheet;

        /// <summary>The flipbook's material (one for every cloud; the colour is the particles' own).</summary>
        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    sheet = Resources.Load<Texture2D>("Smoke/SmokeSheet");
                    if (sheet != null)
                    {
                        sheet.wrapMode = TextureWrapMode.Clamp;
                    }

                    Shader shader = Shader.Find("HideNSeek/SmokeParticle") ?? Shader.Find("Sprites/Default");
                    material = new Material(shader) { name = "Smoke", mainTexture = sheet };
                }

                return material;
            }
        }

        /// <summary>
        /// Sets what every cloud shares: the flipbook played once over each puff's life with its frames blended, a slow turn, the noise that
        /// stirs the puffs (<paramref name="stir"/> m/s at <paramref name="stirScale"/> per metre), the renderer, and the cameras' depth while
        /// it lives (for the soft edges); <paramref name="radius"/> is how far the cloud reaches from where it starts, for its light and shadow.
        /// </summary>
        public static void Apply(ParticleSystem ps, float stir, float stirScale, float radius)
        {
            ParticleSystem.TextureSheetAnimationModule frames = ps.textureSheetAnimation;
            frames.enabled = true;
            frames.numTilesX = SheetColumns;
            frames.numTilesY = SheetRows;
            frames.animation = ParticleSystemAnimationType.WholeSheet;
            frames.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            frames.startFrame = new ParticleSystem.MinMaxCurve(0f, 6f / (SheetColumns * SheetRows));
            frames.cycleCount = 1;

            ParticleSystem.RotationOverLifetimeModule turn = ps.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-25f * Mathf.Deg2Rad, 25f * Mathf.Deg2Rad);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = stir;
            noise.frequency = stirScale;
            noise.scrollSpeed = 0.15f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Material;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // The shader reads the next frame and the blend between the two: TEXCOORD0.zw and TEXCOORD1.x.
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend,
            });

            // The cloud's light and shadow come from where each puff lies in it (HideNSeek/SmokeParticle, _CloudBase).
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            Vector3 at = ps.transform.position;
            block.SetVector(CloudBaseId, new Vector4(at.x, at.y, at.z, radius));
            renderer.SetPropertyBlock(block);

            if (ps.GetComponent<SmokeDepth>() == null)
            {
                ps.gameObject.AddComponent<SmokeDepth>();
            }
        }
    }

    /// <summary>
    /// While a cloud is about, every camera renders its depth too (the smoke's soft edges read it); with none about they stop, so play
    /// without smoke pays nothing for it.
    /// </summary>
    public sealed class SmokeDepth : MonoBehaviour
    {
        private static int live;

        /// <summary>Whether any cloud is about now.</summary>
        public static bool Wanted => live > 0;

        private void OnEnable()
        {
            live++;
        }

        private void OnDisable()
        {
            live--;
            if (live <= 0)
            {
                live = 0;
                foreach (Camera camera in Camera.allCameras)
                {
                    camera.depthTextureMode &= ~DepthTextureMode.Depth;
                }
            }
        }

        private void LateUpdate()
        {
            // Cameras come and go (split screen, the observe camera): every frame, every camera that renders.
            foreach (Camera camera in Camera.allCameras)
            {
                camera.depthTextureMode |= DepthTextureMode.Depth;
            }
        }
    }
}
