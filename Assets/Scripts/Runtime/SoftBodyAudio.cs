using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Procedural 3D foley audio emitter for standalone <see cref="SpringBoneGroup"/> and
    /// <see cref="ActiveSoftChain"/> objects, driven by <see cref="SoftAcousticSpec"/>.
    /// </summary>
    [DefaultExecutionOrder(10200)]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SoftBodyAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private static AudioClip clothFlutterClip;
        private static AudioClip leatherCreakClip;
        private static AudioClip whipCrackClip;
        private static AudioClip metalClankClip;

        private AudioSource audioSource;
        private SpringBoneGroup springCloth;
        private ActiveSoftChain softChain;
        private readonly SoftAcousticDetector detector = new SoftAcousticDetector();

        public SoftAcousticTrigger LastTrigger { get; private set; }
        public int TriggerCount { get; private set; }

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 1f;
            audioSource.dopplerLevel = 0.2f;

            springCloth = GetComponent<SpringBoneGroup>();
            softChain = GetComponent<ActiveSoftChain>();
            EnsureClips();
        }

        private void LateUpdate()
        {
            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            if (springCloth == null)
            {
                springCloth = GetComponent<SpringBoneGroup>();
            }

            if (softChain == null)
            {
                softChain = GetComponent<ActiveSoftChain>();
            }

            SoftAcousticSpec spec;
            float tipSpeed;
            bool floorContact;

            if (springCloth != null)
            {
                spec = springCloth.ActiveAcousticSpec;
                tipSpeed = springCloth.TipSpeed;
                floorContact = springCloth.IsFloorContacting;
            }
            else if (softChain != null)
            {
                spec = softChain.ActiveAcousticSpec;
                tipSpeed = softChain.TipSpeed;
                floorContact = softChain.IsFloorContacting;
            }
            else
            {
                return;
            }

            SoftAcousticTrigger trigger = detector.Evaluate(in spec, tipSpeed, floorContact, Time.deltaTime);
            if (!trigger.Triggered)
            {
                return;
            }

            LastTrigger = trigger;
            TriggerCount++;

            if (GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted)
            {
                return;
            }

            AudioClip clip = ClipFor(trigger.Kind);
            if (audioSource != null && clip != null)
            {
                audioSource.maxDistance = Mathf.Max(2f, spec.AudibleRangeMeters);
                audioSource.pitch = trigger.Pitch;
                audioSource.PlayOneShot(clip, trigger.Volume);
            }
        }

        private static AudioClip ClipFor(SoftAcousticKind kind)
        {
            switch (kind)
            {
                case SoftAcousticKind.ClothFlutter: return clothFlutterClip;
                case SoftAcousticKind.LeatherCreak: return leatherCreakClip;
                case SoftAcousticKind.WhipCrack: return whipCrackClip;
                case SoftAcousticKind.MetalClank: return metalClankClip;
                default: return clothFlutterClip;
            }
        }

        private static void EnsureClips()
        {
            if (clothFlutterClip == null)
            {
                clothFlutterClip = BuildClothFlutterClip();
            }

            if (leatherCreakClip == null)
            {
                leatherCreakClip = BuildLeatherCreakClip();
            }

            if (whipCrackClip == null)
            {
                whipCrackClip = BuildWhipCrackClip();
            }

            if (metalClankClip == null)
            {
                metalClankClip = BuildMetalClankClip();
            }
        }

        public static float[] SynthesizeSamples(SoftAcousticKind kind)
        {
            switch (kind)
            {
                case SoftAcousticKind.ClothFlutter: return SynthesizeClothFlutter();
                case SoftAcousticKind.LeatherCreak: return SynthesizeLeatherCreak();
                case SoftAcousticKind.WhipCrack: return SynthesizeWhipCrack();
                case SoftAcousticKind.MetalClank: return SynthesizeMetalClank();
                default: return SynthesizeClothFlutter();
            }
        }

        private static AudioClip BuildClothFlutterClip() => MakeClip("SoftClothFlutter", SynthesizeClothFlutter());
        private static AudioClip BuildLeatherCreakClip() => MakeClip("SoftLeatherCreak", SynthesizeLeatherCreak());
        private static AudioClip BuildWhipCrackClip() => MakeClip("SoftWhipCrack", SynthesizeWhipCrack());
        private static AudioClip BuildMetalClankClip() => MakeClip("SoftMetalClank", SynthesizeMetalClank());

        private static float[] SynthesizeClothFlutter()
        {
            // Subtle airy rustle: band-pass noise (~900-2200 Hz) with gentle envelope, zero tonal hum
            int samples = (int)(SampleRate * 0.22f);
            float[] data = new float[samples];
            var rng = new System.Random(101);
            float lpHigh = 0f;
            float lpLow = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                env *= env;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpHigh = lpHigh * 0.72f + n * 0.28f;
                lpLow = lpLow * 0.91f + n * 0.09f;
                float band = lpHigh - lpLow;
                data[i] = Mathf.Clamp(band * env * 0.55f, -0.45f, 0.45f);
            }

            return data;
        }

        private static float[] SynthesizeLeatherCreak()
        {
            // Dry muted leather rub + soft dull thump (no FM sine wave)
            int samples = (int)(SampleRate * 0.18f);
            float[] data = new float[samples];
            var rng = new System.Random(202);
            float lpMid = 0f;
            float lpSub = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 2.0f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Muted 180-550 Hz rub noise + irregular friction modulation
                lpMid = lpMid * 0.90f + n * 0.10f;
                lpSub = lpSub * 0.97f + n * 0.03f;
                float rub = lpMid - lpSub * 0.6f;
                float grain = 0.7f + 0.3f * Mathf.Sin(t * 23f + lpSub * 4f);
                data[i] = Mathf.Clamp(rub * grain * env * 0.65f, -0.45f, 0.45f);
            }

            return data;
        }

        private static float[] SynthesizeWhipCrack()
        {
            // 30ms airy whoosh lead-in -> 6ms broadband supersonic crack -> crisp dry tail
            int samples = (int)(SampleRate * 0.18f);
            float[] data = new float[samples];
            var rng = new System.Random(303);
            float lpWhoosh = 0f;
            float prevN = 0f;
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpWhoosh = lpWhoosh * 0.85f + n * 0.15f;
                float hpCrack = n - prevN * 0.6f;
                prevN = n;

                float sample;
                if (sec < 0.030f)
                {
                    float u = sec / 0.030f;
                    sample = lpWhoosh * (u * u) * 0.35f;
                }
                else
                {
                    float dt = sec - 0.030f;
                    float env = dt < 0.006f ? 1f : Mathf.Exp(-(dt - 0.006f) * 32f);
                    sample = hpCrack * env * 0.90f;
                }

                data[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            return data;
        }

        private static float[] SynthesizeMetalClank()
        {
            // Realistic forged-iron chain rattle: 4 tightly spaced micro-impacts (links slapping each other & floor)
            // Short body thud + gritty high-pass metallic grit + heavily damped short iron modes (no long bell ring)
            int samples = (int)(SampleRate * 0.24f);
            float[] data = new float[samples];
            var rng = new System.Random(404);

            float[] hitTimes = { 0.000f, 0.016f, 0.035f, 0.058f };
            float[] hitGains = { 1.00f, 0.68f, 0.45f, 0.28f };
            float[] hitFreqs = { 165f, 210f, 145f, 190f };

            float prevN = 0f;
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hpNoise = n - prevN * 0.85f;
                prevN = n;

                float sum = 0f;
                for (int h = 0; h < hitTimes.Length; h++)
                {
                    float dt = sec - hitTimes[h];
                    if (dt < 0f || dt > 0.075f)
                    {
                        continue;
                    }

                    // Dull iron/concrete body thud (25ms decay)
                    float thud = Mathf.Sin(2f * Mathf.PI * hitFreqs[h] * dt) * Mathf.Exp(-dt * 75f) * 0.45f;
                    // Gritty metallic transient scrape (35ms decay)
                    float grit = hpNoise * Mathf.Exp(-dt * 55f) * 0.65f;
                    // Short, heavily damped inharmonic iron clack (45ms decay, zero bell sustain)
                    float iron = (Mathf.Sin(2f * Mathf.PI * 1420f * dt) * 0.22f
                                  + Mathf.Sin(2f * Mathf.PI * 2390f * dt) * 0.16f
                                  + Mathf.Sin(2f * Mathf.PI * 3680f * dt) * 0.10f)
                                 * Mathf.Exp(-dt * 85f);

                    sum += (thud + grit + iron) * hitGains[h];
                }

                data[i] = Mathf.Clamp(sum * 0.85f, -1f, 1f);
            }

            return data;
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
