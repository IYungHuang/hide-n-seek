using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// The oni's guess of where the player is: a probability for every room. It can only be changed by evidence
    /// (collapse, pull), by the oni having looked (clear), or by time passing (diffuse).
    /// </summary>
    public sealed class BeliefMap
    {
        private readonly IMapLayout layout;
        private readonly Dictionary<RoomId, int> index = new Dictionary<RoomId, int>();
        private readonly RoomId[] rooms;
        private readonly double[] mass;
        private readonly double[] scratch;

        public BeliefMap(IMapLayout layout)
        {
            this.layout = layout;
            rooms = new RoomId[layout.Rooms.Count];
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i] = layout.Rooms[i];
                index[rooms[i]] = i;
            }

            mass = new double[rooms.Length];
            scratch = new double[rooms.Length];
            Reset();
        }

        public float this[RoomId room] => index.TryGetValue(room, out int i) ? (float)mass[i] : 0f;

        public float Total
        {
            get
            {
                double sum = 0.0;
                for (int i = 0; i < mass.Length; i++)
                {
                    sum += mass[i];
                }

                return (float)sum;
            }
        }

        public void Reset()
        {
            for (int i = 0; i < mass.Length; i++)
            {
                mass[i] = 1.0 / mass.Length;
            }
        }

        public void Collapse(RoomId room)
        {
            if (!index.TryGetValue(room, out int target))
            {
                return;
            }

            Array.Clear(mass, 0, mass.Length);
            mass[target] = 1.0;
        }

        /// <summary>Moves <paramref name="strength"/> of all mass toward a room: half onto it, half shared by its neighbors.</summary>
        public void Pull(RoomId room, float strength)
        {
            if (!index.TryGetValue(room, out int target))
            {
                return;
            }

            double s = Math.Max(0.0, Math.Min(1.0, strength));
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(room);

            for (int i = 0; i < mass.Length; i++)
            {
                mass[i] *= 1.0 - s;
            }

            if (neighbors.Count == 0)
            {
                mass[target] += s;
            }
            else
            {
                mass[target] += s * 0.5;
                double each = s * 0.5 / neighbors.Count;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    mass[index[neighbors[i]]] += each;
                }
            }

            Normalize();
        }

        /// <summary>The oni looked here and found nothing: remove a share of this room's mass and renormalize.</summary>
        public void Clear(RoomId room, float fraction)
        {
            if (!index.TryGetValue(room, out int i))
            {
                return;
            }

            mass[i] *= 1.0 - Math.Max(0.0, Math.Min(1.0, fraction));
            Normalize();
        }

        /// <summary>Time passes: each room sends rate x dt of its mass to its neighbors, favoring familiar player routes.</summary>
        public void Diffuse(float deltaTime, float ratePerSecond, RouteHabits habits, float habitWeight)
        {
            double move = Math.Max(0.0, Math.Min(1.0, ratePerSecond * deltaTime));
            if (move <= 0.0)
            {
                return;
            }

            Array.Copy(mass, scratch, mass.Length);
            for (int i = 0; i < rooms.Length; i++)
            {
                IReadOnlyList<RoomId> neighbors = layout.Neighbors(rooms[i]);
                if (neighbors.Count == 0 || mass[i] <= 0.0)
                {
                    continue;
                }

                double weightSum = 0.0;
                for (int n = 0; n < neighbors.Count; n++)
                {
                    weightSum += Weight(rooms[i], neighbors[n], habits, habitWeight);
                }

                double outgoing = mass[i] * move;
                scratch[i] -= outgoing;
                for (int n = 0; n < neighbors.Count; n++)
                {
                    scratch[index[neighbors[n]]] += outgoing * Weight(rooms[i], neighbors[n], habits, habitWeight) / weightSum;
                }
            }

            Array.Copy(scratch, mass, mass.Length);
            Normalize();
        }

        public float NeighborMass(RoomId room)
        {
            double sum = 0.0;
            IReadOnlyList<RoomId> neighbors = layout.Neighbors(room);
            for (int n = 0; n < neighbors.Count; n++)
            {
                sum += mass[index[neighbors[n]]];
            }

            return (float)sum;
        }

        private static double Weight(RoomId from, RoomId to, RouteHabits habits, float habitWeight)
        {
            return habits == null ? 1.0 : 1.0 + habitWeight * habits.Frequency(from, to);
        }

        private void Normalize()
        {
            double sum = 0.0;
            for (int i = 0; i < mass.Length; i++)
            {
                sum += mass[i];
            }

            if (sum < 1e-12)
            {
                Reset();
                return;
            }

            for (int i = 0; i < mass.Length; i++)
            {
                mass[i] /= sum;
            }
        }
    }
}
