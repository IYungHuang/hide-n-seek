using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Short-lived record of doors being pushed, so listeners can react a few frames later.</summary>
    public sealed class DoorNoiseLog
    {
        public const float LifetimeSeconds = 0.5f;

        public readonly struct Entry
        {
            public readonly RoomId RoomA;
            public readonly RoomId RoomB;
            public readonly float Loudness;
            public readonly Vector3 Position;
            public readonly float Time;
            public readonly IDoorBody Source;
            public readonly long Id;

            public Entry(long id, RoomId a, RoomId b, float loudness, Vector3 position, float time, IDoorBody source)
            {
                Id = id;
                RoomA = a;
                RoomB = b;
                Loudness = loudness;
                Position = position;
                Time = time;
                Source = source;
            }
        }

        private readonly List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        public int TotalAdded { get; private set; }

        public void Add(RoomId a, RoomId b, float loudness, Vector3 position, IDoorBody source)
        {
            TotalAdded++;
            entries.Add(new Entry(TotalAdded, a, b, loudness, position, Time.time, source));
        }

        /// <summary>
        /// Appends recent door noises with distances measured from the listener. The listener's own are skipped, and so are those
        /// whose pusher the listener <paramref name="recognises"/> (an oni that sees the ally at the door knows it is not the
        /// player; a door it hears but does not see being pushed is a door, whoever pushed it).
        /// </summary>
        public void Collect(Vector3 listener, IDoorBody self, List<DoorNoise> into, System.Func<IDoorBody, Vector3, bool> recognises = null)
        {
            entries.RemoveAll(e => Time.time - e.Time > LifetimeSeconds);
            into.Clear();
            foreach (Entry entry in entries)
            {
                if (entry.Source != null && ReferenceEquals(entry.Source, self))
                {
                    continue;
                }

                // A player watching through the observe camera is out of play: a door they pushed just before is not evidence either.
                if (entry.Source is PlayerController watcher && watcher.Rig != null && watcher.Rig.Observing)
                {
                    continue;
                }

                if (entry.Source != null && recognises != null && recognises(entry.Source, entry.Position))
                {
                    continue;
                }

                float dx = entry.Position.x - listener.x;
                float dz = entry.Position.z - listener.z;
                into.Add(new DoorNoise
                {
                    RoomA = entry.RoomA,
                    RoomB = entry.RoomB,
                    Loudness = entry.Loudness,
                    Distance = Mathf.Sqrt(dx * dx + dz * dz),
                    Id = entry.Id
                });
            }
        }

        public void Clear()
        {
            entries.Clear();
            TotalAdded = 0;
        }
    }
}
