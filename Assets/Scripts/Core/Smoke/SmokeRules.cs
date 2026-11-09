namespace HideNSeek.Core
{
    /// <summary>
    /// The numbers of the smoke field (the user, 2026-11-09: smoke that spreads by its own concentration, drifts into rooms that are open
    /// to it, is drawn out by the abyss and by each room's vent). All of them are set values of a stated model, not measurements: the field is a
    /// flat grid per room (smoke taken as even from the floor to <see cref="SmokeHeight"/>; the hot layer that really lies under the
    /// ceiling is folded into that one layer, a stated simplification), a diffusion, a ceiling jet of hot smoke, a one-way pull toward
    /// openings onto the abyss and a vent; no pressure, no eddies, no wind between rooms.
    /// </summary>
    public static class SmokeRules
    {
        /// <summary>Side of a grid cell (m).</summary>
        public const float CellSize = 0.5f;

        /// <summary>
        /// How fast smoke spreads inside a room (m^2/s). Set far above molecular diffusion on purpose: it stands for the stirring of a room's
        /// air (convection), so a grenade's cloud fills a room in seconds, not hours. Doubled from 0.6 to 1.2 on the user's call
        /// (2026-11-09, "房間內擴散更快"); <see cref="SourceRate"/> was set again with it.
        /// </summary>
        public const float Diffusion = 1.2f;

        /// <summary>The field is advanced in steps of this many seconds (10 Hz); each is cut into stable sub-steps.</summary>
        public const float StepSeconds = 0.1f;

        /// <summary>
        /// The pull of an opening onto the abyss (m/s): fastest in the opening, falling to nothing <see cref="PullReach"/> away. Set value.
        /// </summary>
        public const float PullSpeed = 1.5f;
        public const float PullReach = 2f;

        /// <summary>The share of smoke that gets through a grating (a turnstile, a roll-up grate): the rest is the bars. Set value.</summary>
        public const float GratingShare = 0.7f;

        /// <summary>The smoke is taken to stand evenly from the floor to this height (m); the walls are 4 m.</summary>
        public const float SmokeHeight = 3f;

        /// <summary>
        /// Sight is summed along its line every <see cref="SampleStep"/> m; the smoke stops it once the optical depth reaches
        /// <see cref="BlockDepth"/> (the light left is e^-2, about 13 %). Set values.
        /// </summary>
        public const float SampleStep = 0.25f;
        public const float BlockDepth = 2f;

        /// <summary>How long a canister pours out smoke (s).</summary>
        public const float SourceSeconds = 25f;

        /// <summary>
        /// What a canister pours out, as optical depth per metre times square metres per second (a cell takes rate * dt / cell area), and the
        /// share of every cell's smoke that the room's ventilation vent draws out each second (the rooms have ceilings, so smoke cannot rise
        /// out). Set values, the user's pick 2026-11-09 ("折衷"): a canister pours <see cref="SourceSeconds"/> 25 s and a shut room stays
        /// blocked about 35 s; the vent (0.06 / s, 216 air changes an hour, a strong extract) is weaker than the first draft's 0.12. They were set
        /// together by <c>SmokeFieldTests.AClosedRoomBlocksSightAboutThirtyFiveSeconds</c> (measured 35.7 s, first blocked at 1.0 s).
        /// </summary>
        public const float SourceRate = 7f;
        public const float VentRate = 0.06f;

        /// <summary>
        /// The ceiling jet (the user, 2026-11-09; a stated model, set values, not measurements). Hot smoke from a canister rises to the
        /// ceiling and runs along it much faster than diffusion would spread it: hot smoke is carried radially away from each live source at
        /// <see cref="CeilingJetSpeed"/> times (1 - r / <see cref="CeilingJetReach"/>) for r under the reach (8 m, past the hex's corner at 7.5 m: a ceiling jet runs to the walls, it does not die halfway; the user, 2026-11-09). Of the
        /// same order as ceiling jets under fire plumes. Cool smoke is not carried; walls stop it; the mass is kept.
        /// </summary>
        public const float CeilingJetSpeed = 1.0f;
        public const float CeilingJetReach = 8f;

        /// <summary>
        /// Heat (a stated model, not a measurement; the user's call, 2026-11-09). Smoke is held in two kinds: hot (what a canister pours) and
        /// cool. Hot turns cool at <see cref="CoolRate"/> per second (set value: about 6 s to cool, a share e^-1 left hot after that). Inside a
        /// room and through an opening by plain diffusion both kinds act alike; what sight reads is the sum. Hot smoke also runs along the ceiling away from a
        /// canister (<see cref="CeilingJetSpeed"/>) and drives a current through an opening (below).
        /// </summary>
        public const float CoolRate = 1f / 6f;

        /// <summary>
        /// The buoyant exchange current through an opening between two rooms (the user's call, 2026-11-09, "改成真的氣流": the first draft, a
        /// multiplier on the diffusion through the opening, only made hot smoke 1.2 times faster at 3 s). Where one side's air near the
        /// opening is warmer than the other's (more of its smoke still hot), hot smoke leaves that side and the cooler side's air comes back, as a current of
        /// <see cref="CurrentSpeed"/> times the difference of the two sides' hot share (how much of the smoke at the opening is still hot;
        /// clear air is cool) toward the cooler side. The speed is a set value
        /// of the same order as the door flows measured in fire tests (about 0.5-1.5 m/s at the top of a doorway), not a measurement. The
        /// current takes smoke from the hot side's cells within <see cref="CurrentReach"/> of the opening and lands it in the cool side's cells
        /// within <see cref="CurrentThrow"/>, so it comes in as a tongue along the door's axis; the same volume returns the other way.
        /// </summary>
        public const float CurrentSpeed = 0.8f;
        public const float CurrentReach = 1.5f;
        public const float CurrentThrow = 2f;

        /// <summary>
        /// The plume outside an opening onto the abyss (the user's call, 2026-11-09: smoke drawn out must not vanish at the door plane). A
        /// strip <see cref="PlumeLength"/> m long along the opening's outward normal, as wide as the opening growing by
        /// <see cref="PlumeSpread"/> m per metre out; the smoke in it is carried out at the opening's pull and thins by
        /// <see cref="PlumeThinning"/> per second as it mixes into the abyss's air; what passes the far end is gone. Set values.
        /// </summary>
        public const float PlumeLength = 4f;
        public const float PlumeSpread = 0.5f;
        public const float PlumeThinning = 0.8f;

        /// <summary>How far a canister's jet throws its smoke before it slows into the room's air (m); a set value (SmokeField.Jet).</summary>
        public const float JetRadius = 2f;

        /// <summary>Below this peak (optical depth per metre) a room's smoke is taken as gone.</summary>
        public const float Faint = 1e-3f;

        /// <summary>Whether this much smoke along a line stops the sight.</summary>
        public static bool Blocks(float opticalDepth) => opticalDepth >= BlockDepth;
    }
}
