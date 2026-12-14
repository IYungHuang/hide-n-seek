using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Lightweight per-room atmospheric particle layer (floating dust motes + chapel incense smoke)
    /// giving static underground rooms subtle breathing life at minimal GPU cost.
    /// </summary>
    public sealed class RoomAtmosphereParticles : MonoBehaviour
    {
        private static Material dustMaterial;

        public static GameObject SpawnForRoom(Room room, RoomArchetypeId archetype, float hexRadius = 7.5f, float ceilingHeight = 5.4f)
        {
            if (room == null)
            {
                return null;
            }

            Transform existing = room.transform.Find("AtmosphereParticles");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject("AtmosphereParticles");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;

            BuildDustMotes(root.transform, archetype, hexRadius, ceilingHeight);

            if (archetype == RoomArchetypeId.SubterraneanChapel)
            {
                BuildChapelIncense(root.transform);
            }

            return root;
        }

        private static void BuildDustMotes(Transform parent, RoomArchetypeId archetype, float hexRadius, float ceilingHeight)
        {
            var go = new GameObject("DustMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, ceilingHeight * 0.45f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            Color tint = archetype == RoomArchetypeId.SubterraneanChapel
                ? new Color(1.0f, 0.78f, 0.52f, 0.24f)
                : archetype == RoomArchetypeId.QuarantineWard
                    ? new Color(0.75f, 0.96f, 0.84f, 0.22f)
                    : new Color(0.82f, 0.88f, 0.94f, 0.20f);
            main.startColor = tint;

            var emission = ps.emission;
            emission.rateOverTime = 2.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            float span = Mathf.Max(2.5f, hexRadius * 1.1f);
            shape.scale = new Vector3(span, Mathf.Max(1.8f, ceilingHeight * 0.65f), span);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.05f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static void BuildChapelIncense(Transform parent)
        {
            var go = new GameObject("ChapelIncenseSmoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0.15f, 2.55f, 0.10f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.maxParticles = 16;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = new Color(0.88f, 0.76f, 0.64f, 0.14f);

            var emission = ps.emission;
            emission.rateOverTime = 3.0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.08f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.8f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = GetDustMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static Material GetDustMaterial()
        {
            if (dustMaterial != null)
            {
                return dustMaterial;
            }

            // Soft radial glow dot generated procedurally (zero external texture dependency)
            const int sz = 64;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            var px = new Color32[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f) / sz * 2f - 1f;
                    float dy = (y + 0.5f) / sz * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * sz + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            Shader shader = Shader.Find("Sprites/Default");
            dustMaterial = new Material(shader) { name = "Mat_AtmosphereDust" };
            dustMaterial.mainTexture = tex;
            return dustMaterial;
        }
    }
}
