using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Heavy, rapid breathing: a 3D loop that plays while the oni lies in wait, and while it is too spent to run.</summary>
    [RequireComponent(typeof(OniController))]
    public class OniBreath : MonoBehaviour
    {
        public const float AudibleDistance = 10f;

        private OniController oni;

        public AudioSource Source { get; private set; }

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
            Source.volume = 0.9f;
        }

        private void Update()
        {
            GrayboxAudio audio = GrayboxAudio.Instance;
            IsBreathing = oni != null && (oni.State == OniState.Ambush || oni.Stamina.IsExhausted) && audio != null && audio.BreathClip != null;
            Source.mute = audio != null && audio.Muted;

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
