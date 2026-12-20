using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Attaches archetype-specific 3D spatial room ambience to a <see cref="Room"/> (100% B-029 move/rotate safe),
    /// smoothly transitions the listener camera's <see cref="AudioReverbFilter"/> as the player moves between rooms,
    /// and triggers distant 3D facility steel stress groans every 18-35 seconds.
    /// </summary>
    public sealed class RoomAmbienceController : MonoBehaviour
    {
        public const float SpatialMinDistance = 2.5f;
        public const float SpatialMaxDistance = 13.5f;
        public const float MinGroanIntervalSeconds = 18f;
        public const float MaxGroanIntervalSeconds = 35f;

        public readonly struct ReverbParameters
        {
            public readonly float DecayTime;
            public readonly float Room;
            public readonly float RoomHF;
            public readonly float ReflectionsLevel;
            public readonly float ReverbLevel;
            public readonly float Diffusion;
            public readonly float Density;

            public ReverbParameters(
                float decayTime,
                float room,
                float roomHF,
                float reflectionsLevel,
                float reverbLevel,
                float diffusion,
                float density)
            {
                DecayTime = decayTime;
                Room = room;
                RoomHF = roomHF;
                ReflectionsLevel = reflectionsLevel;
                ReverbLevel = reverbLevel;
                Diffusion = diffusion;
                Density = density;
            }
        }

        public const float MaxDepthDecayBoost = 0.38f;
        public const float MaxDepthReverbLevelBoostMb = 260f;

        private static readonly List<RoomAmbienceController> ActiveRooms = new List<RoomAmbienceController>();
        private static int lastGlobalUpdateFrame = -1;
        private static float nextMetalGroanTime = -1f;
        private static float nextReverbUpdateTime = -1f;
        private static AudioReverbFilter cachedCameraReverb;
        private static GameObject cachedListenerObject;
        private static DistantHorrorCueDirector cachedCueDirector;
        private static ReverbParameters currentReverb;
        private static RoomArchetypeId lastReverbArchetype = (RoomArchetypeId)(-1);
        private static int lastReverbFloor = -1;

        public Room Room { get; private set; }
        public RoomArchetypeId Archetype { get; private set; }
        public AudioSource AmbienceSource { get; private set; }

        private float baseVolume = 0.45f;

        /// <summary>
        /// Attaches (or reconfigures) a <see cref="RoomAmbienceController"/> on <paramref name="room"/>
        /// for the given <paramref name="archetype"/>.
        /// </summary>
        public static RoomAmbienceController Attach(Room room, RoomArchetypeId archetype)
        {
            if (room == null)
            {
                return null;
            }

            RoomAmbienceController controller = room.GetComponent<RoomAmbienceController>();
            if (controller == null)
            {
                controller = room.gameObject.AddComponent<RoomAmbienceController>();
            }

            controller.Configure(room, archetype);
            return controller;
        }

        private void OnEnable()
        {
            if (!ActiveRooms.Contains(this))
            {
                ActiveRooms.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveRooms.Remove(this);
        }

        private void OnDestroy()
        {
            ActiveRooms.Remove(this);
        }

        private void Configure(Room room, RoomArchetypeId archetype)
        {
            Room = room;
            Archetype = archetype;

            Transform emitterTransform = transform.Find("RoomAmbienceEmitter");
            GameObject emitterObj;
            if (emitterTransform == null)
            {
                emitterObj = new GameObject("RoomAmbienceEmitter");
                emitterObj.transform.SetParent(transform, false);
                emitterObj.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                emitterObj.transform.localRotation = Quaternion.identity;
            }
            else
            {
                emitterObj = emitterTransform.gameObject;
            }

            AmbienceSource = emitterObj.GetComponent<AudioSource>();
            if (AmbienceSource == null)
            {
                AmbienceSource = emitterObj.AddComponent<AudioSource>();
            }

            string clipName = ResolveClipName(archetype, out baseVolume, out float pitch);
            AudioClip clip = GrayboxAudio.LoadResourceClip(clipName);

            AmbienceSource.playOnAwake = false;
            AmbienceSource.loop = true;
            AmbienceSource.spatialBlend = 1.0f;
            AmbienceSource.rolloffMode = AudioRolloffMode.Logarithmic;
            AmbienceSource.minDistance = SpatialMinDistance;
            AmbienceSource.maxDistance = SpatialMaxDistance;
            AmbienceSource.dopplerLevel = 0f;
            AmbienceSource.spread = 45f;
            AmbienceSource.pitch = pitch;
            AmbienceSource.volume = baseVolume;
            AmbienceSource.clip = clip;

            if (clip != null)
            {
                // Offset phase per room so adjacent rooms of the same archetype never phase-cancel.
                AmbienceSource.time = Random.Range(0f, Mathf.Max(0.01f, clip.length - 0.05f));
                AmbienceSource.Play();
            }
        }

        private void Update()
        {
            if (AmbienceSource != null)
            {
                bool muted = GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted;
                AmbienceSource.mute = muted;
                AmbienceSource.volume = baseVolume;
            }

            // Run listener reverb blending and distant structural groan scheduling once per frame globally.
            if (lastGlobalUpdateFrame != Time.frameCount)
            {
                lastGlobalUpdateFrame = Time.frameCount;
                UpdateListenerReverbAndGroans();
            }
        }

        private static void UpdateListenerReverbAndGroans()
        {
            Transform listener = ResolveListenerTransform();
            if (listener == null)
            {
                return;
            }

            // 1. Update listener reverb only when room or floor changes (at ~8 Hz, never hammer FMOD DSP 60x/sec)
            if (Time.unscaledTime >= nextReverbUpdateTime)
            {
                nextReverbUpdateTime = Time.unscaledTime + 0.12f;
                RoomAmbienceController currentRoom = FindRoomContaining(listener.position);
                RoomArchetypeId targetArchetype = currentRoom != null ? currentRoom.Archetype : RoomArchetypeId.Utility;
                int currentFloor = ResolveCurrentFloor();
                if (targetArchetype != lastReverbArchetype || currentFloor != lastReverbFloor)
                {
                    lastReverbArchetype = targetArchetype;
                    lastReverbFloor = currentFloor;
                    ReverbParameters target = ComputeReverbForFloor(targetArchetype, currentFloor);
                    AudioReverbFilter reverb = EnsureListenerReverb(listener.gameObject);
                    if (reverb != null)
                    {
                        currentReverb = target;
                        ApplyReverbParameters(reverb, currentReverb);
                    }
                }
            }

            // 2. Schedule and trigger distant 3D steel structure stress groans every 18-35 seconds,
            // deferring to DistantHorrorCueDirector whenever it is active in the scene so groans never double-trigger.
            if (nextMetalGroanTime < 0f)
            {
                nextMetalGroanTime = Time.time + Random.Range(MinGroanIntervalSeconds, MaxGroanIntervalSeconds);
            }
            else if (Time.time >= nextMetalGroanTime)
            {
                nextMetalGroanTime = Time.time + Random.Range(MinGroanIntervalSeconds, MaxGroanIntervalSeconds);
                if (!IsDistantCueDirectorActive())
                {
                    TriggerDistantMetalGroan(listener.position);
                }
            }
        }

        /// <summary>
        /// Computes depth-scaled reverb parameters for <paramref name="archetype"/> on <paramref name="floor"/> (1..12).
        /// Deeper floors increase decay time (up to +38%) and wet reverb level (up to +260 mB) via <see cref="FloorDescentProfile.AmbientDreadFactor"/>.
        /// </summary>
        public static ReverbParameters ComputeReverbForFloor(RoomArchetypeId archetype, int floor)
        {
            ReverbParameters baseProfile = GetReverbProfile(archetype);
            float dread = Mathf.Clamp01(FloorDescentProfile.ForFloor(floor).AmbientDreadFactor);
            float scaledDecay = Mathf.Clamp(baseProfile.DecayTime * (1f + MaxDepthDecayBoost * dread), 0.1f, 20f);
            float scaledReverbLevel = Mathf.Clamp(baseProfile.ReverbLevel + MaxDepthReverbLevelBoostMb * dread, -10000f, 2000f);

            return new ReverbParameters(
                scaledDecay,
                baseProfile.Room,
                baseProfile.RoomHF,
                baseProfile.ReflectionsLevel,
                scaledReverbLevel,
                baseProfile.Diffusion,
                baseProfile.Density);
        }

        public static void ApplyReverbParameters(AudioReverbFilter reverb, ReverbParameters parameters)
        {
            if (reverb == null)
            {
                return;
            }

            reverb.reverbPreset = AudioReverbPreset.User;
            reverb.decayTime = parameters.DecayTime;
            reverb.room = parameters.Room;
            reverb.roomHF = parameters.RoomHF;
            reverb.reflectionsLevel = parameters.ReflectionsLevel;
            reverb.reverbLevel = parameters.ReverbLevel;
            reverb.diffusion = parameters.Diffusion;
            reverb.density = parameters.Density;
        }

        public static bool IsDistantCueDirectorActive()
        {
            if (cachedCueDirector == null)
            {
                cachedCueDirector = FindFirstObjectByType<DistantHorrorCueDirector>();
            }

            return cachedCueDirector != null && cachedCueDirector.isActiveAndEnabled;
        }

        private static int ResolveCurrentFloor()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Run != null && game.Run.CurrentFloor > 0)
            {
                return game.Run.CurrentFloor;
            }

            return 1;
        }

        private static void TriggerDistantMetalGroan(Vector3 listenerPosition)
        {
            if (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted)
            {
                return;
            }

            float angleRad = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(14f, 25f);
            float heightOffset = Random.Range(2.2f, 5.4f);
            Vector3 groanPos = listenerPosition + new Vector3(
                Mathf.Cos(angleRad) * distance,
                heightOffset,
                Mathf.Sin(angleRad) * distance);

            float volume = Random.Range(0.42f, 0.68f);

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayMetalGroanAt(groanPos, volume, 36f);
                return;
            }

            AudioClip clip = GrayboxAudio.LoadResourceClip("sfx_metal_groan");
            if (clip != null)
            {
                GameObject go = new GameObject("DistantMetalGroan");
                go.transform.position = groanPos;
                AudioSource src = go.AddComponent<AudioSource>();
                src.clip = clip;
                src.spatialBlend = 1.0f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 4.0f;
                src.maxDistance = 36.0f;
                src.dopplerLevel = 0f;
                src.volume = volume;
                src.Play();
                Destroy(go, clip.length + 0.15f);
            }
        }

        private static Transform ResolveListenerTransform()
        {
            if (cachedListenerObject != null && cachedListenerObject.activeInHierarchy)
            {
                AudioListener existing = cachedListenerObject.GetComponent<AudioListener>();
                if (existing != null && existing.enabled)
                {
                    return cachedListenerObject.transform;
                }
            }

            AudioListener listener = FindFirstObjectByType<AudioListener>();
            if (listener != null && listener.enabled)
            {
                cachedListenerObject = listener.gameObject;
                cachedCameraReverb = null;
                return listener.transform;
            }

            return null;
        }

        private static AudioReverbFilter EnsureListenerReverb(GameObject host)
        {
            if (host == null || host.GetComponent<AudioListener>() == null)
            {
                return null;
            }

            // Never attach AudioReverbFilter on an object that has a clip-less AudioSource (triggers FMOD errors)
            AudioSource src = host.GetComponent<AudioSource>();
            if (src != null && src.clip == null)
            {
                return null;
            }

            if (cachedCameraReverb != null && cachedCameraReverb.gameObject == host)
            {
                return cachedCameraReverb;
            }

            cachedCameraReverb = host.GetComponent<AudioReverbFilter>();
            if (cachedCameraReverb == null)
            {
                cachedCameraReverb = host.AddComponent<AudioReverbFilter>();
            }

            return cachedCameraReverb;
        }

        private static RoomAmbienceController FindRoomContaining(Vector3 worldPos)
        {
            RoomAmbienceController best = null;
            float bestDistSq = float.MaxValue;

            for (int i = ActiveRooms.Count - 1; i >= 0; i--)
            {
                RoomAmbienceController candidate = ActiveRooms[i];
                if (candidate == null || candidate.Room == null)
                {
                    ActiveRooms.RemoveAt(i);
                    continue;
                }

                Vector3 center = candidate.transform.position;
                float dx = worldPos.x - center.x;
                float dz = worldPos.z - center.z;
                float distSq = dx * dx + dz * dz;
                float radius = Mathf.Max(4f, candidate.Room.Size * 0.68f);

                if (distSq <= radius * radius && distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    best = candidate;
                }
            }

            return best;
        }

        private static string ResolveClipName(RoomArchetypeId archetype, out float volume, out float pitch)
        {
            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    volume = 0.58f;
                    pitch = 1.0f;
                    return "amb_chapel_organ";

                case RoomArchetypeId.SubterraneanLavatory:
                    volume = 0.62f;
                    pitch = Random.Range(0.96f, 1.04f);
                    return "amb_lavatory_drips";

                case RoomArchetypeId.FloodedPump:
                    volume = 0.50f;
                    pitch = Random.Range(0.84f, 0.92f);
                    return "amb_lavatory_drips";

                case RoomArchetypeId.BlackoutSubstation:
                    volume = 0.56f;
                    pitch = Random.Range(0.98f, 1.02f);
                    return "amb_substation_hum";

                case RoomArchetypeId.VentilationAtrium:
                    volume = 0.64f;
                    pitch = 1.0f;
                    return "amb_atrium_fan";

                case RoomArchetypeId.Observatory:
                    volume = 0.52f;
                    pitch = Random.Range(0.98f, 1.02f);
                    return "amb_observatory_tape";

                default:
                    volume = 0.34f;
                    pitch = Random.Range(0.93f, 1.05f);
                    return "amb_facility_bed";
            }
        }

        private static ReverbParameters GetReverbProfile(RoomArchetypeId archetype)
        {
            switch (archetype)
            {
                case RoomArchetypeId.SubterraneanChapel:
                    // Cathedral 3.2s long cavernous tail
                    return new ReverbParameters(
                        decayTime: 3.2f,
                        room: -450f,
                        roomHF: -600f,
                        reflectionsLevel: -900f,
                        reverbLevel: 350f,
                        diffusion: 100f,
                        density: 100f);

                case RoomArchetypeId.VentilationAtrium:
                    // Tall 11m vertical concrete shaft resonance
                    return new ReverbParameters(
                        decayTime: 2.6f,
                        room: -550f,
                        roomHF: -420f,
                        reflectionsLevel: -700f,
                        reverbLevel: 160f,
                        diffusion: 90f,
                        density: 85f);

                case RoomArchetypeId.SubterraneanLavatory:
                case RoomArchetypeId.FloodedPump:
                    // Bright hard-tiled short reflections
                    return new ReverbParameters(
                        decayTime: 1.05f,
                        room: -580f,
                        roomHF: -120f,
                        reflectionsLevel: -260f,
                        reverbLevel: -360f,
                        diffusion: 80f,
                        density: 95f);

                case RoomArchetypeId.Observatory:
                case RoomArchetypeId.QuarantineWard:
                    // Damped clinical/instrument chamber
                    return new ReverbParameters(
                        decayTime: 1.15f,
                        room: -950f,
                        roomHF: -800f,
                        reflectionsLevel: -1050f,
                        reverbLevel: -820f,
                        diffusion: 70f,
                        density: 75f);

                default:
                    // Dry oppressive concrete corridor
                    return new ReverbParameters(
                        decayTime: 0.85f,
                        room: -1100f,
                        roomHF: -950f,
                        reflectionsLevel: -900f,
                        reverbLevel: -950f,
                        diffusion: 65f,
                        density: 70f);
            }
        }
    }
}
