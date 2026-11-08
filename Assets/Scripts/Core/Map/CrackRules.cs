using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Cracked walls (D-082): a move squeezes some walls until they crack, and a player can kick one down. Rules only: the numbers
    /// are starting values the user can change after playing, and the momentum figures are a stated model (a kicking leg about 11 kg
    /// at about 12 m/s, with the body following), not measurements. A body running into a wall does not count; only a kick, a tool, a
    /// prop's hit or an oni's bash does.
    /// </summary>
    public static class CrackRules
    {
        /// <summary>Damage (kg m/s) a wall takes before it breaks.</summary>
        public const float WallStrength = 450f;

        /// <summary>A blow weaker than this does nothing, and every blow loses this much first.</summary>
        public const float MomentumFloor = 40f;

        public const float KickMomentum = 130f;
        public const float KickSeconds = 1.2f;
        public const float KickLoudness = 0.8f;

        /// <summary>The survivor's kick clip (<c>KickWall.fbx</c>, tools/blender/survivor_kick.py): one kick of <see cref="KickSeconds"/>, so it loops while the key is held.</summary>
        public const string KickClip = "KickWall";

        /// <summary>
        /// How far into a kick cycle the blow lands: the frame at which the boot is furthest ahead of the hips, measured on the clip in Blender
        /// (the most forward vertex of the boot mesh, frames 9-18: 0.972 m at frame 13, 0.985 m at frame 14, 0.970 m at frame 15; frame 14 is 13
        /// frames into the 30 fps clip). The Mixamo source's furthest frame (46 of "Rifle Turn And Kick") is frame 13; the added return does not move it.
        /// </summary>
        public const float KickHitSeconds = 13f / 30f;

        /// <summary>
        /// How far from the wall face (metres, along the facing, from the capsule's axis) the sole of a kick just reaches it: measured in the game on
        /// the baked skin of the survivor playing <c>KickWall</c> (the foremost point of the boot, 0.986 m ahead of the axis, 0.88 m up, at about 0.43 s;
        /// Blender has 0.985 m ahead of the hips on the same clip). Farther than this the leg does not reach; nearer than <see cref="KickBand"/> inside it
        /// the body first steps back. The player must also face the wall within <see cref="KickAngleDegrees"/>.
        /// </summary>
        public const float KickReach = 0.985f;
        public const float KickAngleDegrees = 60f;

        /// <summary>The body walks to a spot this wide (metres), its far edge at <see cref="KickReach"/> from the wall along its facing: nearer than that it backs off first.</summary>
        public const float KickBand = 0.03f;

        /// <summary>Farther than <see cref="KickReach"/> by up to this much (metres) the body steps in slowly to the spot (as it does at a door); farther still the wall is out of reach.</summary>
        public const float KickStepIn = 0.12f;

        public const float PryMomentum = 190f;
        public const float PrySeconds = 0.8f;
        public const float PryLoudness = 0.35f;

        /// <summary>
        /// How far into a pry the bar comes down on the wall (heave end of the two authored takes, <c>pry_insert</c> to <c>pry_heave</c>): the blow lands
        /// then and the bar goes back for the rest of <see cref="PrySeconds"/>. A look's timing, set by the takes, not a measurement.
        /// </summary>
        public const float PryHitSeconds = 0.5f;

        /// <summary>
        /// How far the bar's working end (its hook or its chisel) stands past the fist, metres (the crowbar model at 0.65 m long, held at its taped
        /// grip: the tape centre is 0.22 m from the chisel end, the hook end 0.43 m). A set value from the model, with the fist at the bent arms' front.
        /// </summary>
        public const float PryBarAhead = 0.22f;

        /// <summary>How far from the capsule's axis (metres) a crowbar's working end reaches a wall: the bent arms' front (<see cref="BodySpec.ArmsFront"/>) and the bar beyond the fist.</summary>
        public static float PryReach(float armsFront) => armsFront + PryBarAhead;

        public const float GelFuseSeconds = 3f;

        // ---- Placing a breach gel (the user's pick, 2026-11-08, "蹲下來貼": a visible action, not an instant) ----

        /// <summary>
        /// The survivor's one-knee kneel for placing a gel (<c>GelKneel.fbx</c>, tools/blender/gel_kneel_clip.py: the user's Mixamo "Kneeling Down" to the hold of "Pistol
        /// Kneeling Idle", then "Rifle Kneel To Stand"). The first pick, the pick-up's squat, sank the eyes 0.8 m and put the hands out of the view.
        /// </summary>
        public const string GelClip = "GelKneel";

        /// <summary>The body has to face the wall's normal within this many degrees to place a gel (a kick and a swing door accept 60); the placing turns it square.</summary>
        public const float GelAngleDegrees = 30f;

        /// <summary>
        /// How far the capsule's axis stands from the wall's face while the gel goes on (m): the axis is under the hips of the kneel's hold, and from there the kneeling arms
        /// reach the stick point (the takes <c>gel_press</c>, <c>gel_pinch</c> and <c>gel_pull</c> are authored with the wall that far ahead; right wrist 0.469 m from its
        /// shoulder, arm 0.492 m). The stick point itself is the rule it always was: the nearest point of the face at chest height (<c>WallKick.TryStickGel</c>).
        /// </summary>
        public const float GelStandAt = 0.469f;

        /// <summary>The body kneels side-on: the wall is on its right, this many degrees off straight ahead (the user's approved pose, 2026-11-08).</summary>
        public const float GelSideDegrees = 45f;

        /// <summary>The body walks to <see cref="GelStandAt"/> within this much (m) before it kneels.</summary>
        public const float GelStandBand = 0.04f;

        /// <summary>The kneel as the clip plays it (30 fps: 21 frames down, held to frame 49, 26 frames of rise).</summary>
        public const float GelDownSeconds = 21f / 30f;

        /// <summary>The hold ends and the rise begins here (s into the clip).</summary>
        public const float GelRiseAtSeconds = 49f / 30f;

        public const float GelClipSeconds = 75f / 30f;

        /// <summary>When the gel goes on the wall (s into the kneel): the right hand has pressed it home just after the body is down (the user's number; the descent takes 0.70 s).</summary>
        public const float GelPressSeconds = GelDownSeconds + 0.07f;

        /// <summary>The ring is taken from the press on and drawn back by here; the fuse starts then, 0.75 s after the press (the user's "about 0.75 s after use").</summary>
        public const float GelArmSeconds = GelPressSeconds + 0.75f;

        /// <summary>The left hand has the ring at this time (the pinch take is full here, the pull begins).</summary>
        public const float GelPinchSeconds = GelPressSeconds + 0.35f;

        /// <summary>
        /// How far the ring is drawn back along the gel's axis, metres (the take <c>gel_pull</c>): the longest pull <c>tools/blender/gel_side_kneel.py</c> found with the left
        /// wrist within 30 degrees of flexion and 25 sideways, no arm skin inside the body and the elbow under 138 degrees (gel_side.json "pull").
        /// </summary>
        public const float GelPullMetres = 0.03f;

        /// <summary>How far the stick point is over the floor (m), lowered from the chest's 1.0 m (the user's pick, 2026-11-08): kneeling, the work is in front of the hands, not at the lens.</summary>
        public const float GelStickHeight = 0.85f;
        public const float GelLoudness = 1f;
        public const float GelBlastRadius = 2f;

        /// <summary>The chance that each wall of the floor, with a room across and no door, cracks after a move.</summary>
        public const float ExtraCrackChance = 0.34f;

        /// <summary>The spike dead zone in front of a cracked wall, on both sides of it: metres out from the wall and metres across.</summary>
        public const float DeadZoneDepth = 2f;
        public const float DeadZoneWidth = 3f;

        /// <summary>What a blow of <paramref name="momentum"/> adds to a wall's damage.</summary>
        public static float Damage(float momentum) => momentum > MomentumFloor ? momentum - MomentumFloor : 0f;

        /// <summary>
        /// How hard an oni's bash hits relative to a survivor's kick (<see cref="OniArchetypeDefinition.CrackBlowFactor"/>), as the momentum
        /// to pass to a wall so that it takes <c>Damage(KickMomentum) * factor</c>: a survivor and an ordinary oni need 5 blows, a Breaker
        /// (factor 2, half the effort, the user's rule 2026-11-08) 3.
        /// </summary>
        public static float OniBlowMomentum(float factor) => Damage(KickMomentum) * factor + MomentumFloor;

        /// <summary>
        /// The walls that crack by chance after a move (<see cref="ExtraCrackChance"/> each): every wall of the floor, because the whole floor
        /// spreads and closes, not only the rooms that changed places (the user's target, 2026-11-08: 3-4 a floor on floors 3-5). A wall is an
        /// edge with a room across and no door on either side, not an exit gate's, not cracked yet; if none of them rolls a crack, one of them
        /// cracks anyway (at least one per move, when any could, counting the <paramref name="crackedThisMove"/> walls the repair of the way
        /// already cracked). Each wall is rolled once, for the first of its two sides in the layout's room order and edge order; the mark belongs
        /// to that room's edge. <paramref name="layout"/> must stand as the rooms do after the move. Marks nothing itself.
        /// </summary>
        public static IReadOnlyList<(RoomId Room, int LocalEdge)> ExtraCracks(ArrangedLayout layout, RoomDoors doors, IRandom random, int crackedThisMove = 0)
        {
            List<(RoomId Room, int LocalEdge)> cracks = new List<(RoomId, int)>();
            List<(RoomId Room, int LocalEdge)> rollable = new List<(RoomId, int)>();
            HashSet<(RoomId, int)> rolled = new HashSet<(RoomId, int)>();
            foreach (RoomId room in layout.Rooms)
            {
                IReadOnlyList<ResolvedEdge> edges = layout.Edges(room);
                for (int local = 0; local < 6; local++)
                {
                    ResolvedEdge edge = edges[local];
                    if (edge.State != EdgeState.Wall || !edge.Across.HasValue || rolled.Contains((edge.Room, edge.LocalEdge)))
                    {
                        continue;
                    }

                    rolled.Add((edge.Room, edge.LocalEdge));
                    rolled.Add((edge.Across.Value, edge.AcrossLocalEdge));
                    if (doors[edge.Room, edge.LocalEdge] != EdgeDoorKind.None || doors[edge.Across.Value, edge.AcrossLocalEdge] != EdgeDoorKind.None
                        || doors.Cracked(edge.Room, edge.LocalEdge) || doors.Cracked(edge.Across.Value, edge.AcrossLocalEdge))
                    {
                        continue;
                    }

                    rollable.Add((edge.Room, edge.LocalEdge));
                    if (random.NextFloat() < ExtraCrackChance)
                    {
                        cracks.Add((edge.Room, edge.LocalEdge));
                    }
                }
            }

            // Every move cracks at least one wall (the user's rule, 2026-11-08, "至少一道"): when no roll came up, one of the walls that
            // could have is taken, by the same random so the move stays reproducible.
            if (cracks.Count + crackedThisMove == 0 && rollable.Count > 0)
            {
                cracks.Add(rollable[random.NextInt(rollable.Count)]);
            }

            return cracks;
        }
    }
}
