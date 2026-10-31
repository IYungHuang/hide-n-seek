using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>What an oni kind looks and sounds like. The rules never read this (D-039); the rules half is <see cref="OniArchetypeCatalog"/>.</summary>
    public struct OniLook
    {
        /// <summary>Which model: <see cref="OniLooks.HeavyModel"/> or <see cref="OniLooks.StalkerModel"/>.</summary>
        public string Prefab;

        /// <summary>Uniform size of the model; 1 leaves the prefab as authored.</summary>
        public float Scale;

        /// <summary>Multiplies the model's material colours; white leaves them as authored.</summary>
        public Color Tint;

        /// <summary>Footsteps: metres per step, volumes while patrolling and chasing, and pitch.</summary>
        public float StrideMetres;
        public float PatrolVolume;
        public float ChaseVolume;
        public float FootstepPitch;
    }

    public static class OniLooks
    {
        public const string HeavyModel = "Heavy";
        public const string StalkerModel = "Stalker";

        private static readonly OniLook standard = new OniLook
        {
            Prefab = HeavyModel, Scale = 1f, Tint = Color.white,
            StrideMetres = 1.4f, PatrolVolume = 0.45f, ChaseVolume = 0.9f, FootstepPitch = 1f
        };

        private static readonly OniLook breaker = new OniLook
        {
            Prefab = HeavyModel, Scale = 1.18f, Tint = new Color(0.9f, 0.5f, 0.5f),
            StrideMetres = 1.6f, PatrolVolume = 0.55f, ChaseVolume = 1.0f, FootstepPitch = 0.82f
        };

        // The Stalker prefab is shown as authored: the tint it once had was the stand-in on the heavy model.
        private static readonly OniLook stalker = new OniLook
        {
            Prefab = StalkerModel, Scale = 1f, Tint = Color.white,
            StrideMetres = 1.15f, PatrolVolume = 0.35f, ChaseVolume = 0.75f, FootstepPitch = 1.22f
        };

        /// <summary>The look for <paramref name="id"/>; a kind without an entry looks like a standard oni.</summary>
        public static OniLook For(OniArchetype id)
        {
            switch (id)
            {
                case OniArchetype.Breaker: return breaker;
                case OniArchetype.Stalker: return stalker;
                default: return standard;
            }
        }
    }
}
