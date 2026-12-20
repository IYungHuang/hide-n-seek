using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Dead Space-inspired ambient dread audio director. Periodically selects a distant non-player room
    /// (2–3 rooms away) and emits a subtle 3D-spatialized metal groan (<c>Audio/sfx_metal_groan</c>) at
    /// low-mid volume with pitch variation so the underground facility feels ominously alive even when
    /// no monster is in sight.
    /// </summary>
    public sealed class DistantHorrorCueDirector : MonoBehaviour
    {
        private const string MetalGroanResourcePath = "Audio/sfx_metal_groan";

        private readonly List<Room> floorRooms = new List<Room>();
        private RoomMap roomMap;
        private AudioSource spatialSource;
        private AudioClip groanClip;
        private uint rngState = 0x5F3759DFu;

        public FloorDescentProfile CurrentProfile { get; private set; }
        public float NextCueDelay { get; private set; }
        public int CuesTriggeredCount { get; private set; }

        public static DistantHorrorCueDirector BuildForFloor(
            Transform parent,
            FloorDescentProfile profile,
            RoomMap map,
            IEnumerable<Room> rooms,
            ulong seed)
        {
            if (parent == null)
            {
                return null;
            }

            Transform existing = parent.Find("DistantHorrorCueDirector");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            var go = new GameObject("DistantHorrorCueDirector");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            DistantHorrorCueDirector director = go.AddComponent<DistantHorrorCueDirector>();
            director.Configure(profile, map, rooms, seed);
            return director;
        }

        public void Configure(
            FloorDescentProfile profile,
            RoomMap map,
            IEnumerable<Room> rooms,
            ulong seed)
        {
            CurrentProfile = profile;
            roomMap = map;
            floorRooms.Clear();
            if (rooms != null)
            {
                foreach (Room r in rooms)
                {
                    if (r != null)
                    {
                        floorRooms.Add(r);
                    }
                }
            }

            uint mixed = (uint)(seed ^ (seed >> 32) ^ 0x9E3779B9u);
            rngState = mixed == 0u ? 0x5F3759DFu : mixed;
            groanClip = Resources.Load<AudioClip>(MetalGroanResourcePath);

            EnsureAudioSource();
            NextCueDelay = ComputeNextInterval();
        }

        private void EnsureAudioSource()
        {
            if (spatialSource != null)
            {
                return;
            }

            var emitterObj = new GameObject("DistantCueEmitter");
            emitterObj.transform.SetParent(transform, false);
            spatialSource = emitterObj.AddComponent<AudioSource>();
            spatialSource.playOnAwake = false;
            spatialSource.loop = false;
            spatialSource.spatialBlend = 1f;
            spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
            spatialSource.minDistance = 6f;
            spatialSource.maxDistance = 42f;
            spatialSource.dopplerLevel = 0f;
        }

        private void Update()
        {
            if (floorRooms.Count == 0)
            {
                return;
            }

            NextCueDelay -= Time.deltaTime;
            if (NextCueDelay <= 0f)
            {
                TriggerCueNow();
            }
        }

        /// <summary>
        /// Immediately fires one distant horror audio cue in a room 2–3 steps away from the player
        /// (or silently no-ops if audio is unavailable) and schedules the next cue delay.
        /// </summary>
        public bool TriggerCueNow()
        {
            NextCueDelay = ComputeNextInterval();

            if (groanClip == null || floorRooms.Count == 0)
            {
                return false;
            }

            Room targetRoom = PickDistantRoom();
            if (targetRoom == null)
            {
                return false;
            }

            EnsureAudioSource();
            spatialSource.transform.position = targetRoom.Center + Vector3.up * 2.2f;
            spatialSource.pitch = NextRange(0.72f, 1.05f);
            float volume = Mathf.Lerp(0.18f, 0.34f, Mathf.Clamp01(CurrentProfile.AmbientDreadFactor));
            spatialSource.PlayOneShot(groanClip, volume);
            CuesTriggeredCount++;
            return true;
        }

        private Room PickDistantRoom()
        {
            Room playerRoom = ResolvePlayerRoom();
            if (playerRoom == null)
            {
                int idx = NextInt(floorRooms.Count);
                return floorRooms[idx];
            }

            // BFS over room neighbors to find rooms 2–3 steps away from the player.
            var dist = new Dictionary<Room, int>();
            var queue = new Queue<Room>();
            dist[playerRoom] = 0;
            queue.Enqueue(playerRoom);

            var idealCandidates = new List<Room>();
            var fallbackCandidates = new List<Room>();

            while (queue.Count > 0)
            {
                Room curr = queue.Dequeue();
                int d = dist[curr];
                if (d >= 2 && d <= 3)
                {
                    idealCandidates.Add(curr);
                }
                else if (d >= 1)
                {
                    fallbackCandidates.Add(curr);
                }

                if (d >= 4 || curr.Neighbors == null)
                {
                    continue;
                }

                for (int i = 0; i < curr.Neighbors.Count; i++)
                {
                    Room next = curr.Neighbors[i];
                    if (next != null && !dist.ContainsKey(next))
                    {
                        dist[next] = d + 1;
                        queue.Enqueue(next);
                    }
                }
            }

            if (idealCandidates.Count > 0)
            {
                return idealCandidates[NextInt(idealCandidates.Count)];
            }

            if (fallbackCandidates.Count > 0)
            {
                return fallbackCandidates[NextInt(fallbackCandidates.Count)];
            }

            // Final fallback: any room other than playerRoom
            for (int i = 0; i < floorRooms.Count; i++)
            {
                if (floorRooms[i] != playerRoom)
                {
                    return floorRooms[i];
                }
            }

            return null;
        }

        private Room ResolvePlayerRoom()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Player != null)
            {
                Vector3 pos = game.Player.transform.position;
                if (roomMap != null)
                {
                    return roomMap.Nearest(pos);
                }

                Room best = null;
                float bestSq = float.MaxValue;
                for (int i = 0; i < floorRooms.Count; i++)
                {
                    Room r = floorRooms[i];
                    if (r == null) continue;
                    float sq = (r.Center - pos).sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        best = r;
                    }
                }
                return best;
            }

            return floorRooms.Count > 0 ? floorRooms[0] : null;
        }

        private float ComputeNextInterval()
        {
            float baseInterval = CurrentProfile.DistantHorrorCueIntervalSeconds > 0.5f
                ? CurrentProfile.DistantHorrorCueIntervalSeconds
                : 42f;
            float jitter = NextRange(0.75f, 1.25f);
            return Mathf.Max(4f, baseInterval * jitter);
        }

        private uint NextUint()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return rngState;
        }

        private float NextRange(float min, float max)
        {
            float u = (NextUint() & 0xFFFFu) / 65535f;
            return min + (max - min) * u;
        }

        private int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            return (int)(NextUint() % (uint)maxExclusive);
        }
    }
}
