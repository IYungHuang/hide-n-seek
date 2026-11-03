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

        /// <summary>
        /// How far the head look turns through the neck and the trunk (looks only). The heavy onis' helmet sits on a ring collar, so their
        /// neck turns less and the armoured trunk more (the user's pick, 2026-11-03: turning the neck 72 degrees stretched the cloth
        /// between helmet and shoulders); the Stalker keeps a person's.
        /// </summary>
        public HeadTurnRanges HeadRanges;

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

        /// <summary>The heavy onis' head turn: the neck less than a person's 72, the trunk more than 40 (a stated look, from the shots).</summary>
        public static readonly HeadTurnRanges HeavyHeadRanges = new HeadTurnRanges(30f, 55f);

        private static readonly OniLook standard = new OniLook
        {
            Prefab = HeavyModel, Scale = 1f, Tint = Color.white, HeadRanges = HeavyHeadRanges,
            StrideMetres = 1.4f, PatrolVolume = 0.45f, ChaseVolume = 0.9f, FootstepPitch = 1f
        };

        private static readonly OniLook breaker = new OniLook
        {
            Prefab = HeavyModel, Scale = 1.18f, Tint = new Color(0.9f, 0.5f, 0.5f), HeadRanges = HeavyHeadRanges,
            StrideMetres = 1.6f, PatrolVolume = 0.55f, ChaseVolume = 1.0f, FootstepPitch = 0.82f
        };

        // The Stalker prefab is shown as authored: the tint it once had was the stand-in on the heavy model.
        private static readonly OniLook stalker = new OniLook
        {
            Prefab = StalkerModel, Scale = 1f, Tint = Color.white, HeadRanges = HeadTurn.Human,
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
