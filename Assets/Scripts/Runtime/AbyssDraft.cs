using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The sign that a door opens onto the abyss, whatever the light: wind you hear, stronger as the door opens (AbyssDraftRules), and dust
    /// drifting in the dark outside, seen through the crack. On a door with no room across, and on every door while the rooms are apart.
    /// Rules never read it (D-039).
    /// </summary>
    public class AbyssDraft : MonoBehaviour
    {
        /// <summary>Beyond this distance from the nearest player it stays silent and still (a floor has many such doors).</summary>
        public const float ActiveDistance = 16f;
        private const float WindVolume = 0.55f;
        private const float WindAudibleDistance = 12f;
        private const float DustPerSecondOutside = 60f;

        private static Material dustMaterial;

        private Door door;
        private AudioSource wind;
        private ParticleSystem dust;
        private SoftWindZone softWind;

        /// <summary>The draft is blowing here now.</summary>
        public bool IsDrawing { get; private set; }

        /// <summary>0..1 of full strength (0 while not drawing).</summary>
        public float Strength { get; private set; }

        public float DustPerSecond => dust != null ? dust.emission.rateOverTime.constant : 0f;
        public SoftWindZone WindZone => softWind;

        private void Awake()
        {
            door = GetComponent<Door>();
            wind = gameObject.AddComponent<AudioSource>();
            wind.playOnAwake = false;
            wind.loop = true;
            wind.spatialBlend = 1f;
            wind.rolloffMode = AudioRolloffMode.Linear;
            wind.minDistance = 1.5f;
            wind.maxDistance = WindAudibleDistance;
            wind.dopplerLevel = 0f;
            wind.volume = 0f;
            BuildDust();
            BuildSoftWind();
        }

        private void BuildSoftWind()
        {
            GameObject holder = new GameObject("AbyssSoftWind");
            holder.transform.SetParent(transform, false);
            softWind = holder.AddComponent<SoftWindZone>();
            softWind.Radius = 6.5f;
            softWind.GustFrequency = 1.1f;
            softWind.BaseStrength = 0f;
            softWind.GustStrength = 0f;
            softWind.TurbulenceStrength = 0f;
            softWind.enabled = false;
        }

        private void BuildDust()
        {
            GameObject holder = new GameObject("AbyssDust");
            holder.layer = Door.LeafLayer;
            holder.transform.SetParent(transform, false);
            dust = holder.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = dust.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.44f, 0.4f, 0.45f), new Color(0.8f, 0.78f, 0.72f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 240;

            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4f, 3.6f, 3f);
            shape.randomDirectionAmount = 1f;

            // The air outside moves unevenly, so no speck flies straight.
            ParticleSystem.NoiseModule drift = dust.noise;
            drift.enabled = true;
            drift.strength = 0.35f;
            drift.frequency = 0.5f;
            drift.scrollSpeed = 0.25f;
            drift.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem.ColorOverLifetimeModule fade = dust.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystemRenderer dustRenderer = holder.GetComponent<ParticleSystemRenderer>();
            dustRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            dustRenderer.sharedMaterial = DustMaterial();
            dust.Play();
        }

        private static Material DustMaterial()
        {
            if (dustMaterial == null)
            {
                const int size = 32;
                Texture2D puff = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        puff.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }

                puff.Apply();
                dustMaterial = new Material(Shader.Find("Sprites/Default")) { name = "AbyssDust", mainTexture = puff };
            }

            return dustMaterial;
        }

        private void Update()
        {
            GrayboxGame game = GrayboxGame.Instance;
            bool apart = game != null && game.Reconfig != null && game.Reconfig.IsApart;
            IsDrawing = door != null && !door.IsWithdrawn && (door.FacesNothing || apart) && game != null && NearAPlayer(game);
            Strength = IsDrawing ? AbyssDraftRules.Strength(OpenDegrees()) : 0f;

            Vector3 outward = AimDust();
            if (softWind != null)
            {
                if (IsDrawing && Strength > 0.001f)
                {
                    softWind.transform.position = door.Midpoint + Vector3.up * 1.3f;
                    softWind.Direction = -outward;
                    softWind.BaseStrength = Strength * 14f;
                    softWind.GustStrength = Strength * 6f;
                    softWind.TurbulenceStrength = Strength * 2.5f;
                    softWind.enabled = true;
                }
                else
                {
                    softWind.BaseStrength = 0f;
                    softWind.GustStrength = 0f;
                    softWind.TurbulenceStrength = 0f;
                    softWind.enabled = false;
                }
            }

            ParticleSystem.EmissionModule emission = dust.emission;
            emission.rateOverTime = IsDrawing ? DustPerSecondOutside : 0f;

            GrayboxAudio audio = GrayboxAudio.Instance;
            bool audible = IsDrawing && game.IsSimulationRunning && audio != null && audio.AbyssWindClip != null;
            wind.mute = audio != null && audio.Muted;
            wind.volume = Strength * WindVolume;
            if (audible && !wind.isPlaying)
            {
                wind.clip = audio.AbyssWindClip;
                wind.Play();
            }
            else if (!audible && wind.isPlaying)
            {
                wind.Stop();
            }
        }

        private float OpenDegrees()
        {
            if (door.Kind == DoorKind.StandardSwing)
            {
                return door.Angle;
            }

            return door.IsClosed ? 0f : AbyssDraftRules.FullOpenDegrees;
        }

        /// <summary>The dust hangs in the dark past the door, on the side away from the room.</summary>
        private Vector3 AimDust()
        {
            Room room = GetComponentInParent<Room>();
            Vector3 outward = room != null ? door.Midpoint - room.Center : door.Normal;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.0001f)
            {
                outward = door.Normal;
            }

            outward.Normalize();
            dust.transform.SetPositionAndRotation(door.Midpoint + outward * 2f + Vector3.up * 1.4f, Quaternion.LookRotation(outward));
            return outward;
        }

        private bool NearAPlayer(GrayboxGame game)
        {
            float most = ActiveDistance * ActiveDistance;
            foreach (PlayerRig rig in game.Players)
            {
                if (rig != null && (rig.transform.position - door.Midpoint).sqrMagnitude <= most)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
