using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Heavy steps for an oni, one every stride, quiet scrapes while it is down low. One player hears it as a 3D sound
    /// where the oni really is; two players each hear their own half of it through <see cref="SplitEars"/>.
    /// </summary>
    [RequireComponent(typeof(OniController))]
    public class OniFootsteps : MonoBehaviour
    {
        public float AudibleDistance = 18f;
        public float ChaseVolume = 0.9f;
        public float PatrolVolume = 0.45f;
        public float ScrapeVolume = 0.3f;
        public float StrideMetres = 1.4f;

        /// <summary>The volume of the last step, before distance and mute: tests and tuning read this.</summary>
        public float LastStepVolume { get; private set; }

        /// <summary>True when the last step was a crouched scrape rather than a step.</summary>
        public bool LastStepWasScrape { get; private set; }

        public int Steps { get; private set; }

        /// <summary>The single-player 3D source; null volume is dealt with by <see cref="Ears"/> when two play.</summary>
        public AudioSource Source { get; private set; }

        /// <summary>The per-player sources, or null unless exactly two players are in the match.</summary>
        public SplitEars Ears { get; private set; }

        private OniController oni;
        private Vector3 lastPosition;
        private float walked;

        private void Awake()
        {
            oni = GetComponent<OniController>();
            lastPosition = transform.position;
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = 2f;
            Source.maxDistance = AudibleDistance;
            Source.dopplerLevel = 0f;
            Source.volume = 1f;
        }

        private void Start()
        {
            if (oni != null)
            {
                if (oni.Archetype == OniArchetype.Breaker)
                {
                    StrideMetres = 1.6f;
                    PatrolVolume = 0.55f;
                    ChaseVolume = 1.0f;
                    Source.pitch = 0.82f;
                }
                else if (oni.Archetype == OniArchetype.Stalker)
                {
                    StrideMetres = 1.15f;
                    PatrolVolume = 0.35f;
                    ChaseVolume = 0.75f;
                    Source.pitch = 1.22f;
                }
            }
        }

        private void Update()
        {
            if (oni == null)
            {
                return;
            }

            GrayboxAudio audio = GrayboxAudio.Instance;
            IReadOnlyList<PlayerRig> rigs = Players();
            KeepEars(rigs);

            Source.mute = audio != null && audio.Muted;
            if (audio == null)
            {
                return;
            }

            Vector3 moved = transform.position - lastPosition;
            lastPosition = transform.position;
            moved.y = 0f;
            // A teleport (setup, reset) is not walking: it must not fire a burst of steps.
            if (moved.magnitude > 1f)
            {
                return;
            }

            bool crouched = oni.PostureState.IsLow;
            walked += moved.magnitude;
            float stride = crouched ? StrideMetres * 0.5f : StrideMetres;
            if (walked < stride)
            {
                return;
            }

            walked = 0f;
            bool scrape = crouched || oni.IsSpikeSlowed;
            AudioClip clip = scrape ? audio.OniScrapeClip : audio.OniStepClip;
            if (clip == null)
            {
                return;
            }

            LastStepWasScrape = scrape;
            LastStepVolume = scrape ? ScrapeVolume : oni.State == OniState.Chase ? ChaseVolume : PatrolVolume;
            Steps++;
            if (Ears != null && rigs != null)
            {
                Ears.Play(clip, LastStepVolume, rigs, AudibleDistance);
            }
            else
            {
                Source.PlayOneShot(clip, LastStepVolume);
            }
        }

        private static IReadOnlyList<PlayerRig> Players() =>
            GrayboxGame.Instance != null ? GrayboxGame.Instance.Players : null;

        private void KeepEars(IReadOnlyList<PlayerRig> rigs)
        {
            int players = rigs != null ? rigs.Count : 0;
            if (players == 2)
            {
                if (Ears == null)
                {
                    Ears = new SplitEars();
                }

                Ears.Setup(transform, 2);
            }
            else if (Ears != null)
            {
                Ears.Dispose();
                Ears = null;
            }
        }
    }
}
