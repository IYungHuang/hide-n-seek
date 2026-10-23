using System;
using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(AudioSource))]
    public class GrayboxAudio : MonoBehaviour
    {
        public static GrayboxAudio Instance { get; private set; }

        public bool Muted { get; private set; }

        private const int SampleRate = 44100;

        private AudioSource source;
        private AudioClip footstepWalk;
        private AudioClip footstepSprint;
        private AudioClip jump;
        private AudioClip land;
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
            damage = CreateDamage();
            alert = CreateAlert();
            win = CreateWin();
            lose = CreateLose();

            Debug.Log("Graybox audio ready: 8 procedural clips.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.M))
            {
                Muted = !Muted;
                source.mute = Muted;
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
