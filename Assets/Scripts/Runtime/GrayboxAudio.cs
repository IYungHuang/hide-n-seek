using System;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(AudioSource))]
    public class GrayboxAudio : MonoBehaviour
    {
        public static GrayboxAudio Instance { get; private set; }

        public bool Muted { get; private set; }

        /// <summary>A looping, heavy, rapid breath (about 1.6 breaths a second) used by an ambushing oni.</summary>
        public AudioClip BreathClip { get; private set; }

        /// <summary>A heavy foot landing; a walking oni plays this once per stride.</summary>
        public AudioClip OniStepClip { get; private set; }

        /// <summary>Boots and a knee dragging: what an oni sounds like while it is down low.</summary>
        public AudioClip OniScrapeClip { get; private set; }

        /// <summary>Distant subterranean steel structure stress groan (sfx_metal_groan).</summary>
        public AudioClip MetalGroanClip { get; private set; }

        /// <summary>Heavy blast door pneumatic pressure release and latch slam (sfx_door_pneumatic).</summary>
        public AudioClip DoorPneumaticClip { get; private set; }

        private const int SampleRate = 44100;
        private const float BaseAmbientDroneVolume = 0.24f;
        private const float MaxTensionDroneVolume = 0.44f;
        private const float MaxTensionHeartbeatVolume = 0.36f;
        private const float MinTensionLowPassHz = 420f;
        private const float MaxTensionLowPassHz = 1450f;
        private readonly HashSet<AudioClip> proceduralClips = new HashSet<AudioClip>();

        private AudioSource source;
        private AudioSource sirenSource;
        private AudioSource ambientDroneSource;
        private AudioSource tensionHeartbeatSource;
        private AudioLowPassFilter tensionLowPass;
        private AudioClip ambientDrone;
        private AudioClip tensionHeartbeatClip;
        private float targetTensionDread;
        private float currentTensionDread;
        private float tensionOverrideUntil = -1f;

        /// <summary>Current smoothed tension dread intensity in [0, 1].</summary>
        public float CurrentTensionDread => currentTensionDread;

        /// <summary>Target tension dread intensity in [0, 1].</summary>
        public float TargetTensionDread => targetTensionDread;
        private AudioClip footstepWalk;
        private AudioClip footstepSprint;
        private AudioClip footstepWater;
        private AudioClip footstepGravel;
        private AudioClip footstepOil;
        private AudioClip footstepMetal;
        private AudioClip ventGrateOpen;
        private AudioClip ventClawScrape;
        private AudioClip jump;
        private AudioClip land;
        private AudioClip slide;
        private AudioClip damage;
        private AudioClip alert;
        private AudioClip win;
        private AudioClip lose;
        private AudioClip lockpickTick;
        private AudioClip lockSuccess;
        private AudioClip alarmSiren;
        private AudioClip gateOpened;
        private AudioClip doorBarricade;
        private AudioClip doorBash;
        private AudioClip canClatter;
        private AudioClip smokeHiss;
        private AudioClip flashlightClick;
        private AudioClip dispOn;
        private AudioClip dispOff;
        private AudioClip flashlightPop;
        private AudioClip spikeImpale;
        private AudioClip itemPickup;
        private AudioClip elevatorStart;
        private AudioClip gripStrain;
        private AudioClip struggleEffort;
        private AudioClip knockdown;
        private AudioClip dragTell;
        private AudioClip shoveThud;
        private AudioSource earSource;
        private AudioSource rumbleSource;
        private AudioClip reconfigAlarm;
        private AudioClip roomRumble;
        private AudioClip roomDock;
        private AudioClip doorJam;
        private AudioClip turnstileCreak;
        private AudioClip turnstileCollapse;
        private AudioClip wallBreak;
        private float nextFootstepAt;

        private void Awake()
        {
            Instance = this;
            source = GetComponent<AudioSource>();
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
            }

            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0.65f;

            // Subtle underground concrete corridor reverb so footsteps, doors and metallic cues feel grounded in space
            AudioReverbFilter reverb = gameObject.GetComponent<AudioReverbFilter>();
            if (reverb == null)
            {
                reverb = gameObject.AddComponent<AudioReverbFilter>();
            }
            reverb.reverbPreset = AudioReverbPreset.StoneCorridor;
            reverb.decayTime = 1.35f;
            reverb.reverbLevel = -900f;
            reverb.reflectionsLevel = -1100f;

            footstepWalk = CreateFootstep("FootstepWalk", false);
            footstepSprint = CreateFootstep("FootstepSprint", true);
            footstepWater = CreateSurfaceFootstep("FootstepWater", SurfaceKind.Water);
            footstepGravel = CreateSurfaceFootstep("FootstepGravel", SurfaceKind.Gravel);
            footstepOil = CreateSurfaceFootstep("FootstepOil", SurfaceKind.OilSlick);
            footstepMetal = CreateSurfaceFootstep("FootstepMetal", SurfaceKind.MetalGrating);
            ventGrateOpen = CreateDispClick("VentGrateOpen", 320f, 160f);
            ventClawScrape = CreateDispClick("VentClawScrape", 1200f, 480f);
            jump = CreateJump();
            land = CreateLand();
            slide = CreateSlide();
            damage = CreateDamage();
            alert = CreateAlert();
            win = CreateWin();
            lose = CreateLose();
            BreathClip = CreateBreath();
            OniStepClip = CreateOniStep();
            OniScrapeClip = CreateOniScrape();
            lockpickTick = CreateLockpickTick();
            lockSuccess = CreateLockSuccess();
            alarmSiren = CreateAlarmSiren();
            gateOpened = CreateGateOpened();
            doorBarricade = CreateDoorBarricade();
            doorBash = CreateDoorBash();
            canClatter = CreateCanClatter();
            smokeHiss = CreateSmokeHiss();
            flashlightClick = LoadOrSynthesize("Audio/sfx_flashlight_click", CreateFlashlightClick);
            DoorPneumaticClip = LoadOrSynthesize("Audio/sfx_door_pneumatic", CreateDoorBarricade);
            MetalGroanClip = LoadOrSynthesize("Audio/sfx_metal_groan", CreateTurnstileCreak);
            dispOn = CreateDispClick("DispOn", 280f, 440f);
            dispOff = CreateDispClick("DispOff", 420f, 190f);
            flashlightPop = CreateFlashlightPop();
            spikeImpale = CreateSpikeImpale();
            itemPickup = CreateItemPickup();
            elevatorStart = CreateElevatorStart();
            gripStrain = CreateGripStrain();
            struggleEffort = CreateStruggleEffort();
            knockdown = CreateKnockdown();
            dragTell = CreateDragTell();
            shoveThud = CreateShoveThud();
            reconfigAlarm = CreateReconfigAlarm();
            roomRumble = CreateRoomRumble();
            AbyssWindClip = CreateAbyssWind();
            roomDock = CreateRoomDock();
            doorJam = CreateDoorJam();
            turnstileCreak = CreateTurnstileCreak();
            turnstileCollapse = CreateTurnstileCollapse();
            wallBreak = CreateWallBreak();
            earSource = gameObject.AddComponent<AudioSource>();
            earSource.playOnAwake = false;
            earSource.spatialBlend = 0f;
            earSource.dopplerLevel = 0f;
            earSource.reverbZoneMix = 0f;

            rumbleSource = gameObject.AddComponent<AudioSource>();
            rumbleSource.playOnAwake = false;
            rumbleSource.loop = true;
            rumbleSource.spatialBlend = 0f;
            rumbleSource.volume = 0.5f;
            rumbleSource.clip = roomRumble;

            sirenSource = gameObject.AddComponent<AudioSource>();
            sirenSource.playOnAwake = false;
            sirenSource.loop = true;
            sirenSource.spatialBlend = 0f;
            sirenSource.volume = 0.38f;
            sirenSource.clip = alarmSiren;

            // Continuous low-frequency underground facility drone (prefers real multi-layer OGG/WAV in Resources/Audio/)
            ambientDrone = LoadOrSynthesize("Audio/amb_facility_bed", CreateUndergroundAmbientDrone);
            ambientDroneSource = gameObject.AddComponent<AudioSource>();
            ambientDroneSource.playOnAwake = false;
            ambientDroneSource.loop = true;
            ambientDroneSource.spatialBlend = 0f;
            ambientDroneSource.volume = BaseAmbientDroneVolume;
            ambientDroneSource.clip = ambientDrone;
            ambientDroneSource.Play();

            // Dedicated child for dynamic tension heartbeat / sub-bass dread bed with isolated low-pass filter
            tensionHeartbeatClip = LoadOrSynthesize("Audio/sfx_player_heartbeat_loop", CreateTensionHeartbeatLoop);
            GameObject tensionObj = new GameObject("TensionDreadBed");
            tensionObj.transform.SetParent(transform, false);
            tensionHeartbeatSource = tensionObj.AddComponent<AudioSource>();
            tensionHeartbeatSource.playOnAwake = false;
            tensionHeartbeatSource.loop = true;
            tensionHeartbeatSource.spatialBlend = 0f;
            tensionHeartbeatSource.dopplerLevel = 0f;
            tensionHeartbeatSource.reverbZoneMix = 0f;
            tensionHeartbeatSource.volume = 0f;
            tensionHeartbeatSource.clip = tensionHeartbeatClip;
            if (tensionHeartbeatClip != null)
            {
                tensionLowPass = tensionObj.AddComponent<AudioLowPassFilter>();
                tensionLowPass.cutoffFrequency = MinTensionLowPassHz;
                tensionLowPass.lowpassResonanceQ = 1.1f;
            }

            Debug.Log("Graybox audio ready: underground reverb + multi-layer ambient bed.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                SetMuted(!Muted);
            }

            if (Time.unscaledTime > tensionOverrideUntil)
            {
                targetTensionDread = SampleGameplayTensionDread();
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.25f);
            currentTensionDread = Mathf.MoveTowards(currentTensionDread, targetTensionDread, dt * 2.5f);
            ApplyTensionDread();
        }

        /// <summary>
        /// Smoothly modulates ambient drone weight, sub-bass heartbeat gain, tempo, and low-pass cutoff
        /// based on normalized tension dread in [0, 1]. Safe in headless/batchmode environments.
        /// </summary>
        public void SetTensionDread(float tension01)
        {
            float clamped = float.IsNaN(tension01) || float.IsInfinity(tension01)
                ? 0f
                : Mathf.Clamp01(tension01);
            targetTensionDread = clamped;
            tensionOverrideUntil = Time.unscaledTime + 2.0f;

            // Advance immediately if unscaledDeltaTime is zero (e.g., first frame / synchronous test call)
            if (Time.unscaledDeltaTime <= 0f)
            {
                currentTensionDread = clamped;
            }

            ApplyTensionDread();
        }

        private float SampleGameplayTensionDread()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || !game.IsPlaying)
            {
                return 0f;
            }

            float tension = 0f;

            if (game.Run != null && game.Run.CurrentFloor > 0)
            {
                float floorDread = FloorDescentProfile.ForFloor(game.Run.CurrentFloor).AmbientDreadFactor;
                tension = Mathf.Max(tension, floorDread * 0.22f);
            }

            if (game.Pressure != null && !game.Pressure.Disabled && game.Pressure.SafeSeconds > 0.1f)
            {
                float ratio = game.Pressure.CurrentRoomTime / game.Pressure.SafeSeconds;
                float pressureTension = Mathf.InverseLerp(0.45f, 1.0f, ratio);
                tension = Mathf.Max(tension, pressureTension);
            }

            if (game.Player != null && game.Onis != null && game.Onis.Count > 0)
            {
                Vector3 playerPos = game.Player.transform.position;
                float nearestSq = float.MaxValue;
                for (int i = 0; i < game.Onis.Count; i++)
                {
                    OniController oni = game.Onis[i];
                    if (oni == null || !oni.isActiveAndEnabled)
                    {
                        continue;
                    }

                    float sq = (oni.transform.position - playerPos).sqrMagnitude;
                    if (sq < nearestSq)
                    {
                        nearestSq = sq;
                    }
                }

                if (nearestSq < 256f) // 16m radius
                {
                    float dist = Mathf.Sqrt(nearestSq);
                    float proximityTension = Mathf.InverseLerp(16f, 3f, dist);
                    tension = Mathf.Max(tension, proximityTension);
                }
            }

            return Mathf.Clamp01(tension);
        }

        private void ApplyTensionDread()
        {
            float t = Mathf.Clamp01(currentTensionDread);

            if (ambientDroneSource != null)
            {
                ambientDroneSource.volume = Mathf.Lerp(BaseAmbientDroneVolume, MaxTensionDroneVolume, t);
                ambientDroneSource.pitch = Mathf.Lerp(1.0f, 0.92f, t);
            }

            if (tensionHeartbeatSource != null && tensionHeartbeatClip != null)
            {
                float shaped = Mathf.SmoothStep(0f, 1f, t);
                float vol = Muted ? 0f : shaped * MaxTensionHeartbeatVolume;
                tensionHeartbeatSource.mute = Muted;
                tensionHeartbeatSource.volume = vol;
                tensionHeartbeatSource.pitch = Mathf.Lerp(0.88f, 1.42f, shaped);

                if (vol > 0.005f && !tensionHeartbeatSource.isPlaying)
                {
                    tensionHeartbeatSource.Play();
                }
                else if (vol <= 0.002f && tensionHeartbeatSource.isPlaying)
                {
                    tensionHeartbeatSource.Stop();
                }
            }

            if (tensionLowPass != null)
            {
                tensionLowPass.cutoffFrequency = Mathf.Lerp(MinTensionLowPassHz, MaxTensionLowPassHz, t);
            }
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (source != null)
            {
                source.mute = muted;
            }
            if (sirenSource != null)
            {
                sirenSource.mute = muted;
            }
            if (ambientDroneSource != null)
            {
                ambientDroneSource.mute = muted;
            }

            if (rumbleSource != null)
            {
                rumbleSource.mute = muted;
            }

            if (tensionHeartbeatSource != null)
            {
                tensionHeartbeatSource.mute = muted;
                if (muted && tensionHeartbeatSource.isPlaying)
                {
                    tensionHeartbeatSource.Stop();
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyClip(footstepWalk);
            DestroyClip(footstepSprint);
            DestroyClip(jump);
            DestroyClip(land);
            DestroyClip(damage);
            DestroyClip(alert);
            DestroyClip(win);
            DestroyClip(lose);
            DestroyClip(BreathClip);
            DestroyClip(OniStepClip);
            DestroyClip(OniScrapeClip);
            DestroyClip(lockpickTick);
            DestroyClip(lockSuccess);
            DestroyClip(alarmSiren);
            DestroyClip(gateOpened);
            DestroyClip(doorBarricade);
            DestroyClip(doorBash);
            DestroyClip(canClatter);
            DestroyClip(smokeHiss);
            DestroyClip(flashlightClick);
            DestroyClip(dispOn);
            DestroyClip(dispOff);
            DestroyClip(flashlightPop);
            DestroyClip(spikeImpale);
            DestroyClip(itemPickup);
            DestroyClip(elevatorStart);
            DestroyClip(gripStrain);
            DestroyClip(knockdown);
            DestroyClip(dragTell);
            DestroyClip(shoveThud);
            DestroyClip(reconfigAlarm);
            DestroyClip(roomRumble);
            DestroyClip(roomDock);
            DestroyClip(doorJam);
            DestroyClip(turnstileCreak);
            DestroyClip(turnstileCollapse);
            DestroyClip(wallBreak);
            DestroyClip(footstepWater);
            DestroyClip(footstepGravel);
            DestroyClip(footstepOil);
            DestroyClip(footstepMetal);
            DestroyClip(ventGrateOpen);
            DestroyClip(ventClawScrape);
            DestroyClip(ambientDrone);
            DestroyClip(tensionHeartbeatClip);
            DestroyClip(DoorPneumaticClip);
            DestroyClip(MetalGroanClip);
            DestroyClip(AbyssWindClip);
            DestroyClip(slide);
            DestroyClip(struggleEffort);
            proceduralClips.Clear();
        }

        /// <summary>Loads an audio clip from Resources/Audio/{clipName} without extension, or returns null if missing.</summary>
        public static AudioClip LoadResourceClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return null;
            }

            string path = clipName.StartsWith("Audio/", StringComparison.Ordinal)
                ? clipName
                : "Audio/" + clipName;
            return Resources.Load<AudioClip>(path);
        }

        private AudioClip LoadOrSynthesize(string resourcePath, Func<AudioClip> fallbackSynthesizer)
        {
            AudioClip loaded = Resources.Load<AudioClip>(resourcePath);
            if (loaded != null)
            {
                return loaded;
            }

            AudioClip created = fallbackSynthesizer != null ? fallbackSynthesizer() : null;
            if (created != null)
            {
                proceduralClips.Add(created);
            }

            return created;
        }

        public void PlayVentGrateOpen() => Play(ventGrateOpen, 0.45f);
        public void PlayVentClawScrape() => Play(ventClawScrape, 0.35f);

        public void PlayFootstep(bool sprinting)
        {
            PlayFootstep(sprinting, SurfaceKind.Concrete);
        }

        public void PlayFootstep(bool sprinting, SurfaceKind surface)
        {
            if (Muted || source == null || Time.time < nextFootstepAt)
            {
                return;
            }

            nextFootstepAt = Time.time + (sprinting ? 0.27f : 0.44f);
            AudioClip clip;
            float vol = sprinting ? 0.34f : 0.20f;
            switch (surface)
            {
                case SurfaceKind.Water:
                    clip = footstepWater;
                    vol *= 1.15f;
                    break;
                case SurfaceKind.Gravel:
                    clip = footstepGravel;
                    vol *= 1.10f;
                    break;
                case SurfaceKind.OilSlick:
                    clip = footstepOil;
                    vol *= 0.85f;
                    break;
                case SurfaceKind.MetalGrating:
                    clip = footstepMetal;
                    vol *= 1.10f;
                    break;
                default:
                    clip = sprinting ? footstepSprint : footstepWalk;
                    vol = sprinting ? 0.32f : 0.18f;
                    break;
            }

            if (clip != null)
            {
                source.PlayOneShot(clip, vol);
            }
        }

        public void PlayJump()
        {
            Play(jump, 0.22f);
        }

        public void PlayLand()
        {
            Play(land, 0.58f);
        }

        public void PlaySlide()
        {
            Play(slide, 0.5f);
        }

        public void PlayDamage()
        {
            Play(damage, 0.42f);
        }

        public void PlayAlert()
        {
            Play(alert, 0.35f);
        }

        public void PlayWin()
        {
            Play(win, 0.45f);
        }

        public void PlayLose()
        {
            Play(lose, 0.5f);
        }

        public void PlayLockpickTick()
        {
            Play(lockpickTick, 0.45f);
        }

        public void PlayLockSuccess()
        {
            Play(lockSuccess, 0.65f);
        }

        /// <summary>The floor is about to reconfigure: three pulses of a two-tone klaxon (a different sound from the extraction siren).</summary>
        public void PlayReconfigAlarm()
        {
            Play(reconfigAlarm, 0.7f);
        }

        /// <summary>The rooms are moving: a low rumble with a grinding of rails, looped while they do.</summary>
        public void SetRoomsMoving(bool moving)
        {
            if (rumbleSource == null)
            {
                return;
            }

            if (moving && !Muted)
            {
                if (!rumbleSource.isPlaying)
                {
                    rumbleSource.Play();
                }
            }
            else if (rumbleSource.isPlaying)
            {
                rumbleSource.Stop();
            }
        }

        /// <summary>The rooms dock: a heavy clunk with a ring of metal.</summary>
        public void PlayRoomDock()
        {
            Play(roomDock, 0.9f);
        }

        /// <summary>A grate or blast door catches while it tries to close: a grinding scrape, a hard clank, two rattles.</summary>
        public void PlayDoorJam()
        {
            Play(doorJam, 0.8f);
        }

        /// <summary>A turnstile's bolts groan as the rooms move: a rising and falling metal squeal.</summary>
        public void PlayTurnstileCreak()
        {
            Play(turnstileCreak, 0.35f);
        }

        /// <summary>A turnstile frame comes down: a heavy crash with a long clatter of bars.</summary>
        public void PlayTurnstileCollapse()
        {
            Play(turnstileCollapse, 1f);
        }

        /// <summary>A cracked wall gives way: a heavy crack, then rubble running down.</summary>
        public void PlayWallBreak()
        {
            Play(wallBreak, 1f);
        }

        public void PlayAlarmSiren()
        {
            if (Muted || sirenSource == null) return;
            if (!sirenSource.isPlaying)
            {
                sirenSource.Play();
            }
        }

        public void StopAlarmSiren()
        {
            if (sirenSource != null && sirenSource.isPlaying)
            {
                sirenSource.Stop();
            }
        }

        /// <summary>Leaving the intermission: an air valve vents and heavy gears engage.</summary>
        public void PlayElevatorStart()
        {
            Play(elevatorStart, 0.75f);
        }

        public void PlayGateOpened()
        {
            Play(gateOpened, 0.7f);
        }

        public void PlayDoorBarricade()
        {
            Play(doorBarricade, 0.6f);
        }

        public void PlayDoorBash()
        {
            Play(doorBash, 0.85f);
        }

        public void PlayCanClatter()
        {
            Play(canClatter, 0.65f);
        }

        public void PlaySmokeHiss()
        {
            Play(smokeHiss, 0.75f);
        }

        /// <summary>The status readout switching on: a short mechanical key and a rising relay tick.</summary>
        public void PlayDispOn()
        {
            Play(dispOn, 0.4f);
        }

        /// <summary>The status readout switching off: a falling tick.</summary>
        public void PlayDispOff()
        {
            Play(dispOff, 0.35f);
        }

        public void PlayFlashlightClick()
        {
            Play(flashlightClick, 0.52f);
        }

        /// <summary>Heavy blast door pneumatic valve release and mechanical bolt latch.</summary>
        public void PlayDoorPneumatic(float volume = 0.72f)
        {
            Play(DoorPneumaticClip, volume);
        }

        /// <summary>Plays the pneumatic blast door cue as a 3D positional one-shot at <paramref name="worldPosition"/>.</summary>
        public void PlayDoorPneumaticAt(Vector3 worldPosition, float volume = 0.82f, float maxDistance = 16f)
        {
            PlayOneShot3D(DoorPneumaticClip, worldPosition, volume, 2.0f, maxDistance);
        }

        /// <summary>Plays a distant subterranean steel structure stress groan (2D fallback).</summary>
        public void PlayMetalGroan(float volume = 0.50f)
        {
            Play(MetalGroanClip, volume);
        }

        /// <summary>Plays a distant 3D subterranean steel structure stress groan at <paramref name="worldPosition"/>.</summary>
        public void PlayMetalGroanAt(Vector3 worldPosition, float volume = 0.62f, float maxDistance = 32f)
        {
            PlayOneShot3D(MetalGroanClip, worldPosition, volume, 4.0f, maxDistance);
        }

        private void PlayOneShot3D(AudioClip clip, Vector3 worldPosition, float volume, float minDistance, float maxDistance)
        {
            if (Muted || clip == null)
            {
                return;
            }

            GameObject emitter = new GameObject("Audio3DOneShot_" + clip.name);
            emitter.transform.position = worldPosition;
            AudioSource src = emitter.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDistance;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.volume = Mathf.Clamp01(volume);
            src.Play();
            Destroy(emitter, clip.length + 0.15f);
        }

        public void PlayFlashlightPop()
        {
            Play(flashlightPop, 0.8f);
        }

        public void PlaySpikeFleshImpale()
        {
            Play(spikeImpale, 0.75f);
        }

        /// <summary>A low creak of effort at the oni's loose moment: the timing cue of a grab. Heard in this player's half only.</summary>
        public void PlayGripStrain(int playerId, int playerCount)
        {
            PlayForPlayer(gripStrain, 0.6f, playerId, playerCount);
        }

        /// <summary>The player's own strained breath while a push gains ground; <paramref name="volume"/> rises toward escape.</summary>
        public void PlayStruggleEffort(int playerId, int playerCount, float volume)
        {
            PlayForPlayer(struggleEffort, Mathf.Clamp01(volume), playerId, playerCount);
        }

        /// <summary>The heavy thud of being knocked down.</summary>
        public void PlayKnockdown(int playerId, int playerCount)
        {
            PlayForPlayer(knockdown, 0.9f, playerId, playerCount);
        }

        /// <summary>A low growl as a light oni starts to drag: the warning before it moves. Heard in this player's half only.</summary>
        public void PlayDragTell(int playerId, int playerCount)
        {
            PlayForPlayer(dragTell, 0.7f, playerId, playerCount);
        }

        /// <summary>The feet scuffing the floor as the body is dragged, once a stride (the slide's scrape, quieter). This player's half only.</summary>
        public void PlayDragScrape(int playerId, int playerCount)
        {
            PlayForPlayer(slide, 0.3f, playerId, playerCount);
        }

        /// <summary>A teammate's body hitting the oni.</summary>
        public void PlayShoveThud()
        {
            Play(shoveThud, 0.8f);
        }

        /// <summary>One player's own sound: centred for one player, panned into that player's half with two.</summary>
        private void PlayForPlayer(AudioClip clip, float volume, int playerId, int playerCount)
        {
            if (Muted || clip == null)
            {
                return;
            }

            if (playerCount > 1 && earSource != null)
            {
                earSource.mute = Muted;
                earSource.panStereo = SplitAudio.Pan(playerId, playerCount, 0f);
                earSource.PlayOneShot(clip, volume);
                return;
            }

            Play(clip, volume);
        }

        private static AudioClip CreateGripStrain()
        {
            System.Random random = new System.Random(203);
            return CreateClip("GripStrain", 0.32f, time =>
            {
                float envelope = Mathf.Clamp01(time * 30f) * Mathf.Exp(-time * 7f);
                float wobble = 1f + 0.35f * Mathf.Sin(2f * Mathf.PI * 14f * time);
                float tone = Mathf.Sin(2f * Mathf.PI * 78f * wobble * time) * 0.55f + Mathf.Sin(2f * Mathf.PI * 156f * time) * 0.2f;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0) * 0.18f;
                return (tone + noise) * envelope;
            });
        }

        private static AudioClip CreateStruggleEffort()
        {
            System.Random random = new System.Random(217);
            return CreateClip("StruggleEffort", 0.22f, time =>
            {
                float envelope = Mathf.Clamp01(time * 20f) * Mathf.Exp(-time * 9f);
                float breath = (float)(random.NextDouble() * 2.0 - 1.0) * 0.5f;
                float voice = Mathf.Sin(2f * Mathf.PI * 140f * time) * 0.25f;
                return (breath + voice) * envelope;
            });
        }

        private static AudioClip CreateDragTell()
        {
            System.Random random = new System.Random(211);
            return CreateClip("DragTell", 0.5f, time =>
            {
                float envelope = Mathf.Clamp01(time * 12f) * Mathf.Exp(-time * 3.5f);
                float rumble = 1f + 0.25f * Mathf.Sin(2f * Mathf.PI * 9f * time);
                float tone = Mathf.Sin(2f * Mathf.PI * 52f * rumble * time) * 0.6f + Mathf.Sin(2f * Mathf.PI * 104f * time) * 0.2f;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0) * 0.12f;
                return (tone + noise) * envelope;
            });
        }

        private static AudioClip CreateShoveThud()
        {
            System.Random random = new System.Random(213);
            return CreateClip("ShoveThud", 0.25f, time =>
            {
                float envelope = Mathf.Exp(-time * 16f);
                float body = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 55f, Mathf.Clamp01(time * 8f)) * time) * 0.85f;
                float slap = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 55f) * 0.5f;
                return (body + slap) * envelope;
            });
        }

        private static AudioClip CreateKnockdown()
        {
            System.Random random = new System.Random(207);
            return CreateClip("Knockdown", 0.45f, time =>
            {
                float envelope = Mathf.Exp(-time * 9f);
                float drop = Mathf.Lerp(70f, 34f, Mathf.Clamp01(time * 4f));
                float body = Mathf.Sin(2f * Mathf.PI * drop * time) * 0.8f;
                float crack = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 40f) * 0.5f;
                return (body + crack) * envelope;
            });
        }

        public void PlayItemPickup()
        {
            Play(itemPickup, 0.5f);
        }

        private AudioClip CreateItemPickup()
        {
            const int sampleRate = 44100;
            const float duration = 0.14f;
            int samples = (int)(sampleRate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float env = 1f - (i / (float)samples);
                float f = Mathf.Lerp(520f, 1040f, t / duration);
                float wave = Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(4f * Mathf.PI * f * t) * 0.25f;
                data[i] = wave * env * 0.45f;
            }
            AudioClip clip = AudioClip.Create("ItemPickup", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (Muted || source == null || clip == null)
            {
                return;
            }

            source.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateUndergroundAmbientDrone()
        {
            const float duration = 8.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(196505);
            float lpNoise = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float phase = t / duration;
                // Seamless periodic harmonic hum (54Hz + 81Hz + 108Hz) with slow breathing LFO
                float lfo = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * phase * 2f);
                float hum = 0.42f * Mathf.Sin(2f * Mathf.PI * 54f * t)
                          + 0.22f * Mathf.Sin(2f * Mathf.PI * 81f * t + 0.7f)
                          + 0.10f * Mathf.Sin(2f * Mathf.PI * 108f * t + 1.4f);

                // Very soft low-passed ventilation airflow hiss
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise = lpNoise * 0.965f + white * 0.035f;
                data[i] = Mathf.Clamp((hum * 0.28f * lfo + lpNoise * 0.45f) * 0.55f, -0.8f, 0.8f);
            }

            AudioClip clip = AudioClip.Create("UndergroundAmbientDrone", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTensionHeartbeatLoop()
        {
            const float duration = 1.0f;
            int samples = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0.16f * Mathf.Sin(2f * Mathf.PI * 36f * t);

                // First systolic thump ("lub") at 0.08s
                float dt1 = t - 0.08f;
                if (dt1 >= 0f && dt1 < 0.24f)
                {
                    float env1 = Mathf.Clamp01(dt1 * 90f) * Mathf.Exp(-dt1 * 24f);
                    sample += Mathf.Sin(2f * Mathf.PI * 54f * dt1) * env1 * 0.78f;
                }

                // Second diastolic thump ("dub") at 0.30s
                float dt2 = t - 0.30f;
                if (dt2 >= 0f && dt2 < 0.24f)
                {
                    float env2 = Mathf.Clamp01(dt2 * 90f) * Mathf.Exp(-dt2 * 28f);
                    sample += Mathf.Sin(2f * Mathf.PI * 44f * dt2) * env2 * 0.58f;
                }

                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("TensionHeartbeatLoop", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFootstep(string name, bool sprint)
        {
            float duration = sprint ? 0.1f : 0.085f;
            float decay = sprint ? 26f : 32f;
            float bodyFrequency = sprint ? 108f : 82f;
            System.Random random = new System.Random(sprint ? 37 : 19);

            return CreateClip(name, duration, time =>
            {
                float envelope = Mathf.Exp(-time * decay);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float body = Mathf.Sin(2f * Mathf.PI * bodyFrequency * time);
                return (noise * 0.4f + body * 0.6f) * envelope * 0.9f;
            });
        }

        private static AudioClip CreateSurfaceFootstep(string name, SurfaceKind surface)
        {
            System.Random random = new System.Random(41 + (int)surface * 17);
            float duration = surface == SurfaceKind.Water ? 0.16f : surface == SurfaceKind.MetalGrating ? 0.14f : 0.11f;
            return CreateClip(name, duration, time =>
            {
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                switch (surface)
                {
                    case SurfaceKind.Water:
                    {
                        float env = Mathf.Exp(-time * 16f);
                        float splash = Mathf.Sin(2f * Mathf.PI * (220f + 180f * Mathf.Sin(time * 90f)) * time);
                        return (noise * 0.7f + splash * 0.3f) * env * 0.85f;
                    }
                    case SurfaceKind.Gravel:
                    {
                        float env = Mathf.Exp(-time * 24f);
                        float crunch = Mathf.Sin(2f * Mathf.PI * 520f * time);
                        return (noise * 0.8f + crunch * 0.2f) * env * 0.9f;
                    }
                    case SurfaceKind.OilSlick:
                    {
                        float env = Mathf.Exp(-time * 28f);
                        float squelch = Mathf.Sin(2f * Mathf.PI * 140f * time);
                        return (noise * 0.3f + squelch * 0.7f) * env * 0.7f;
                    }
                    case SurfaceKind.MetalGrating:
                    {
                        float env = Mathf.Exp(-time * 18f);
                        float clang = Mathf.Sin(2f * Mathf.PI * 340f * time) * 0.6f + Mathf.Sin(2f * Mathf.PI * 690f * time) * 0.4f;
                        return (noise * 0.2f + clang * 0.8f) * env * 0.85f;
                    }
                    default:
                        return 0f;
                }
            });
        }

        private static AudioClip CreateJump()
        {
            const float duration = 0.16f;
            return CreateClip("Jump", duration, time =>
            {
                float progress = time / duration;
                float frequency = Mathf.Lerp(310f, 720f, progress);
                float envelope = Mathf.Sin(Mathf.PI * progress);
                return Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * 0.55f;
            });
        }

        /// <summary>A long scrape: filtered noise that fades over most of a second.</summary>
        private static AudioClip CreateSlide()
        {
            const float duration = 0.7f;
            System.Random random = new System.Random(83);
            float smoothed = 0f;
            return CreateClip("Slide", duration, time =>
            {
                float envelope = Mathf.Min(1f, time * 40f) * Mathf.Exp(-time * 3.5f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                smoothed += (noise - smoothed) * 0.35f;
                return smoothed * envelope;
            });
        }

        private static AudioClip CreateLand()
        {
            const float duration = 0.2f;
            System.Random random = new System.Random(71);
            return CreateClip("Land", duration, time =>
            {
                float envelope = Mathf.Exp(-time * 18f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float body = Mathf.Sin(2f * Mathf.PI * 68f * time);
                return (noise * 0.5f + body * 0.5f) * envelope;
            });
        }

        private static AudioClip CreateDamage()
        {
            const float duration = 0.24f;
            System.Random random = new System.Random(101);
            return CreateClip("Damage", duration, time =>
            {
                float envelope = Mathf.Exp(-time * 11f);
                float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 118f * time));
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                return (buzz * 0.42f + noise * 0.28f) * envelope;
            });
        }

        private static AudioClip CreateAlert()
        {
            const float duration = 0.38f;
            return CreateClip("Alert", duration, time =>
            {
                float envelope = Mathf.Exp(-time * 5.5f);
                float frequency = 74f + 18f * Mathf.Sin(2f * Mathf.PI * 5f * time);
                return Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * 0.7f;
            });
        }

        private static AudioClip CreateWin()
        {
            const float duration = 0.55f;
            return CreateClip("Win", duration, time =>
            {
                float envelope = Mathf.Exp(-time * 3.2f);
                float first = Mathf.Sin(2f * Mathf.PI * 660f * time);
                float second = Mathf.Sin(2f * Mathf.PI * 880f * time);
                return (first + second) * 0.5f * envelope * 0.5f;
            });
        }

        private static AudioClip CreateLose()
        {
            const float duration = 0.55f;
            return CreateClip("Lose", duration, time =>
            {
                float progress = time / duration;
                float frequency = Mathf.Lerp(260f, 70f, progress);
                float envelope = Mathf.Exp(-time * 4f);
                return Mathf.Sin(2f * Mathf.PI * frequency * time) * envelope * 0.55f;
            });
        }

        /// <summary>
        /// Four breaths of 0.625 s each: a short rasping inhale and a longer, heavier exhale, shaped noise over a low
        /// rumble. Every envelope is zero at the breath boundaries so the loop has no click.
        /// </summary>
        private static AudioClip CreateBreath()
        {
            const float breathSeconds = 0.625f;
            const float duration = breathSeconds * 4f;
            System.Random rng = new System.Random(4242);
            float filtered = 0f;
            return CreateClip("Breath", duration, time =>
            {
                float phase = (time % breathSeconds) / breathSeconds;
                float envelope = 0f;
                if (phase < 0.40f)
                {
                    envelope = Mathf.Sin(Mathf.PI * phase / 0.40f) * 0.55f;
                }
                else if (phase > 0.45f && phase < 0.95f)
                {
                    envelope = Mathf.Sin(Mathf.PI * (phase - 0.45f) / 0.50f) * 0.9f;
                }

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                filtered += (white - filtered) * 0.18f;
                float rumble = Mathf.Sin(2f * Mathf.PI * 85f * time) * 0.25f;
                return (filtered * 1.6f + rumble) * envelope * 0.6f;
            });
        }

        /// <summary>A big body's weight coming down: a low thud with a short scuff of noise on top.</summary>
        private static AudioClip CreateOniStep()
        {
            const float duration = 0.18f;
            System.Random random = new System.Random(313);
            return CreateClip("OniStep", duration, time =>
            {
                float envelope = Mathf.Exp(-time * 22f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float body = Mathf.Sin(2f * Mathf.PI * 58f * time);
                return (body * 0.75f + noise * 0.3f) * envelope;
            });
        }

        /// <summary>A knee and boot dragged along the floor: low-passed noise that swells and fades.</summary>
        private static AudioClip CreateOniScrape()
        {
            const float duration = 0.45f;
            System.Random random = new System.Random(617);
            float smoothed = 0f;
            return CreateClip("OniScrape", duration, time =>
            {
                float envelope = Mathf.Min(1f, time * 30f) * Mathf.Exp(-time * 5.5f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                smoothed += (noise - smoothed) * 0.22f;
                return smoothed * envelope * 1.4f;
            });
        }

        private static AudioClip CreateLockpickTick()
        {
            const float duration = 0.05f;
            System.Random rand = new System.Random(991);
            return CreateClip("LockpickTick", duration, time =>
            {
                float env = Mathf.Exp(-time * 110f);
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0);
                float click = Mathf.Sin(2f * Mathf.PI * 2200f * time);
                return (click * 0.7f + noise * 0.3f) * env;
            });
        }

        private static AudioClip CreateLockSuccess()
        {
            const float duration = 0.35f;
            return CreateClip("LockSuccess", duration, time =>
            {
                float env1 = Mathf.Exp(-time * 12f);
                float env2 = time > 0.08f ? Mathf.Exp(-(time - 0.08f) * 15f) : 0f;
                float ping = Mathf.Sin(2f * Mathf.PI * 1450f * time) * env1 * 0.5f;
                float clank = Mathf.Sin(2f * Mathf.PI * 480f * time) * env2 * 0.7f;
                return ping + clank;
            });
        }

        private static AudioClip CreateAlarmSiren()
        {
            const float duration = 1.2f;
            return CreateClip("AlarmSiren", duration, time =>
            {
                // Sweeping two-tone emergency siren
                float sirenFreq = 780f + 200f * Mathf.Sin(2f * Mathf.PI * (1f / duration) * time);
                float wave = Mathf.Sin(2f * Mathf.PI * sirenFreq * time);
                // Slight harmonic overtones for harsh industrial bite
                float overtone = Mathf.Sin(2f * Mathf.PI * sirenFreq * 2f * time) * 0.3f;
                return (wave + overtone) * 0.55f;
            });
        }

        private static AudioClip CreateReconfigAlarm()
        {
            const float duration = 2.1f;
            return CreateClip("ReconfigAlarm", duration, time =>
            {
                // Three pulses of 0.7 s: a high tone then a low one, each cut square at the pulse edge.
                float pulse = time % 0.7f;
                float tone = pulse < 0.35f ? 880f : 620f;
                float gate = Mathf.Clamp01(pulse * 60f) * Mathf.Clamp01((0.7f - pulse) * 60f);
                float wave = Mathf.Sin(2f * Mathf.PI * tone * time) + 0.35f * Mathf.Sin(2f * Mathf.PI * tone * 3f * time);
                return wave * 0.4f * gate;
            });
        }

        /// <summary>The wind at a door that opens onto the abyss (AbyssDraft plays it, a loop).</summary>
        public AudioClip AbyssWindClip { get; private set; }

        private static AudioClip CreateAbyssWind()
        {
            // Three seconds, looped: every component is a whole number of cycles in it, so the loop has no seam.
            const float duration = 3f;
            System.Random rand = new System.Random(731);
            const int partials = 36;
            float[] freq = new float[partials];
            float[] phase = new float[partials];
            float[] gain = new float[partials];
            for (int i = 0; i < partials; i++)
            {
                freq[i] = Mathf.Round((180f + 620f * (float)rand.NextDouble()) * duration) / duration;
                phase[i] = (float)(rand.NextDouble() * 2.0 * Mathf.PI);
                gain[i] = 200f / freq[i];
            }

            return CreateClip("AbyssWind", duration, time =>
            {
                // A slow gust, one and two cycles in the loop.
                float gust = 0.7f + 0.2f * Mathf.Sin(2f * Mathf.PI * time / duration) + 0.1f * Mathf.Sin(4f * Mathf.PI * time / duration + 1f);
                float sum = 0f;
                for (int i = 0; i < partials; i++)
                {
                    sum += gain[i] * Mathf.Sin(2f * Mathf.PI * freq[i] * time + phase[i]);
                }

                return sum * 0.14f * gust;
            });
        }

        private static AudioClip CreateRoomRumble()
        {
            // One second, looped: every component is a whole number of cycles in it, so the loop has no seam.
            const float duration = 1f;
            System.Random rand = new System.Random(517);
            const int partials = 24;
            float[] freq = new float[partials];
            float[] phase = new float[partials];
            for (int i = 0; i < partials; i++)
            {
                freq[i] = 160f + 30f * i;
                phase[i] = (float)(rand.NextDouble() * 2.0 * Mathf.PI);
            }

            return CreateClip("RoomRumble", duration, time =>
            {
                float low = Mathf.Sin(2f * Mathf.PI * 48f * time) * 0.5f + Mathf.Sin(2f * Mathf.PI * 72f * time) * 0.3f;
                float grind = 0f;
                for (int i = 0; i < partials; i++)
                {
                    grind += Mathf.Sin(2f * Mathf.PI * freq[i] * time + phase[i]);
                }

                float shudder = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 3f * time);
                return (low + grind * 0.035f) * shudder * 0.7f;
            });
        }

        private static AudioClip CreateRoomDock()
        {
            const float duration = 1.1f;
            System.Random rand = new System.Random(829);
            return CreateClip("RoomDock", duration, time =>
            {
                float thud = Mathf.Sin(2f * Mathf.PI * 52f * time) * Mathf.Exp(-time * 6f);
                float clank = Mathf.Sin(2f * Mathf.PI * 330f * time) * Mathf.Exp(-time * 9f) * 0.4f
                    + Mathf.Sin(2f * Mathf.PI * 517f * time) * Mathf.Exp(-time * 12f) * 0.25f;
                float burst = (float)(rand.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 30f) * 0.5f;
                return (thud * 0.9f + clank + burst) * 0.8f;
            });
        }

        private static AudioClip CreateDoorJam()
        {
            const float duration = 1.2f;
            System.Random rand = new System.Random(917);
            return CreateClip("DoorJam", duration, time =>
            {
                // A scrape that dies as the door catches (0 to 0.3 s), then a clank at 0.3 s and two smaller ones.
                float scrape = (float)(rand.NextDouble() * 2.0 - 1.0) * Mathf.Clamp01(1f - time / 0.3f) * 0.45f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 38f * time));
                float sound = scrape;
                float[] hits = { 0.3f, 0.55f, 0.8f };
                float[] gains = { 1f, 0.55f, 0.35f };
                for (int i = 0; i < hits.Length; i++)
                {
                    float t = time - hits[i];
                    if (t >= 0f)
                    {
                        sound += (Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * 463f * t) * 0.3f) * Mathf.Exp(-t * 14f) * gains[i];
                    }
                }

                return sound * 0.8f;
            });
        }

        private static AudioClip CreateTurnstileCreak()
        {
            const float duration = 0.9f;
            System.Random rand = new System.Random(731);
            return CreateClip("TurnstileCreak", duration, time =>
            {
                float env = Mathf.Sin(Mathf.PI * time / duration);
                float pitch = 210f + 70f * Mathf.Sin(2f * Mathf.PI * 2.2f * time) + 40f * time;
                float tone = Mathf.Sin(2f * Mathf.PI * pitch * time) * 0.5f + Mathf.Sin(2f * Mathf.PI * pitch * 2.03f * time) * 0.25f;
                float grit = (float)(rand.NextDouble() * 2.0 - 1.0) * 0.18f;
                return (tone + grit) * env * 0.6f;
            });
        }

        private static AudioClip CreateTurnstileCollapse()
        {
            const float duration = 1.8f;
            System.Random rand = new System.Random(733);
            return CreateClip("TurnstileCollapse", duration, time =>
            {
                // Groan of the bolts (0 to 0.7 s), the frame hitting the floor at 0.7 s, then bars clattering as it settles.
                float groan = Mathf.Sin(2f * Mathf.PI * (150f + 40f * time) * time) * Mathf.Clamp01(1f - time / 0.7f) * 0.35f;
                float t = time - 0.7f;
                float crash = 0f;
                if (t >= 0f)
                {
                    crash = Mathf.Sin(2f * Mathf.PI * 46f * t) * Mathf.Exp(-t * 5f) * 1.1f
                            + (float)(rand.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 9f) * 0.7f;
                    float[] hits = { 0.18f, 0.32f, 0.5f, 0.66f };
                    for (int i = 0; i < hits.Length; i++)
                    {
                        float h = t - hits[i];
                        if (h >= 0f)
                        {
                            crash += Mathf.Sin(2f * Mathf.PI * (260f + 90f * i) * h) * Mathf.Exp(-h * 16f) * 0.35f;
                        }
                    }
                }

                return (groan + crash) * 0.8f;
            });
        }

        private static AudioClip CreateWallBreak()
        {
            const float duration = 1.4f;
            System.Random rand = new System.Random(737);
            return CreateClip("WallBreak", duration, time =>
            {
                // The crack (a burst of grit and a low thump at once), then pieces of wall dropping at uneven times.
                float crack = ((float)(rand.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-time * 22f) * 0.9f
                              + Mathf.Sin(2f * Mathf.PI * 58f * time) * Mathf.Exp(-time * 7f) * 1.0f;
                float rubble = 0f;
                float[] drops = { 0.12f, 0.25f, 0.41f, 0.58f, 0.8f };
                for (int i = 0; i < drops.Length; i++)
                {
                    float h = time - drops[i];
                    if (h >= 0f)
                    {
                        rubble += ((float)(rand.NextDouble() * 2.0 - 1.0)) * Mathf.Exp(-h * 30f) * 0.35f
                                  + Mathf.Sin(2f * Mathf.PI * (90f + 35f * i) * h) * Mathf.Exp(-h * 14f) * 0.3f;
                    }
                }

                return (crack + rubble) * 0.75f;
            });
        }

        private static AudioClip CreateGateOpened()
        {
            const float duration = 0.85f;
            return CreateClip("GateOpened", duration, time =>
            {
                float env = Mathf.Exp(-time * 3.5f);
                float c = Mathf.Sin(2f * Mathf.PI * 523.25f * time);
                float e = Mathf.Sin(2f * Mathf.PI * 659.25f * time);
                float g = Mathf.Sin(2f * Mathf.PI * 783.99f * time);
                return (c + e + g) * 0.33f * env;
            });
        }

        private static AudioClip CreateDoorBarricade()
        {
            const float duration = 0.28f;
            System.Random rand = new System.Random(103);
            return CreateClip("DoorBarricade", duration, time =>
            {
                float env = Mathf.Exp(-time * 16f);
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0);
                float clank = Mathf.Sin(2f * Mathf.PI * 340f * time);
                return (clank * 0.65f + noise * 0.35f) * env;
            });
        }

        private static AudioClip CreateDoorBash()
        {
            const float duration = 0.45f;
            System.Random rand = new System.Random(211);
            float smoothed = 0f;
            return CreateClip("DoorBash", duration, time =>
            {
                float env = Mathf.Exp(-time * 9.5f);
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0);
                smoothed += (noise - smoothed) * 0.25f;
                float boom = Mathf.Sin(2f * Mathf.PI * 65f * time) + Mathf.Sin(2f * Mathf.PI * 130f * time) * 0.5f;
                return (boom * 0.7f + smoothed * 0.8f) * env;
            });
        }

        private static AudioClip CreateCanClatter()
        {
            const float duration = 0.55f;
            System.Random rand = new System.Random(521);
            return CreateClip("CanClatter", duration, time =>
            {
                float env1 = Mathf.Exp(-time * 25f);
                float env2 = time > 0.12f ? Mathf.Exp(-(time - 0.12f) * 22f) : 0f;
                float env3 = time > 0.26f ? Mathf.Exp(-(time - 0.26f) * 18f) : 0f;
                float ping1 = Mathf.Sin(2f * Mathf.PI * 1650f * time) * env1;
                float ping2 = Mathf.Sin(2f * Mathf.PI * 1920f * time) * env2;
                float ping3 = Mathf.Sin(2f * Mathf.PI * 1420f * time) * env3;
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0) * (env1 + env2) * 0.2f;
                return (ping1 + ping2 * 0.8f + ping3 * 0.6f + noise) * 0.65f;
            });
        }

        private static AudioClip CreateSmokeHiss()
        {
            const float duration = 1.1f;
            System.Random rand = new System.Random(887);
            float filter = 0f;
            return CreateClip("SmokeHiss", duration, time =>
            {
                float env = Mathf.Min(1f, time * 15f) * Mathf.Exp(-time * 1.8f);
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0);
                filter += (noise - filter) * 0.45f;
                return filter * env * 0.85f;
            });
        }

        private static AudioClip CreateDispClick(string name, float fromHz, float toHz)
        {
            const float duration = 0.09f;
            return CreateClip(name, duration, time =>
            {
                float k = time / duration;
                float hz = Mathf.Lerp(fromHz, toHz, k);
                float thunk = Mathf.Sin(2f * Mathf.PI * 140f * time) * Mathf.Exp(-time * 60f) * 0.5f;
                float tick = Mathf.Sin(2f * Mathf.PI * hz * time) * Mathf.Exp(-time * 70f) * 0.35f;
                return thunk + tick;
            });
        }

        private static AudioClip CreateFlashlightClick()
        {
            const float duration = 0.04f;
            return CreateClip("FlashlightClick", duration, time =>
            {
                float env = Mathf.Exp(-time * 120f);
                return Mathf.Sin(2f * Mathf.PI * 2600f * time) * env * 0.5f;
            });
        }

        private static AudioClip CreateFlashlightPop()
        {
            const float duration = 0.32f;
            System.Random rand = new System.Random(409);
            return CreateClip("FlashlightPop", duration, time =>
            {
                float popEnv = Mathf.Exp(-time * 45f);
                float buzzEnv = Mathf.Exp(-time * 8f);
                float pop = Mathf.Sin(2f * Mathf.PI * 850f * time) * popEnv * 0.8f;
                float buzz = Mathf.Sin(2f * Mathf.PI * 120f * time) * buzzEnv * 0.4f;
                float noise = (float)(rand.NextDouble() * 2.0 - 1.0) * popEnv * 0.35f;
                return (pop + buzz + noise) * 0.8f;
            });
        }

        private static AudioClip CreateSpikeImpale()
        {
            const float duration = 0.45f;
            System.Random rand = new System.Random(601);
            return CreateClip("SpikeImpale", duration, time =>
            {
                float env = Mathf.Exp(-time * 11f);
                float stab = Mathf.Sin(2f * Mathf.PI * 160f * time) * env;
                float crunch = (float)(rand.NextDouble() * 2.0 - 1.0) * env * 0.7f;
                return (stab * 0.65f + crunch * 0.75f) * 0.85f;
            });
        }

        private static AudioClip CreateElevatorStart()
        {
            const float duration = 1.6f;
            System.Random rand = new System.Random(733);
            return CreateClip("ElevatorStart", duration, time =>
            {
                // Valve hiss that fades out over the first second.
                float hiss = (float)(rand.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-time * 2.2f) * 0.45f;
                // Three gear clunks, each a low knock that dies quickly.
                float clunk = 0f;
                for (int i = 0; i < 3; i++)
                {
                    float t = time - (0.35f + i * 0.32f);
                    if (t >= 0f)
                    {
                        clunk += Mathf.Sin(2f * Mathf.PI * (95f - i * 12f) * t) * Mathf.Exp(-t * 22f);
                    }
                }

                // Motor hum swelling in under it.
                float hum = Mathf.Sin(2f * Mathf.PI * 55f * time) * Mathf.Clamp01(time * 1.2f) * Mathf.Exp(-Mathf.Max(0f, time - 1.1f) * 4f) * 0.3f;
                return hiss + clunk * 0.7f + hum;
            });
        }

        private static AudioClip CreateClip(string name, float duration, Func<float, float> generator)
        {
            int sampleCount = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = Mathf.Clamp(generator(i / (float)SampleRate), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, sampleCount, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void DestroyClip(AudioClip clip)
        {
            if (clip != null && !IsResourceAsset(clip))
            {
                Destroy(clip);
            }
        }

        private bool IsResourceAsset(AudioClip clip)
        {
            if (clip == null) return false;
            if (proceduralClips.Contains(clip)) return false;
            // Clips loaded via Resources.Load carry the asset filename (amb_* or sfx_*); never Destroy them.
            string n = clip.name;
            return n.StartsWith("amb_", StringComparison.Ordinal) || n.StartsWith("sfx_", StringComparison.Ordinal);
        }
    }
}
