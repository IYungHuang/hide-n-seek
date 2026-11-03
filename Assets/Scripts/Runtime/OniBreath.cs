using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Heavy, rapid breathing: a 3D loop that plays while the oni lies in wait, and while it is too spent to run.</summary>
    [RequireComponent(typeof(OniController))]
    public class OniBreath : MonoBehaviour
    {
        public const float AudibleDistance = 10f;
        private const float BreathVolume = 0.9f;

        private OniController oni;

        /// <summary>The single-player 3D source.</summary>
        public AudioSource Source { get; private set; }

        /// <summary>The per-player sources, or null unless exactly two players are in the match.</summary>
        public SplitEars Ears { get; private set; }

        /// <summary>The oni is ambushing, so it should be breathing (true even when the machine has no audio device).</summary>
        public bool IsBreathing { get; private set; }

        private void Awake()
        {
            oni = GetComponent<OniController>();
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.loop = true;
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = 2f;
            Source.maxDistance = AudibleDistance;
            Source.dopplerLevel = 0f;
            Source.volume = BreathVolume;
        }

        private void Update()
        {
            GrayboxAudio audio = GrayboxAudio.Instance;
            bool lowStamina = oni != null && (oni.Endurance.IsSpent || (oni.Endurance.Ratio < 0.35f && oni.State == OniState.Chase));
            IsBreathing = oni != null && (oni.State == OniState.Ambush || lowStamina) && audio != null && audio.BreathClip != null;
            Source.mute = audio != null && audio.Muted;

            IReadOnlyList<PlayerRig> rigs = GrayboxGame.Instance != null ? GrayboxGame.Instance.Players : null;
            if (rigs != null && rigs.Count == 2)
            {
                // Two players each hear the breath panned into their own half; the shared 3D source stays quiet.
                if (Ears == null)
                {
                    Ears = new SplitEars();
                }

                Ears.Setup(transform, 2);
                if (Source.isPlaying)
                {
                    Source.Stop();
                }

                Ears.Loop(audio != null ? audio.BreathClip : null, IsBreathing, rigs, AudibleDistance, BreathVolume);
                return;
            }

            if (Ears != null)
            {
                Ears.Dispose();
                Ears = null;
            }

            if (IsBreathing && !Source.isPlaying)
            {
                Source.clip = audio.BreathClip;
                Source.Play();
            }
            else if (!IsBreathing && Source.isPlaying)
            {
                Source.Stop();
            }
        }
    }
}
