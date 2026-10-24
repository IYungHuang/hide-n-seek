using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// One plain 2D source per player, so a single oni's sound is heard in each half of a split screen with the pan and
    /// the loudness that player would get from a 3D source. Used only with two players; one player keeps the 3D source.
    /// </summary>
    public sealed class SplitEars
    {
        private const float MinDistance = 2f;

        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly List<GameObject> objects = new List<GameObject>();
        private Transform owner;

        public IReadOnlyList<AudioSource> Sources => sources;

        /// <summary>Builds one source per player. Calling it again for the same count does nothing.</summary>
        public void Setup(Transform owner, int players)
        {
            if (this.owner == owner && sources.Count == players)
            {
                return;
            }

            Dispose();
            this.owner = owner;
            for (int i = 0; i < players; i++)
            {
                GameObject ear = new GameObject("Ear_" + (i + 1));
                ear.transform.SetParent(owner, false);
                AudioSource source = ear.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.reverbZoneMix = 0f;
                objects.Add(ear);
                sources.Add(source);
            }
        }

        /// <summary>Plays one shot once in every player's ear, aimed and faded from that player's point of view.</summary>
        public void Play(AudioClip clip, float volume, IReadOnlyList<PlayerRig> rigs, float maxDistance)
        {
            if (clip == null)
            {
                return;
            }

            Aim(rigs, maxDistance, volume, false);
            foreach (AudioSource source in sources)
            {
                // The source's own volume already carries the player's distance, so the shot adds no scale of its own.
                source.PlayOneShot(clip);
            }
        }

        /// <summary>Starts, updates or stops a looping sound (breath) in every player's ear.</summary>
        public void Loop(AudioClip clip, bool on, IReadOnlyList<PlayerRig> rigs, float maxDistance, float volume)
        {
            if (clip == null)
            {
                Stop();
                return;
            }

            Aim(rigs, maxDistance, volume, true);
            foreach (AudioSource source in sources)
            {
                if (!on)
                {
                    if (source.isPlaying)
                    {
                        source.Stop();
                    }

                    continue;
                }

                source.clip = clip;
                if (!source.isPlaying)
                {
                    source.Play();
                }
            }
        }

        public void Stop()
        {
            foreach (AudioSource source in sources)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
            }
        }

        /// <summary>Destroys the sources, e.g. when the match drops back to one player.</summary>
        public void Dispose()
        {
            foreach (GameObject ear in objects)
            {
                if (ear != null)
                {
                    Object.Destroy(ear);
                }
            }

            objects.Clear();
            sources.Clear();
            owner = null;
        }

        private void Aim(IReadOnlyList<PlayerRig> rigs, float maxDistance, float volume, bool loop)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                AudioSource source = sources[i];
                source.loop = loop;
                source.mute = GrayboxAudio.Instance != null && GrayboxAudio.Instance.Muted;
                if (owner == null || rigs == null || i >= rigs.Count || rigs[i] == null)
                {
                    source.volume = 0f;
                    source.panStereo = 0f;
                    continue;
                }

                Vector3 toOni = owner.position - rigs[i].transform.position;
                toOni.y = 0f;
                float distance = toOni.magnitude;
                float right = distance > 0.0001f ? Vector3.Dot(toOni / distance, rigs[i].transform.right) : 0f;
                source.panStereo = SplitAudio.Pan(i, sources.Count, right);
                source.volume = volume * SplitAudio.Volume(distance, MinDistance, maxDistance);
            }
        }
    }
}
