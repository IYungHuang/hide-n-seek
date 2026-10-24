using System;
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

        private const int SampleRate = 44100;

        private AudioSource source;
        private AudioClip footstepWalk;
        private AudioClip footstepSprint;
        private AudioClip jump;
        private AudioClip land;
        private AudioClip slide;
        private AudioClip damage;
        private AudioClip alert;
        private AudioClip win;
        private AudioClip lose;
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
            source.reverbZoneMix = 0f;

            footstepWalk = CreateFootstep("FootstepWalk", false);
            footstepSprint = CreateFootstep("FootstepSprint", true);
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

            Debug.Log("Graybox audio ready: 12 procedural clips.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                SetMuted(!Muted);
            }
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (source != null)
            {
                source.mute = muted;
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
        }

        public void PlayFootstep(bool sprinting)
        {
            if (Muted || source == null || Time.time < nextFootstepAt)
            {
                return;
            }

            nextFootstepAt = Time.time + (sprinting ? 0.27f : 0.44f);
            source.PlayOneShot(sprinting ? footstepSprint : footstepWalk, sprinting ? 0.32f : 0.18f);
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

        private void Play(AudioClip clip, float volume)
        {
            if (Muted || source == null || clip == null)
            {
                return;
            }

            source.PlayOneShot(clip, volume);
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

        private static void DestroyClip(AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
            }
        }
    }
}
