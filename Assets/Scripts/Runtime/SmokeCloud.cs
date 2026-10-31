using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Expanding tactical smoke cloud that physically obscures sight lines and breaks Oni vision cones.
    /// Emits a dense volumetric billowing particle plume that expands, rolls, and dissipates over time.
    /// </summary>
    public class SmokeCloud : MonoBehaviour
    {
        public static readonly List<SmokeCloud> ActiveClouds = new List<SmokeCloud>();

        public float Radius = 3.5f;
        public float Duration = 5.0f;

        private float spawnedAt;
        private ParticleSystem ps;
        private static Material cachedSmokeMaterial;

        public static SmokeCloud Create(Vector3 position)
        {
            GameObject obj = new GameObject("TacticalSmokeCloud");
            obj.transform.position = position;

            SmokeCloud cloud = obj.AddComponent<SmokeCloud>();
            cloud.BuildVisuals();
            return cloud;
        }

        private void OnEnable()
        {
            ActiveClouds.Add(this);
        }

        private void OnDisable()
        {
            ActiveClouds.Remove(this);
        }

        private void Awake()
        {
            spawnedAt = Time.time;
        }

        private void BuildVisuals()
        {
            if (cachedSmokeMaterial == null)
            {
                Shader shader = Shader.Find("Particles/Standard Unlit")
                             ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                             ?? Shader.Find("Mobile/Particles/Alpha Blended")
                             ?? Shader.Find("Standard");

                cachedSmokeMaterial = new Material(shader)
                {
                    name = "TacticalSmoke_ParticleMat"
                };

                Texture2D smokeTex = Resources.Load<Texture2D>("Textures/Smoke_Puff");
                if (smokeTex == null)
                {
#if UNITY_EDITOR
                    smokeTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Environment/Textures/Smoke_Puff.png");
#endif
                }

                if (smokeTex != null)
                {
                    cachedSmokeMaterial.mainTexture = smokeTex;
                }

                if (cachedSmokeMaterial.HasProperty("_Color"))
                {
                    cachedSmokeMaterial.SetColor("_Color", new Color(0.90f, 0.92f, 0.94f, 0.85f));
                }

                // If Standard shader fallback, configure for transparent unlit look
                if (shader != null && shader.name == "Standard")
                {
                    cachedSmokeMaterial.SetFloat("_Glossiness", 0.0f);
                    cachedSmokeMaterial.SetFloat("_Metallic", 0.0f);
                    cachedSmokeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    cachedSmokeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    cachedSmokeMaterial.SetInt("_ZWrite", 0);
                    cachedSmokeMaterial.DisableKeyword("_ALPHATEST_ON");
                    cachedSmokeMaterial.EnableKeyword("_ALPHABLEND_ON");
                    cachedSmokeMaterial.renderQueue = 3100;
                }
            }

            // Create primary ParticleSystem
            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // a new system plays at once; its duration can only change while stopped
            var main = ps.main;
            main.duration = Duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.0f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.90f, 0.93f, 0.90f));
            main.gravityModifier = -0.05f; // Slight upward buoyancy
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 8f; // Continuous feeding for 2 seconds
            emission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0.0f, 36) // Instant volumetric explosion burst
            });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.65f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0.0f, 0.35f);
            sizeCurve.AddKey(0.25f, 1.0f);
            sizeCurve.AddKey(1.0f, 1.55f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(0.92f, 0.94f, 0.96f), 0.0f),
                    new GradientColorKey(new Color(0.82f, 0.85f, 0.88f), 0.7f),
                    new GradientColorKey(new Color(0.70f, 0.73f, 0.76f), 1.0f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.92f, 0.08f), // Rapid ramp to heavy obscuration
                    new GradientAlphaKey(0.85f, 0.70f), // Sustained thick wall of smoke
                    new GradientAlphaKey(0.0f, 1.0f)   // Gentle dissipation
                }
            );
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-35f * Mathf.Deg2Rad, 35f * Mathf.Deg2Rad);

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = cachedSmokeMaterial;
            renderer.sortingOrder = 5;

            // Trigger immediate burst
            ps.Play();
        }

        private void Update()
        {
            float elapsed = Time.time - spawnedAt;
            if (elapsed >= Duration)
            {
                Destroy(gameObject);
                return;
            }
        }

        /// <summary>
        /// Returns true if the segment between eye and head is intercepted by any active smoke cloud,
        /// or if either end point sits inside a cloud.
        /// </summary>
        public static bool IsObscured(Vector3 eye, Vector3 target)
        {
            Vector3 seg = target - eye;
            float segLenSqr = seg.sqrMagnitude;
            if (segLenSqr < 0.0001f)
            {
                return false;
            }

            for (int i = 0; i < ActiveClouds.Count; i++)
            {
                SmokeCloud cloud = ActiveClouds[i];
                if (cloud == null) continue;

                Vector3 c = cloud.transform.position;
                float r = cloud.Radius;
                float rSqr = r * r;

                // Endpoints inside cloud
                if ((eye - c).sqrMagnitude <= rSqr || (target - c).sqrMagnitude <= rSqr)
                {
                    return true;
                }

                // Line segment closest point distance
                float t = Mathf.Clamp01(Vector3.Dot(c - eye, seg) / segLenSqr);
                Vector3 closest = eye + seg * t;
                if ((c - closest).sqrMagnitude <= rSqr)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
