using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A wall a move cracked (D-082): <see cref="RoomDoors.Cracked"/> says which wall of which room, this is what happens on it. Blows
    /// (a kick, later a tool, a prop's hit or an oni's bash) add their momentum to <see cref="Damage"/> through one entrance,
    /// <see cref="TakeBlow"/>; at <see cref="CrackRules.WallStrength"/> the wall breaks: both rooms' plugs open at once and the edge becomes
    /// a <see cref="EdgeDoorKind.Hole"/>, walked both ways by people and onis, or an opening onto the abyss where no room stands across.
    /// <para>
    /// The crack belongs to one room's wall and turns with it. The wall across (whatever room stands there now) is cracked too, so the
    /// crack is drawn on both faces and a blow from either room counts. It is drawn only while the plug is shut and, for a crack the current
    /// move made, once the rooms have docked; it can be hit only while the floor is at rest. Two cracked walls that come to face each other
    /// are one wall: blows on either add to the one with the lower room id.
    /// </para>
    /// </summary>
    public sealed class CrackedWall : MonoBehaviour
    {
        private RoomMap map;
        private Room room;
        private int localEdge;
        private ulong seed;
        private CrackDecal ownDecal;
        private CrackDecal partnerDecal;
        private Room partnerRoom;
        private int partnerEdge = -1;
        private CrackedWall forwardTo;
        private bool pendingDock;
        private readonly List<SignSag> signs = new List<SignSag>();
        private float wobbleAt = -10f;
        private static readonly List<GameObject> FallenSigns = new List<GameObject>();

        public Room Room => room;

        public int LocalEdge => localEdge;

        /// <summary>Momentum (kg m/s, after the floor of each blow) the wall has taken.</summary>
        public float Damage { get; private set; }

        public float Damage01 => Mathf.Clamp01(Damage / CrackRules.WallStrength);

        public bool IsBroken { get; private set; }

        /// <summary>The crack is drawn on this room's face of the wall just now.</summary>
        public bool IsShown => ownDecal != null && ownDecal.IsShown;

        /// <summary>The middle of this room's side of the wall, in the world, and the way it faces out of the room.</summary>
        public Vector3 Midpoint => Panels.transform.TransformPoint(Panels.ClosedMidLocal);

        public Vector3 Normal => Panels.transform.TransformDirection(Panels.OutwardLocal);

        private RoomEdgePanels Panels => room.Edges[localEdge].Panels;

        private RoomId Id => RoomMap.ToId(room);

        /// <summary>The wall's face is there to be seen and hit: still a wall, the plug shut all the way.</summary>
        private bool IsShutWall
        {
            get
            {
                if (IsBroken || room == null || Panels == null)
                {
                    return false;
                }

                ArrangedLayout layout = (ArrangedLayout)map.Layout;
                return layout.Edges(Id)[localEdge].State == EdgeState.Wall && Panels.IsFullyShut && Panels.TargetShut;
            }
        }

        /// <summary>A blow does something: the wall is shut, the crack has been shown (not a new one of a move still going), and the floor is at rest.</summary>
        public bool IsHittable
        {
            get
            {
                ReconfigDirector director = GrayboxGame.Instance != null ? GrayboxGame.Instance.Reconfig : null;
                return IsShutWall && !pendingDock && director != null && director.Phase == ReconfigPhase.Idle;
            }
        }

        public static CrackedWall Create(Transform parent, RoomMap map, Room room, int localEdge, ulong floorSeed, bool docked)
        {
            GameObject host = new GameObject("CrackedWall_" + room.Coord.x + "_" + room.Coord.y + "_" + localEdge);
            host.transform.SetParent(parent, false);
            CrackedWall crack = host.AddComponent<CrackedWall>();
            crack.map = map;
            crack.room = room;
            crack.localEdge = localEdge;
            crack.seed = floorSeed ^ (0xC4A5UL << 32) ^ (ulong)((room.Coord.x + 64) * 4096 + (room.Coord.y + 64) * 16 + localEdge);
            crack.pendingDock = !docked;
            crack.ownDecal = new CrackDecal(crack.Panels, crack.seed, "Crack_Own");
            crack.TakeSigns(crack.Panels);
            map.Cracks.Add(crack);
            crack.RefreshPartner();
            crack.RefreshLook();
            if (docked)
            {
                crack.AddZones();
            }

            return crack;
        }

        /// <summary>The rooms have docked: a crack made by the move is shown, and hittable from now on.</summary>
        public void Dock()
        {
            pendingDock = false;
            AddZones();
        }

        /// <summary>
        /// The spikes do not rise in front of the wall, on either side of it (<see cref="CrackRules.DeadZoneDepth"/> by
        /// <see cref="CrackRules.DeadZoneWidth"/>): the zone belongs to each room's floor, turns with it and outlasts the wall.
        /// </summary>
        private void AddZones()
        {
            AddZone(room, Panels);
            if (partnerRoom != null && partnerRoom.Edges[partnerEdge]?.Panels != null)
            {
                AddZone(partnerRoom, partnerRoom.Edges[partnerEdge].Panels);
            }
        }

        private static void AddZone(Room floor, RoomEdgePanels panels)
        {
            // The plug's frame is the room's.
            Vector3 mid = panels.ClosedMidLocal;
            Vector3 inward = -panels.OutwardLocal;
            floor.AddDeadZone(new SpikeDeadZone(mid.x, mid.z, inward.x, inward.z, CrackRules.DeadZoneDepth, CrackRules.DeadZoneWidth));
        }

        private void Update()
        {
            if (IsBroken)
            {
                return;
            }

            RefreshPartner();
            bool shown = IsShutWall && !pendingDock;
            ownDecal.SetShown(shown);
            partnerDecal?.SetShown(shown && partnerRoom.Edges[partnerEdge].Panels != null && partnerRoom.Edges[partnerEdge].Panels.IsFullyShut);
            HangSigns(shown);
        }

        /// <summary>Finds what stands across the wall now (a move changes it) and puts the crack's other face on it.</summary>
        private void RefreshPartner()
        {
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            ResolvedEdge edge = layout.Edges(Id)[localEdge];
            Room across = edge.State == EdgeState.Wall && edge.Across.HasValue ? map.Get(edge.Across.Value) : null;
            int acrossEdge = across != null ? edge.AcrossLocalEdge : -1;
            if (across != partnerRoom || acrossEdge != partnerEdge)
            {
                partnerDecal?.Destroy();
                partnerDecal = null;
                partnerRoom = across;
                partnerEdge = acrossEdge;
                if (across != null && across.Edges[acrossEdge]?.Panels != null)
                {
                    partnerDecal = new CrackDecal(across.Edges[acrossEdge].Panels, seed ^ 0x9E3779B97F4A7C15UL, "Crack_Across");
                    TakeSigns(across.Edges[acrossEdge].Panels);
                    partnerDecal.Rebuild(Damage01);
                    if (!pendingDock)
                    {
                        // A room that now stands across a docked crack gets its strip too.
                        AddZone(across, across.Edges[acrossEdge].Panels);
                    }
                }
            }

            // Two cracks that face one another are one wall: the one with the higher room id hands its blows on.
            forwardTo = null;
            if (across != null)
            {
                foreach (CrackedWall other in map.Cracks)
                {
                    if (other != null && other != this && !other.IsBroken && other.room == across && other.localEdge == acrossEdge && ArrangedLayout.IsLower(RoomMap.ToId(other.room), Id))
                    {
                        forwardTo = other;
                    }
                }
            }
        }

        private void RefreshLook()
        {
            ownDecal.Rebuild(Damage01);
            partnerDecal?.Rebuild(Damage01);
        }

        /// <summary>This crack is the wall between rooms <paramref name="a"/> and <paramref name="b"/> and it still stands (a wall, not broken, not a doorway now).</summary>
        public bool Joins(RoomId a, RoomId b)
        {
            if (IsBroken || room == null)
            {
                return false;
            }

            RefreshPartner();
            if (partnerRoom == null)
            {
                return false;
            }

            RoomId mine = Id, theirs = RoomMap.ToId(partnerRoom);
            return (mine.Equals(a) && theirs.Equals(b)) || (mine.Equals(b) && theirs.Equals(a));
        }

        /// <summary>Whether <paramref name="collider"/> is one of the plug's colliders on either face of this wall (a prop that hits it hits the crack).</summary>
        public bool OwnsCollider(Collider collider)
        {
            if (collider == null || IsBroken || room == null)
            {
                return false;
            }

            RoomEdgePanels hit = collider.GetComponentInParent<RoomEdgePanels>();
            return hit != null && (hit == Panels || (partnerRoom != null && hit == partnerRoom.Edges[partnerEdge]?.Panels));
        }

        /// <summary>
        /// How far along <paramref name="facing"/> (planar) from <paramref name="point"/> the face of this wall is, at the height of the point: what
        /// the sole of a kick has to cover (it is not the nearest distance to the wall when the body stands at an angle to it). False when the line
        /// meets no panel of it.
        /// </summary>
        public bool TryAlong(Vector3 point, Vector3 facing, out float along)
        {
            along = float.MaxValue;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            var ray = new Ray(point, facing.normalized);
            foreach (RoomEdgePanels panels in new[] { Panels, partnerRoom != null ? partnerRoom.Edges[partnerEdge]?.Panels : null })
            {
                if (panels == null)
                {
                    continue;
                }

                foreach (BoxCollider box in panels.Colliders)
                {
                    if (box.Raycast(ray, out RaycastHit hit, 20f) && hit.distance < along)
                    {
                        along = hit.distance;
                    }
                }
            }

            return along < float.MaxValue;
        }

        /// <summary>
        /// Whether a body at <paramref name="point"/> facing <paramref name="facing"/> (planar) has this wall within <paramref name="reach"/> of
        /// either face and within <see cref="CrackRules.KickAngleDegrees"/> of straight at it; <paramref name="distance"/> is the planar distance to it.
        /// </summary>
        public bool TryReach(Vector3 point, Vector3 facing, float reach, out float distance)
        {
            distance = float.MaxValue;
            RefreshPartner();
            if (!IsHittable)
            {
                return false;
            }

            Vector3 flatFacing = new Vector3(facing.x, 0f, facing.z);
            bool reached = false;
            foreach (RoomEdgePanels panels in new[] { Panels, partnerRoom != null ? partnerRoom.Edges[partnerEdge]?.Panels : null })
            {
                if (panels == null || !panels.IsFullyShut)
                {
                    continue;
                }

                foreach (BoxCollider box in panels.Colliders)
                {
                    Vector3 closest = box.ClosestPoint(point);
                    Vector3 toward = closest - point;
                    toward.y = 0f;
                    float d = toward.magnitude;
                    if (d > reach || d >= distance)
                    {
                        continue;
                    }

                    if (d > 0.01f && flatFacing.sqrMagnitude > 1e-6f && Vector3.Angle(flatFacing, toward) > CrackRules.KickAngleDegrees)
                    {
                        continue;
                    }

                    distance = d;
                    reached = true;
                }
            }

            return reached;
        }

        /// <summary>
        /// Where a charge sticks to this wall for a body at <paramref name="point"/> facing <paramref name="facing"/>: the nearest point of the wall's
        /// face on the body's side, at <paramref name="height"/> above the floor, with the face's normal pointing toward the body. False when the wall
        /// is not within <paramref name="reach"/> and in front (the same test as a kick's), or cannot be worked just now. <paramref name="owner"/> is the
        /// room whose panel the point lies on: what is stuck to it rides that room.
        /// </summary>
        public bool TryStickPoint(Vector3 point, Vector3 facing, float reach, float height, out Vector3 stick, out Vector3 normal, out Transform owner)
        {
            stick = default;
            normal = default;
            owner = null;
            if (!TryReach(point, facing, reach, out float _))
            {
                return false;
            }

            Vector3 hand = new Vector3(point.x, height, point.z);
            float best = float.MaxValue;
            foreach (RoomEdgePanels panels in new[] { Panels, partnerRoom != null ? partnerRoom.Edges[partnerEdge]?.Panels : null })
            {
                if (panels == null || !panels.IsFullyShut)
                {
                    continue;
                }

                foreach (BoxCollider box in panels.Colliders)
                {
                    Vector3 closest = box.ClosestPoint(hand);
                    Vector3 away = hand - closest;
                    away.y = 0f;
                    float d = away.magnitude;
                    if (d >= best || d < 1e-4f)
                    {
                        continue;
                    }

                    best = d;
                    stick = new Vector3(closest.x, height, closest.z);
                    normal = away / d;
                    Room host = panels.GetComponentInParent<Room>();
                    owner = host != null ? host.transform : panels.transform;
                }
            }

            return owner != null;
        }

        /// <summary>
        /// The one way anything hurts the wall: a blow of <paramref name="momentum"/> kg m/s at <paramref name="at"/>, as loud as
        /// <paramref name="loudness"/> (the same scale as a door's), by <paramref name="source"/> (who the oni hears). A blow under
        /// <see cref="CrackRules.MomentumFloor"/> does nothing; one on a wall that cannot be hit just now is lost.
        /// </summary>
        public void TakeBlow(float momentum, float loudness, Vector3 at, IDoorBody source, bool makesNoise = true)
        {
            if (forwardTo != null)
            {
                forwardTo.TakeBlow(momentum, loudness, at, source, makesNoise);
                return;
            }

            float damage = CrackRules.Damage(momentum);
            if (damage <= 0f || !IsHittable)
            {
                return;
            }

            Damage += damage;
            RoomId across = partnerRoom != null ? RoomMap.ToId(partnerRoom) : Id;
            if (makesNoise)
            {
                // A prop that hit the wall has made its own noise already (PhysicalProp.EmitNoise); a kick or a bash has not.
                map.NoiseLog.Add(Id, across, loudness, at, source);
            }

            GrayboxAudio.Instance?.PlayShoveThud();
            KnockOffSignsAt(at);
            ownDecal.AddHit(at);
            partnerDecal?.AddHit(at);
            wobbleAt = Time.time;
            if (Damage >= CrackRules.WallStrength)
            {
                Break();
            }
            else
            {
                RefreshLook();
            }
        }

        /// <summary>
        /// The wall gives way: both plugs open at once, the edge is a hole from now on, the navigation reads it, and everything nearby
        /// wakes and hears it. Nobody can be caught: the plug goes out of the opening into walls that were there already.
        /// </summary>
        public void Break()
        {
            if (forwardTo != null)
            {
                forwardTo.Break();
                return;
            }

            if (IsBroken)
            {
                return;
            }

            IsBroken = true;
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            RoomDoors doors = map.RoomDoors;
            RoomId id = Id;
            ResolvedEdge edge = layout.Edges(id)[localEdge];
            RoomEdgePanels own = Panels;
            Room across = edge.Across.HasValue ? map.Get(edge.Across.Value) : null;
            RoomEdgePanels theirs = across != null ? across.Edges[edge.AcrossLocalEdge]?.Panels : null;
            Vector3 mid = Midpoint;

            // A crack on the wall across is the same wall, and is gone with it.
            CrackedWall twin = null;
            if (across != null)
            {
                foreach (CrackedWall other in map.Cracks)
                {
                    if (other != null && other != this && other.room == across && other.localEdge == edge.AcrossLocalEdge)
                    {
                        twin = other;
                    }
                }

                doors.SetCracked(edge.Across.Value, edge.AcrossLocalEdge, false);
            }

            doors.SetCracked(id, localEdge, false);
            doors[id, localEdge] = EdgeDoorKind.Hole;
            layout.Refresh();
            RoomEdgeApplier.Refresh(map, false);
            DropSigns();
            // The panels break into pieces where they stand, then slide out of the opening (D-082, 2026-11-09); each falls into its own room.
            Rubble.Spawn(own, map, SeededRandom.Derive(seed, 0xB0B000UL));
            if (theirs != null)
            {
                Rubble.Spawn(theirs, map, SeededRandom.Derive(seed, 0xB0B001UL));
            }

            RubbleDust.Burst(mid, Normal, own.Width, own.Height);
            own.Shatter();
            theirs?.Shatter();
            Physics.SyncTransforms();

            map.RebuildAfterMove();
            GrayboxGame game = GrayboxGame.Instance;
            if (game != null)
            {
                game.Stats.NoteBreach();
                foreach (OniController oni in game.Onis)
                {
                    if (oni != null)
                    {
                        oni.ForgetRoute();
                    }
                }

                foreach (PlayerRig rig in game.Players)
                {
                    if (rig != null && rig.IsInPlay && rig.Controller != null)
                    {
                        float distance = Vector3.Distance(rig.transform.position, mid);
                        if (distance < 8f)
                        {
                            rig.Controller.Jolt(Mathf.Lerp(0.5f, 0.12f, distance / 8f), 0.4f);
                        }
                    }
                }
            }

            // Whatever leaned on the wall, or sits where the plug stood, is woken to fall or roll.
            foreach (Collider each in Physics.OverlapSphere(mid, 6f))
            {
                if (each.attachedRigidbody != null && !each.attachedRigidbody.isKinematic)
                {
                    each.attachedRigidbody.WakeUp();
                }
            }

            map.NoiseLog.Add(id, across != null ? RoomMap.ToId(across) : id, 1f, mid, null);
            GrayboxAudio.Instance?.PlayWallBreak();
            Forget(twin);
            Forget(this);
        }

        private void Forget(CrackedWall crack)
        {
            if (crack == null)
            {
                return;
            }

            map.Cracks.Remove(crack);
            crack.ownDecal?.Destroy();
            crack.partnerDecal?.Destroy();
            Destroy(crack.gameObject);
        }

        private void OnDestroy()
        {
            foreach (SignSag sign in signs)
            {
                sign.Restore();
            }

            ownDecal?.Destroy();
            partnerDecal?.Destroy();
        }

        /// <summary>
        /// The room's sector sign is a metal plate bolted to the plug (the user's point, 2026-11-08: a sign that stays on a cracked wall, and
        /// falls when it breaks, must look it). A look only, never a rule: the squeeze shears the plate's lower bolts, so from the moment the rooms
        /// dock it hangs from one upper corner, more as the wall takes damage (<see cref="SagDegrees"/>); every blow sets it swinging
        /// (<see cref="WobbleDegrees"/>, dying out over <see cref="WobbleSeconds"/>); when the wall breaks it comes off as a loose plate
        /// (<see cref="SignMass"/>) and falls into the room it faced. Set values, not measurements.
        /// </summary>
        private const float SagMinDegrees = 4f;
        private const float SagDegrees = 14f;
        private const float WobbleDegrees = 3f;
        private const float WobbleSeconds = 0.6f;
        private const float WobbleHertz = 3f;
        private const float SignMass = 3f;
        private const float SignThickness = 0.01f;

        /// <summary>How far past a sign's edge a blow still tears it off (metres): about the crushed core of a crater, a set value.</summary>
        private const float SignHitMargin = 0.25f;

        private sealed class SignSag
        {
            public Transform Plate;
            public Transform Frame;
            public RoomEdgePanels Panels;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Side;

            public void Restore()
            {
                if (Plate != null)
                {
                    Plate.localPosition = Position;
                    Plate.localRotation = Rotation;
                }
            }
        }

        private void TakeSigns(RoomEdgePanels panels)
        {
            if (panels == null)
            {
                return;
            }

            SeededRandom random = new SeededRandom(seed ^ (ulong)panels.GetInstanceID());
            foreach (Renderer each in panels.GetComponentsInChildren<Renderer>(true))
            {
                // The sign's own plate body (Decal_Plate) moves with the sign; only the sign itself hangs.
                if (!each.name.StartsWith("Decal_") || each.name == "Decal_Plate" || signs.Exists(x => x.Plate == each.transform))
                {
                    continue;
                }

                // The sign hangs under the panel, which is a cube scaled to the wall's size: turned under that scale it was sheared (a 60 degree
                // corner, AHangingSignStaysASquarePlate). It goes to the plug's own frame, which has no scale; the panel slides only while the
                // sign is hidden (RoomEdgePanels.Apply), and it is shut again where it was. Taken while the panels are open (a room that comes
                // to stand across a crack after a move), it goes where its half will be when shut: left where it was, it lay on the face of the
                // wall the half had slid into and flickered there (the user's recording, 2026-11-09).
                Vector3 shut = panels.ShutPlaceLocal(each.transform);
                each.transform.SetParent(panels.transform, true);
                each.transform.localPosition = shut;
                SignSag sag = new SignSag
                {
                    Plate = each.transform,
                    Frame = each.transform.parent,
                    Panels = panels,
                    Position = each.transform.localPosition,
                    Rotation = each.transform.localRotation,
                    Side = random.NextInt(2) == 0 ? -1f : 1f,
                };
                // The plate's edge is 2.5 cm from the wall beside it: hung from the corner on that side, it meets the wall after about a degree
                // and looks bolted on straight (the user, 2026-11-09, "歪 1.4 度看不出有被擠壞"). It hangs from the corner it can swing furthest from;
                // the seed only picks when both swing as far.
                float kept = sag.Side;
                float reach = SwingRoom(sag);
                sag.Side = -kept;
                if (SwingRoom(sag) <= reach + 0.01f)
                {
                    sag.Side = kept;
                }

                signs.Add(sag);
            }
        }

        /// <summary>Hangs each sign from its remaining upper bolt, by the damage and the last blow's swing (shut and docked only).</summary>
        private void HangSigns(bool shown)
        {
            float since = Time.time - wobbleAt;
            float wobble = since < WobbleSeconds ? WobbleDegrees * (1f - since / WobbleSeconds) * Mathf.Sin(since * WobbleHertz * 2f * Mathf.PI) : 0f;
            foreach (SignSag sign in signs)
            {
                if (sign.Plate == null || sign.Frame == null)
                {
                    continue;
                }

                if (!shown)
                {
                    sign.Restore();
                    continue;
                }

                Vector3 centre = sign.Frame.TransformPoint(sign.Position);
                Quaternion rest = sign.Frame.rotation * sign.Rotation;
                Vector3 size = sign.Plate.lossyScale;
                // The bolt that holds: the upper corner on the sign's own side; the plate turns about the wall's normal through it.
                Vector3 bolt = centre + rest * new Vector3(sign.Side * size.x * 0.45f, size.y * 0.45f, 0f);
                float wanted = Mathf.Lerp(SagMinDegrees, SagDegrees, Damage01) + wobble;
                float angle = sign.Side * StopAtTheWallBeside(sign, centre, rest, size, bolt, wanted);
                Quaternion turn = Quaternion.AngleAxis(angle, rest * Vector3.forward);
                sign.Plate.position = bolt + turn * (centre - bolt);
                sign.Plate.rotation = turn * rest;
            }
        }

        /// <summary>How far the plate can turn from its upper corner on <see cref="SignSag.Side"/> before it meets the wall beside (degrees, up to the full sag).</summary>
        private static float SwingRoom(SignSag sign)
        {
            Vector3 centre = sign.Frame.TransformPoint(sign.Position);
            Quaternion rest = sign.Frame.rotation * sign.Rotation;
            Vector3 size = sign.Plate.lossyScale;
            Vector3 bolt = centre + rest * new Vector3(sign.Side * size.x * 0.45f, size.y * 0.45f, 0f);
            return StopAtTheWallBeside(sign, centre, rest, size, bolt, SagDegrees + WobbleDegrees);
        }

        /// <summary>
        /// How far the plate turns (degrees, at most <paramref name="wanted"/>): the plug is 1 cm thinner than the walls beside it, so their
        /// faces stand 5 mm proud of it, as far out as the plate hangs; a corner that swings to the plug's end meets that wall's end and the plate
        /// stops there (it used to swing on into the wall and was cut off along its end, the user's recording, 2026-11-09).
        /// </summary>
        private static float StopAtTheWallBeside(SignSag sign, Vector3 centre, Quaternion rest, Vector3 size, Vector3 bolt, float wanted)
        {
            RoomEdgePanels panels = sign.Panels;
            if (panels == null || wanted <= 0f)
            {
                return Mathf.Max(0f, wanted);
            }

            Vector3 along = Vector3.Cross(Vector3.up, panels.OutwardLocal).normalized;
            float half = panels.Width * 0.5f;
            float Widest(float degrees)
            {
                Quaternion turn = Quaternion.AngleAxis(sign.Side * degrees, rest * Vector3.forward);
                float widest = 0f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = centre + rest * new Vector3((i == 0 || i == 3 ? -0.5f : 0.5f) * size.x, (i < 2 ? -0.5f : 0.5f) * size.y, 0f);
                    Vector3 local = panels.transform.InverseTransformPoint(bolt + turn * (corner - bolt));
                    widest = Mathf.Max(widest, Mathf.Abs(Vector3.Dot(local - panels.ClosedMidLocal, along)));
                }

                return widest;
            }

            if (Widest(wanted) <= half)
            {
                return wanted;
            }

            // The corner moves out steadily over these few degrees: halve toward the angle at which it is at the wall's end.
            float lo = 0f, hi = wanted;
            for (int i = 0; i < 16; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Widest(mid) <= half) lo = mid;
                else hi = mid;
            }

            return lo;
        }

        /// <summary>The wall is down: every sign shown on it comes off as a loose plate into the room it faced.</summary>
        private void DropSigns()
        {
            foreach (SignSag sign in signs)
            {
                DropSign(sign);
            }
        }

        /// <summary>
        /// A blow that lands on a sign lands on the plate, not on the concrete behind it: the plate is torn off by it (and the wall still takes
        /// the blow through it, so the crater is there once the plate is gone; the user's point, 2026-11-08: a crater under a sign still hanging
        /// cannot be). The blow is on the sign when it is on the sign's side of the wall and within its plate, as the plate hangs now.
        /// </summary>
        private void KnockOffSignsAt(Vector3 at)
        {
            foreach (SignSag sign in signs)
            {
                if (sign.Plate == null || !sign.Plate.GetComponent<Renderer>().enabled)
                {
                    continue;
                }

                // On the sign's half of the wall (a blow's point may be anywhere in the wall's depth: a kick names a point inside it), then within
                // the plate as it hangs (the quad is 1 x 1 in its own units).
                Vector3 inPanels = sign.Panels.transform.InverseTransformPoint(at);
                bool onItsSide = Vector3.Dot(inPanels - sign.Panels.ClosedMidLocal, -sign.Panels.OutwardLocal) >= 0f;
                // A blow just off the plate's edge breaks out the concrete under that edge too (the crushed core of a crater, about
                // SignHitMargin across), so it tears the plate as well; a crater's outer cracks may run on under a plate that stays.
                Vector3 local = sign.Plate.InverseTransformPoint(at);
                float marginX = SignHitMargin / Mathf.Max(0.01f, sign.Plate.lossyScale.x);
                float marginY = SignHitMargin / Mathf.Max(0.01f, sign.Plate.lossyScale.y);
                if (onItsSide && Mathf.Abs(local.x) <= 0.5f + marginX && Mathf.Abs(local.y) <= 0.5f + marginY)
                {
                    DropSign(sign);
                }
            }
        }

        private void DropSign(SignSag sign)
        {
            if (sign.Plate == null)
            {
                return;
            }

            Renderer shown = sign.Plate.GetComponent<Renderer>();
            if (shown == null || !shown.enabled)
            {
                return;
            }

            Vector3 size = sign.Plate.lossyScale;
            GameObject plate = new GameObject("FallenSign");
            plate.transform.SetPositionAndRotation(sign.Plate.position, sign.Plate.rotation);
            plate.layer = GrayboxLayers.TallWall;
            GameObject face = new GameObject("Face");
            face.transform.SetParent(plate.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -SignThickness * 0.5f - 0.001f);
            face.transform.localScale = new Vector3(size.x, size.y, 1f);
            face.AddComponent<MeshFilter>().sharedMesh = sign.Plate.GetComponent<MeshFilter>().sharedMesh;
            MeshRenderer faceRenderer = face.AddComponent<MeshRenderer>();
            faceRenderer.sharedMaterial = shown.sharedMaterial;
            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Plate";
            Object.Destroy(back.GetComponent<Collider>());
            back.transform.SetParent(plate.transform, false);
            back.transform.localScale = new Vector3(size.x, size.y, SignThickness);
            back.GetComponent<Renderer>().sharedMaterial = shown.sharedMaterial;
            BoxCollider box = plate.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x, size.y, SignThickness);
            Rigidbody body = plate.AddComponent<Rigidbody>();
            body.mass = SignMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // Off the face into the room it faced (the face looks along the plate's -forward), turning about the bolt it hung from last.
            body.linearVelocity = sign.Plate.rotation * Vector3.back * 0.6f;
            body.angularVelocity = sign.Plate.rotation * new Vector3(1.5f, 0f, -sign.Side * 2f);
            plate.AddComponent<FallenSign>();
            FallenSigns.Add(plate);
            foreach (Renderer part in sign.Plate.GetComponentsInChildren<Renderer>())
            {
                part.enabled = false;
            }
        }

        /// <summary>Takes every fallen sign away (a floor put back or rebuilt).</summary>
        public static void ClearFallenSigns()
        {
            foreach (GameObject plate in FallenSigns)
            {
                if (plate != null)
                {
                    Destroy(plate);
                }
            }

            FallenSigns.Clear();
        }

        /// <summary>A fallen sign: clangs once when it lands hard, and is gone if it falls into the abyss.</summary>
        private sealed class FallenSign : MonoBehaviour
        {
            private bool landed;

            private void OnCollisionEnter(Collision collision)
            {
                if (!landed && collision.relativeVelocity.magnitude > 1f)
                {
                    landed = true;
                    GrayboxAudio.Instance?.PlayCanClatter();
                }
            }

            private void FixedUpdate()
            {
                if (transform.position.y < AbyssRules.FallY)
                {
                    Destroy(gameObject);
                }
            }
        }

        /// <summary>
        /// The crack as it is drawn on one face of a plug, from the pictures under <c>Resources/Cracks</c> (the user's, 2026-11-08), multiplied
        /// onto the wall a hair off its face (shown only while the plug is shut, so never on the sliding panels' wall faces). The squeeze, long
        /// stress cracks with no centre, covers the whole face from the moment the rooms dock, turned and mirrored by the wall's seed; a blow
        /// leaves an impact crater where it landed on this face (blows within <see cref="MergeDistance"/> share one), and every crater deepens
        /// with the wall's damage: light, then mid, then deep. A crater is only ever drawn where something hit (the user's point: an impact
        /// picture needs an impact).
        /// </summary>
        private sealed class CrackDecal
        {
            private const float CraterSize = 1.1f;
            private const float MergeDistance = 0.4f;
            private const int MaxCraters = 6;
            // Between the plug's face and the sector sign, which hangs WallVisualApplier.DecalSurfaceOffset (5 mm) off it: the cracks are in the
            // concrete, behind the metal plate (drawn in front of it, they ran across the plate as if it were paint; the user's screenshot, 2026-11-08).
            private const float SqueezeLift = 0.002f;
            private const float CraterLift = 0.003f;
            private static readonly string[] SqueezeNames = { "crack_squeeze" };
            private static readonly string[] CraterNames = { "crack_impact_light", "crack_impact_mid", "crack_impact_deep" };
            private static Material[] squeezeMaterials;
            private static Material[] craterMaterials;
            private readonly GameObject host;
            private readonly RoomEdgePanels panels;
            private readonly List<Vector2> craters = new List<Vector2>();
            private readonly List<MeshRenderer> craterRenderers = new List<MeshRenderer>();
            private readonly MeshRenderer squeeze;
            private bool shown = true;
            private float damage01;

            public bool IsShown => shown;

            public CrackDecal(RoomEdgePanels panels, ulong seed, string name)
            {
                this.panels = panels;
                LoadMaterials();
                host = new GameObject(name);
                host.transform.SetParent(panels.transform, false);
                host.layer = GrayboxLayers.TallWall;
                SeededRandom random = new SeededRandom(seed);
                Material picture = squeezeMaterials[random.NextInt(squeezeMaterials.Length)];
                bool mirror = random.NextInt(2) == 0;
                bool upsideDown = random.NextInt(2) == 0;
                squeeze = Quad("Squeeze", picture, new Vector2(0f, panels.Height * 0.5f), new Vector2(panels.Width, panels.Height), mirror, upsideDown, SqueezeLift);
            }

            private static void LoadMaterials()
            {
                if (squeezeMaterials != null)
                {
                    return;
                }

                Shader shader = Shader.Find("HideNSeek/WallCrackMultiply");
                squeezeMaterials = new Material[SqueezeNames.Length];
                for (int i = 0; i < SqueezeNames.Length; i++)
                {
                    squeezeMaterials[i] = MaterialFor(shader, SqueezeNames[i]);
                }

                craterMaterials = new Material[CraterNames.Length];
                for (int i = 0; i < CraterNames.Length; i++)
                {
                    craterMaterials[i] = MaterialFor(shader, CraterNames[i]);
                }
            }

            private static Material MaterialFor(Shader shader, string picture)
            {
                Texture2D texture = Resources.Load<Texture2D>("Cracks/" + picture);
                if (texture != null)
                {
                    texture.wrapMode = TextureWrapMode.Clamp;
                }

                return new Material(shader) { name = "WallCrack_" + picture, mainTexture = texture, renderQueue = 3000 };
            }

            /// <summary>A quad on this face: <paramref name="centre"/> x across the plug, y up from the floor; <paramref name="lift"/> metres off the face.</summary>
            private MeshRenderer Quad(string name, Material material, Vector2 centre, Vector2 size, bool mirror, bool upsideDown, float lift)
            {
                GameObject quad = new GameObject(name);
                quad.transform.SetParent(host.transform, false);
                quad.layer = GrayboxLayers.TallWall;
                Vector3 outward = panels.OutwardLocal;
                Vector3 along = Vector3.Cross(Vector3.up, outward).normalized;
                Vector3 origin = panels.ClosedMidLocal - Vector3.up * (panels.Height * 0.5f) - outward * (panels.Thickness * 0.5f + lift);
                Vector3 c = origin + along * centre.x + Vector3.up * centre.y;
                Vector3 h = along * (size.x * 0.5f);
                Vector3 v = Vector3.up * (size.y * 0.5f);
                float u0 = mirror ? 1f : 0f, u1 = mirror ? 0f : 1f, v0 = upsideDown ? 1f : 0f, v1 = upsideDown ? 0f : 1f;
                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(new List<Vector3> { c - h - v, c + h - v, c + h + v, c - h + v });
                mesh.SetUVs(0, new List<Vector2> { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) });
                // Facing the room: the face looks along -outward.
                bool flip = Vector3.Dot(Vector3.Cross(h, v), -outward) < 0f;
                mesh.SetTriangles(flip ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }, 0);
                mesh.RecalculateBounds();
                quad.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = quad.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = shown;
                return renderer;
            }

            /// <summary>A blow landed at <paramref name="world"/>: a crater on this face if it is on this face's side, else nothing.</summary>
            public void AddHit(Vector3 world)
            {
                Vector3 local = panels.transform.InverseTransformPoint(world);
                Vector3 outward = panels.OutwardLocal;
                if (Vector3.Dot(local - panels.ClosedMidLocal, -outward) < 0f)
                {
                    return;
                }

                Vector3 along = Vector3.Cross(Vector3.up, outward).normalized;
                float floor = panels.ClosedMidLocal.y - panels.Height * 0.5f;
                float half = CraterSize * 0.5f;
                Vector2 at = new Vector2(Mathf.Clamp(Vector3.Dot(local - panels.ClosedMidLocal, along), -panels.Width * 0.5f + half, panels.Width * 0.5f - half),
                    Mathf.Clamp(local.y - floor, half, panels.Height - half));
                foreach (Vector2 crater in craters)
                {
                    if (Vector2.Distance(crater, at) < MergeDistance)
                    {
                        return;
                    }
                }

                if (craters.Count >= MaxCraters)
                {
                    return;
                }

                craters.Add(at);
                // Seeded by the place, so the same blow looks the same.
                int hash = Mathf.RoundToInt(at.x * 97f + at.y * 131f);
                craterRenderers.Add(Quad("Crater", craterMaterials[Stage()], at, new Vector2(CraterSize, CraterSize), (hash & 1) == 0, (hash & 2) == 0, CraterLift));
            }

            private int Stage() => damage01 < 1f / 3f ? 0 : damage01 < 2f / 3f ? 1 : 2;

            public void SetShown(bool value)
            {
                if (value != shown)
                {
                    shown = value;
                    squeeze.enabled = value;
                    foreach (MeshRenderer crater in craterRenderers)
                    {
                        crater.enabled = value;
                    }
                }
            }

            /// <summary>The wall's damage, 0 to 1: every crater on this face shows the stage it has reached.</summary>
            public void Rebuild(float damage)
            {
                damage01 = damage;
                Material stage = craterMaterials[Stage()];
                foreach (MeshRenderer crater in craterRenderers)
                {
                    crater.sharedMaterial = stage;
                }
            }

            public void Destroy()
            {
                if (host == null)
                {
                    return;
                }

                foreach (MeshFilter filter in host.GetComponentsInChildren<MeshFilter>())
                {
                    Object.Destroy(filter.sharedMesh);
                }

                Object.Destroy(host);
            }
        }
    }
}
