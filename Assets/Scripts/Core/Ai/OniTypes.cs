namespace HideNSeek.Core
{
    public enum OniState
    {
        Patrol,
        Investigate,
        Chase,
        Ambush
    }

    /// <summary>Distinct demon archetype classifying physical attributes, movement, perception, and abilities.</summary>
    public enum OniArchetype
    {
        Standard = 0,
        Breaker = 1,
        Stalker = 2
    }

    /// <summary>Raw facts about one player, measured by the engine layer. The brain derives hearing and sensing from these.</summary>
    public struct PlayerObservation
    {
        public int PlayerId;
        public RoomId Room;
        public float Distance;
        public bool Visible;
        public bool Moving;
        public bool MovingRecently;
        public bool Sprinting;
        public bool LandingNoisy;
        public bool Overstay;
        public float NoiseLevel;

        /// <summary>A wall or closed door is between the oni and this player, so being close does not count as noticing them.</summary>
        public bool Walled;
    }

    /// <summary>A door pushed open somewhere. Distance is from the oni to the door; Loudness uses the player noise scale.</summary>
    public struct DoorNoise
    {
        public RoomId RoomA;
        public RoomId RoomB;
        public float Loudness;
        public float Distance;

        /// <summary>Increases with every door push. The oni answers each id once.</summary>
        public long Id;
    }

    /// <summary>What the oni should do this tick. Never idle: either pursue directly or head to <see cref="NextRoom"/>.</summary>
    public struct OniIntent
    {
        public OniState State;
        public bool PursueDirect;
        public int TargetPlayerId;
        public RoomId NextRoom;

        /// <summary>Deliberate pause to look around (the only time the oni may stand still).</summary>
        public bool Scan;

        /// <summary>Standing at the ambush spot, waiting. Like <see cref="Scan"/>, a deliberate pause.</summary>
        public bool Hold;

        /// <summary>While ambushing: the room to stand in, and the neighboring room whose door to watch.</summary>
        public RoomId AmbushRoom;

        public RoomId AmbushWatch;

        /// <summary>True when heading toward an unexplored frontier room after a floor reconfiguration.</summary>
        public bool Exploring;
    }

    /// <summary>Tunable AI numbers. Distances are in world units, times in seconds.</summary>
    public sealed class OniTuning
    {
        public float ChaseMemorySeconds = 5f;
        public float SearchSeconds = 7f;
        public float PredictionChance = 0.45f;
        public float PredictionInterval = 1.2f;
        public float PredictionMinDistance = 14f;
        public float PredictionMaxAgeSeconds = 2f;
        public float AlertCooldownSeconds = 2.5f;
        public float RecentAlertSeconds = 2f;
        public float SearchArrivalDelaySeconds = 0.8f;

        public float NoiseThreshold = 0.2f;
        public float LoudHearingRange = 26f;
        public float NoisyHearingRange = 16f;

        /// <summary>How far another oni hears a grab struggle as a loud moment (D-052).</summary>
        public float StruggleHearingRange = 12f;
        public float QuietHearingRange = 5f;
        public float OverstayHearingRange = 40f;
        public float AdjacentMovementRange = 18f;

        /// <summary>A visible player this close is chased in a straight line even from another room.</summary>
        public float DirectPursuitRange = 10f;

        /// <summary>Anyone this close is noticed regardless of facing or sound.</summary>
        public float CloseSenseRange = 1.5f;

        public float VisionHalfAngleDegrees = 60f;
        public float VisionRange = 32f;
        public float ScanSeconds = 1.5f;

        /// <summary>False falls back to random patrol and search; used as the baseline when measuring the belief map.</summary>
        public bool UseBeliefMap = true;

        /// <summary>
        /// Seconds after it walks into a room during which a patrol pick leaves out the way back (a first step into the room it came
        /// from), unless every way goes back (the user's recording, 2026-11-03: an oni that had just come through a door picked a goal
        /// behind it and walked straight back through). Per kind, like the rest of the tuning.
        /// </summary>
        public float NoBacktrackSeconds = 3f;

        public int PatrolMinRooms = 2;
        public int PatrolMaxRooms = 6;
        public int SearchRadiusRooms = 2;

        public static OniTuning Breaker() => new OniTuning
        {
            ChaseMemorySeconds = 4.0f,
            SearchSeconds = 6.0f,
            VisionRange = 28f,
            VisionHalfAngleDegrees = 65f,
            LoudHearingRange = 24f,
            NoisyHearingRange = 14f,
            QuietHearingRange = 4f,
            DirectPursuitRange = 9f,
            CloseSenseRange = 1.6f
        };

        public static OniTuning Stalker() => new OniTuning
        {
            ChaseMemorySeconds = 7.5f,
            SearchSeconds = 8.5f,
            VisionRange = 34f,
            VisionHalfAngleDegrees = 55f,
            LoudHearingRange = 32f,
            NoisyHearingRange = 20f,
            QuietHearingRange = 7f,
            DirectPursuitRange = 11f,
            CloseSenseRange = 1.35f
        };

        public static OniTuning ForArchetype(OniArchetype archetype) => OniArchetypeCatalog.For(archetype).Tuning();
    }
}
