using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>
    /// A player that tries to get away, using only what a player could know: the maze layout, where it is, and where it
    /// has seen an oni with its own eyes (clear line, any direction, as if it keeps glancing around). It never reads an
    /// oni's brain, intent, belief map or an oni it cannot see. It turns its body directly, like a quick mouse flick.
    /// </summary>
    public sealed class EscapeBot : IPlayerInput
    {
        private const float DecideEvery = 0.25f;
        private const float ThreatMemory = 3f;
        private const float SightRange = 32f;

        /// <summary>False: just wander from room to room (used to measure how far away onis first spot a player).</summary>
        public bool Evade = true;

        public Gait LastGait { get; private set; }

        private readonly PlayerController self;
        private readonly PlayerStamina stamina;
        private readonly IReadOnlyList<OniController> onis;
        private readonly RoomMap map;
        private readonly SeededRandom random;
        private readonly Vector3[] lastSeen;
        private readonly float[] lastSeenAt;

        private Room goal;
        private Vector3 door;
        private bool throughDoor;
        private float nextDecision;

        public EscapeBot(PlayerController self, IReadOnlyList<OniController> onis, RoomMap map, ulong seed)
        {
            this.self = self;
            stamina = self.GetComponent<PlayerStamina>();
            this.onis = onis;
            this.map = map;
            random = new SeededRandom(seed);
            lastSeen = new Vector3[onis.Count];
            lastSeenAt = new float[onis.Count];
            Forget();
        }

        public void Forget()
        {
            for (int i = 0; i < lastSeenAt.Length; i++)
            {
                lastSeenAt[i] = -100f;
            }

            goal = null;
            nextDecision = 0f;
        }

        public bool SeesAnOni { get; private set; }

        public PlayerInputFrame Read()
        {
            Look();
            if (Time.time >= nextDecision || goal == null)
            {
                nextDecision = Time.time + DecideEvery;
                Decide();
            }

            Vector3 target = Steer();
            Vector3 flat = target - self.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
            {
                self.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            }

            bool threatened = Threatened();
            bool sprint = SeesAnOni && stamina.Pool.Ratio > 0.5f;
            // Unhunted, an evading player walks (quiet, recovers); a wandering one just runs like most players do.
            bool walk = Evade && !threatened;
            LastGait = sprint ? Gait.Sprint : (walk ? Gait.Walk : Gait.Run);
            return new PlayerInputFrame { MoveY = 1f, Sprint = sprint, Walk = walk && !sprint };
        }

        private void Look()
        {
            SeesAnOni = false;
            Vector3 eye = self.transform.position + Vector3.up * self.Body.CameraHeight;
            for (int i = 0; i < onis.Count; i++)
            {
                OniController oni = onis[i];
                if (!oni.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 at = oni.EyePosition;
                if (Vector3.Distance(eye, at) > SightRange)
                {
                    continue;
                }

                if (!Physics.Linecast(eye, at, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) ||
                    hit.collider.GetComponentInParent<OniController>() == oni)
                {
                    lastSeen[i] = oni.transform.position;
                    lastSeenAt[i] = Time.time;
                    SeesAnOni = true;
                }
            }
        }

        private bool Threatened()
        {
            if (!Evade)
            {
                return false;
            }

            for (int i = 0; i < lastSeenAt.Length; i++)
            {
                if (Time.time - lastSeenAt[i] <= ThreatMemory)
                {
                    return true;
                }
            }

            return false;
        }

        private void Decide()
        {
            Room here = map.Nearest(self.transform.position);
            if (Threatened())
            {
                Room best = null;
                float bestScore = float.MinValue;
                foreach (Room next in here.Neighbors)
                {
                    Vector3 doorway = (here.Center + next.Center) * 0.5f;
                    float mine = Flat(self.transform.position, doorway);
                    float nearestOni = float.MaxValue;
                    for (int i = 0; i < lastSeenAt.Length; i++)
                    {
                        if (Time.time - lastSeenAt[i] <= ThreatMemory)
                        {
                            nearestOni = Mathf.Min(nearestOni, Flat(lastSeen[i], doorway));
                        }
                    }

                    // Never run toward a door the oni would reach first.
                    if (nearestOni <= mine)
                    {
                        continue;
                    }

                    float score = nearestOni - mine;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = next;
                    }
                }

                if (best != null && (goal == null || best != goal || !throughDoor))
                {
                    SetGoal(here, best);
                }

                return;
            }

            if (goal == null || (throughDoor && map.Nearest(self.transform.position) == goal &&
                                 Flat(self.transform.position, goal.Center) < 2f))
            {
                Room next = here.Neighbors[random.NextInt(here.Neighbors.Count)];
                SetGoal(here, next);
            }
        }

        private void SetGoal(Room here, Room next)
        {
            if (goal == next)
            {
                return;
            }

            goal = next;
            door = (here.Center + next.Center) * 0.5f;
            throughDoor = false;
        }

        private Vector3 Steer()
        {
            if (goal == null)
            {
                return self.transform.position + self.transform.forward;
            }

            if (!throughDoor && Flat(self.transform.position, door) < 0.8f)
            {
                throughDoor = true;
            }

            return throughDoor ? goal.Center : door;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
