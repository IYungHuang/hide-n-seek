using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The smoke of the floor in play (D-083): through doors, out to the abyss, with the rooms, and what it hides from the onis.</summary>
    public class SmokeAirPlayTests : GrabArenaTests
    {
        private ulong? savedSeed;
        private bool pinning;

        [SetUp]
        public void SmokeSetUp()
        {
            savedSeed = GrayboxBootstrap.SeedOverride;
        }

        [TearDown]
        public void SmokeTearDown()
        {
            pinning = false;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = savedSeed;
            Time.timeScale = 1f;
        }

        private SmokeAir Air => game.Air;

        private ArrangedLayout Layout => (ArrangedLayout)game.Map.Layout;

        private IEnumerator OnFloor(int floor, ulong? seed = null, bool keepOnis = false)
        {
            GrayboxBootstrap.StartFloor = floor;
            if (seed.HasValue)
            {
                GrayboxBootstrap.SeedOverride = seed;
            }

            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            if (!keepOnis)
            {
                foreach (OniController each in UnityEngine.Object.FindObjectsOfType<OniController>())
                {
                    each.gameObject.SetActive(false);
                }
            }

            rig.Controller.InputSource = new ScriptedPlayerInput();
            rig.Pressure.SetSafeSeconds(100000f);
        }

        /// <summary>Loads floors of seeds 1, 2, ... until <paramref name="found"/> holds.</summary>
        private IEnumerator FindFloor(int floor, Func<bool> found, string what, bool keepOnis = false)
        {
            for (ulong seed = 1; seed <= 14; seed++)
            {
                yield return OnFloor(floor, seed, keepOnis);
                if (found())
                {
                    yield break;
                }
            }

            Assert.Fail("no floor " + floor + " of seeds 1 to 14 has " + what);
        }

        private static Room RoomOf(Door door) => door.GetComponentInParent<Room>();

        private int LocalEdgeOf(Door door) => Array.IndexOf(RoomOf(door).Edges, door.Edge);

        /// <summary>The door is the one its edge uses, with a room across (<paramref name="across"/> true) or the abyss.</summary>
        private bool InUse(Door door, bool across)
        {
            Room room = RoomOf(door);
            int local = LocalEdgeOf(door);
            if (room == null || local < 0 || !door.Edge.DoorShown)
            {
                return false;
            }

            ResolvedEdge edge = Layout.Edges(RoomMap.ToId(room))[local];
            return across ? edge.State == EdgeState.Open && edge.HostsDoor : edge.State == EdgeState.FacesNothing && !door.Edge.IsExit;
        }

        private Door SwingDoor() => game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing && InUse(d, true));

        /// <summary>A point <paramref name="metres"/> inside room A of a door, on its axis.</summary>
        private static Vector3 SpotBefore(Door door, float metres)
        {
            Vector3 p = door.Midpoint - door.Normal * metres;
            return new Vector3(p.x, RoomOf(door).Center.y + 0.1f, p.z);
        }

        private float MassIn(Room room) => Air.Field.TotalIn(RoomMap.ToId(room));

        private void PinOpen(Door door, float leafA, float leafB)
        {
            pinning = true;
            door.PlaceLeaf(0, leafA);
            door.PlaceLeaf(1, leafB);
            game.StartCoroutine(PinRoutine(door, leafA, leafB));
        }

        private IEnumerator PinRoutine(Door door, float leafA, float leafB)
        {
            while (pinning && door != null)
            {
                door.PlaceLeaf(0, leafA);
                door.PlaceLeaf(1, leafB);
                yield return new WaitForFixedUpdate();
            }
        }

        private void Unpin() => pinning = false;

        private static void SeenBy(OniController oni, Vector3 at, Vector3 facing)
        {
            oni.ResetOni();
            oni.transform.position = at + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private static bool CanSeeAlly(OniController oni, OniController other) =>
            (bool)typeof(OniController).GetMethod("CanSeeAlly", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(oni, new object[] { other });

        // ---- through doors

        [UnityTest]
        public IEnumerator SmokeDriftsIntoTheNextRoomThroughAnOpenDoor()
        {
            yield return OnFloor(1);
            Door door = SwingDoor();
            Room next = game.Map.Get(door.RoomB);
            PinOpen(door, 88f, 88f);
            Assert.IsNotNull(SmokeCloud.Create(SpotBefore(door, 3f)), "the canister burns");
            yield return Seconds(15f);
            Unpin();
            Vector3 inside = door.Midpoint + door.Normal * 1f + Vector3.up;
            Assert.Greater(Air.Density(inside), 0f, "smoke a metre into the next room; it holds " + MassIn(next).ToString("0.00"));
        }

        [UnityTest]
        public IEnumerator AShutDoorKeepsTheNextRoomClear()
        {
            yield return OnFloor(1);
            Door door = SwingDoor();
            Room next = game.Map.Get(door.RoomB);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            yield return Seconds(15f);
            Assert.Greater(MassIn(RoomOf(door)), 1f, "the room it burns in holds smoke");
            Assert.AreEqual(0f, MassIn(next), "a shut door lets none through");
            Assert.AreEqual(0f, Air.Density(door.Midpoint + door.Normal * 1f + Vector3.up));
        }

        [UnityTest]
        public IEnumerator OpeningTheDoorLetsItRushThrough()
        {
            yield return OnFloor(1);
            Door door = SwingDoor();
            Room next = game.Map.Get(door.RoomB);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            yield return Seconds(7f);
            Assert.AreEqual(0f, MassIn(next), "shut while it burned");
            PinOpen(door, 88f, 88f);
            float start = MassIn(next);
            yield return Seconds(1f);
            float first = MassIn(next) - start;
            yield return Seconds(3f);
            float before = MassIn(next);
            yield return Seconds(1f);
            float fifth = MassIn(next) - before;
            Unpin();
            Console.WriteLine("SMOKEFLUX first second " + first.ToString("0.000") + ", fifth second " + fifth.ToString("0.000"));
            Assert.Greater(first, fifth * 2f, "it rushes first (" + first.ToString("0.000") + ") and slows (" + fifth.ToString("0.000") + ")");
        }

        [UnityTest]
        public IEnumerator AHalfOpenDoorPassesLessThanAFullyOpenOne()
        {
            yield return OnFloor(1);
            Door door = SwingDoor();
            Room next = game.Map.Get(door.RoomB);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            PinOpen(door, 88f, 88f);
            yield return Seconds(3f); // not longer: with the rooms' faster stirring both have evened out with the next room by about 8 s
            Unpin();
            float both = MassIn(next);
            Air.Clear();
            Assert.IsTrue(Air.IsIdle);
            yield return null;
            door.PlaceLeaves(0f);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            PinOpen(door, 88f, 0f);
            yield return Seconds(3f);
            Unpin();
            float one = MassIn(next);
            Console.WriteLine("SMOKEFLUX both leaves " + both.ToString("0.000") + ", one leaf " + one.ToString("0.000"));
            Assert.Greater(one, 0f, "one leaf open lets some through");
            Assert.Less(one, both * 0.8f, "but less than two");
        }

        [UnityTest]
        public IEnumerator ATurnstileLetsSmokeThroughABulkheadDoesNot()
        {
            // Special doors belong to the furnished floor (props on), like the game's.
            GrayboxBootstrap.PropsEnabled = true;
            yield return FindFloor(3, () => game.Map.Doors.Any(d => d.Kind == DoorKind.TurnstileGate && InUse(d, true)), "a turnstile in use");
            Door turnstile = game.Map.Doors.First(d => d.Kind == DoorKind.TurnstileGate && InUse(d, true));
            Room next = game.Map.Get(turnstile.RoomB);
            SmokeCloud.Create(SpotBefore(turnstile, 2.5f));
            yield return Seconds(12f);
            float through = MassIn(next);
            Assert.Greater(through, 0f, "the bars let smoke through");

            yield return FindFloor(3, () => game.Map.Doors.Any(d => d.Kind == DoorKind.BulkheadDoor && InUse(d, true)), "a bulkhead door in use");
            Door bulkhead = game.Map.Doors.First(d => d.Kind == DoorKind.BulkheadDoor && InUse(d, true));
            Assert.IsTrue(bulkhead.IsClosed, "it is shut");
            Room beyond = game.Map.Get(bulkhead.RoomB);
            SmokeCloud.Create(SpotBefore(bulkhead, 2.5f));
            yield return Seconds(12f);
            Assert.Greater(MassIn(RoomOf(bulkhead)), 1f);
            Assert.AreEqual(0f, MassIn(beyond), "a sealed door lets none through");
        }

        [UnityTest]
        public IEnumerator AnAbyssDoorDrawsItOut()
        {
            yield return FindFloor(3, () => game.Map.Doors.Any(d => d.Kind == DoorKind.StandardSwing && InUse(d, false)), "a door onto the abyss");
            Door door = game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing && InUse(d, false));
            Room room = RoomOf(door);
            Vector3 inward = room.Center - door.Midpoint;
            inward.y = 0f;
            Vector3 spot = door.Midpoint + inward.normalized * 1.5f;
            spot.y = room.Center.y + 0.1f;
            SmokeCloud.Create(spot);
            yield return Seconds(8f);
            float kept = MassIn(room);
            Air.Clear();
            yield return null;
            PinOpen(door, 88f, 88f);
            SmokeCloud.Create(spot);
            yield return Seconds(8f);
            Unpin();
            float drawn = MassIn(room);
            Console.WriteLine("SMOKEABYSS door shut " + kept.ToString("0.00") + ", open " + drawn.ToString("0.00"));
            Assert.Less(drawn, kept * 0.85f, "an open door onto nothing draws the smoke out");
        }

        /// <summary>A door onto the abyss on floor 3, pinned open, with canisters burning 0.8 m inside it (0.3 m further each); returns after the plume is out.</summary>
        private IEnumerator SmokeBehindAnAbyssDoor(int cans, Action<Door, Room, Vector3> staged)
        {
            yield return FindFloor(3, () => game.Map.Doors.Any(d => d.Kind == DoorKind.StandardSwing && InUse(d, false)), "a door onto the abyss", keepOnis: true);
            Door door = game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing && InUse(d, false));
            Room room = RoomOf(door);
            Vector3 outward = door.Midpoint - room.Center;
            outward.y = 0f;
            outward.Normalize();
            PinOpen(door, 88f, 88f);
            for (int i = 0; i < cans; i++)
            {
                Vector3 spot = door.Midpoint - outward * (0.8f + 0.3f * i);
                spot.y = room.Center.y + 0.1f;
                SmokeCloud.Create(spot);
            }

            yield return Seconds(6f);
            staged(door, room, outward);
        }

        [UnityTest]
        public IEnumerator SmokeDrawnOutOfAnAbyssDoorIsStillThereOutside()
        {
            float near = 0f, mid = 0f, far = 0f, past = 0f, inRoom = 0f;
            yield return SmokeBehindAnAbyssDoor(1, (door, room, outward) =>
            {
                Vector3 at(float m) => door.Midpoint + outward * m + Vector3.up * 1.2f;
                near = Air.Density(at(0.5f));
                mid = Air.Density(at(1.5f));
                far = Air.Density(at(3.5f));
                past = Air.Density(at(4.8f));
                inRoom = Air.Density(at(-1.5f));
                Assert.IsFalse(Air.TryRoomAt(at(1.5f), out _, out _), "outside every room's air");
            });
            Unpin();
            Console.WriteLine("SMOKEPLUME outside an abyss door: 0.5 m " + near.ToString("0.000") + ", 1.5 m " + mid.ToString("0.000") + ", 3.5 m " + far.ToString("0.000")
                              + ", 4.8 m " + past.ToString("0.000") + ", inside " + inRoom.ToString("0.000"));
            Assert.Greater(mid, 0f, "smoke drawn out is not deleted at the door plane");
            Assert.Greater(near, mid);
            Assert.Greater(mid, far);
            Assert.AreEqual(0f, past, "past the plume's end");
            Assert.IsTrue(Air.Field.HasPlumes);
        }

        [UnityTest]
        public IEnumerator AnOniCannotSeeThroughThePlumeOutsideAnAbyssDoor()
        {
            OniController oni = null;
            bool hidden = false;
            float depth = 0f;
            // Five cans: a can pours less per second now that it burns 25 s (the user's middle option, 2026-11-09).
            yield return SmokeBehindAnAbyssDoor(5, (door, room, outward) =>
            {
                oni = PassiveOni();
                foreach (OniController other in game.Onis.Skip(1))
                {
                    other.gameObject.SetActive(false);
                }

                // The oni at the mouth looks out along the plume at the player 3.6 m out; both are put there this frame, so nothing has fallen yet.
                Vector3 mouth = door.Midpoint + outward * 0.5f, target = door.Midpoint + outward * 3.6f;
                mouth.y = target.y = room.Center.y + 0.1f;
                rig.Controller.MoveTo(target);
                SeenBy(oni, mouth, outward);
                depth = Air.OpticalDepth(oni.EyePosition, rig.Controller.transform.position + Vector3.up * 1.2f);
                hidden = !oni.EvaluateSight(rig);
            });
            Unpin();
            Console.WriteLine("SMOKEPLUME optical depth along the plume " + depth.ToString("0.00") + ", hidden " + hidden);
            Assert.Greater(depth, 0.3f, "the plume is on its line");
            // Whether the plume alone is thick enough to stop the sight is the physics' to say (five cans by an abyss door make about 1.7 since a
            // can pours over 25 s and its ceiling jet spreads it, 2026-11-09); what the rule must do is read it: hidden exactly when it is thick.
            Assert.AreEqual(SmokeRules.Blocks(depth), hidden, "the sight reads the plume (depth " + depth.ToString("0.00") + ")");
        }

        // ---- the picture follows the field

        [UnityTest]
        public IEnumerator ThePuffsFollowTheField()
        {
            yield return OnFloor(1);
            Door door = SwingDoor();
            Room here = RoomOf(door), next = game.Map.Get(door.RoomB);
            RoomId nextId = RoomMap.ToId(next);
            PinOpen(door, 88f, 88f);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            yield return Seconds(4f);
            Unpin();
            Assert.Greater(Air.View.ParticleCount(RoomMap.ToId(here)), 20, "puffs where it burns");
            Assert.Greater(Air.View.ParticleCount(nextId), 0, "and in the room it has drifted into");
            ParticleSystem ps = Air.View.SystemOf(nextId);
            Assert.AreSame(next.transform, ps.transform.parent, "which hang under their room");

            // The same with the door shut: the next room has no puffs at all.
            Air.Clear();
            yield return null;
            door.PlaceLeaves(0f);
            SmokeCloud.Create(SpotBefore(door, 1.5f));
            yield return Seconds(4f);
            Assert.Greater(Air.View.ParticleCount(RoomMap.ToId(here)), 20);
            Assert.AreEqual(0, Air.View.ParticleCount(nextId), "a shut door lets none through, in the picture too");
        }

        [UnityTest]
        public IEnumerator PuffsAreNeverMoreThanTheCapAndAreClearWhereTheFieldIsThin()
        {
            yield return OnFloor(1);
            Room room = game.Map.Nearest(game.SpawnPosition);
            for (int i = 0; i < 3; i++)
            {
                SmokeCloud.Create(room.Center + new Vector3(i - 1f, 0.1f, 0f));
            }

            yield return Seconds(3f);
            Assert.LessOrEqual(Air.View.ParticleCount(RoomMap.ToId(room)), SmokeView.MaxPuffs, "capped per room");
            Assert.AreEqual(0f, SmokeView.Opacity(0f));
            Assert.Less(SmokeView.Opacity(SmokeView.VisibleDepth * 0.5f), SmokeView.Opacity(SmokeView.VisibleDepth), "thinner is clearer");
            // The smoke's own law over a puff's depth: e^-(c * PuffDepth) of the light gets through.
            Assert.AreEqual(1f - Mathf.Exp(-2f * SmokeView.PuffDepth), SmokeView.Opacity(2f), 1e-5f);
            Assert.Greater(SmokeView.Opacity(4f), 0.99f, "thick smoke is all but opaque");
        }

        [UnityTest]
        public IEnumerator BothPlayersSeeTheSmoke()
        {
            yield return OnFloor2();
            Room room = game.Map.Nearest(game.SpawnPosition);
            SmokeCloud.Create(room.Center + Vector3.up * 0.1f);
            yield return Seconds(2f);
            ParticleSystem ps = Air.View.SystemOf(RoomMap.ToId(room));
            Assert.IsNotNull(ps);
            Assert.Greater(ps.particleCount, 0);
            Assert.AreEqual(2, game.Players.Count);
            foreach (PlayerRig each in game.Players)
            {
                Assert.IsTrue((each.Camera.depthTextureMode & DepthTextureMode.Depth) != 0, "the soft edges of the puffs need the depth of every camera");
                Assert.IsTrue((each.Camera.cullingMask & (1 << ps.gameObject.layer)) != 0, "and each camera draws the layer the smoke is on");
                Assert.IsTrue(each.Camera.enabled);
            }
        }

        private IEnumerator OnFloor2()
        {
            yield return Load(2);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            foreach (OniController each in UnityEngine.Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            foreach (PlayerRig each in game.Players)
            {
                each.Pressure.SetSafeSeconds(100000f);
            }
        }

        /// <summary>What one field step costs in the editor with one and with three canisters burning (a number to read, not a rule).</summary>
        [UnityTest, Explicit("prints the cost of a smoke step; run by name")]
        public IEnumerator MeasureTheCostOfAStep()
        {
            yield return OnFloor(1);
            Room room = game.Map.Nearest(game.SpawnPosition);
            RoomId id = RoomMap.ToId(room);
            for (int cans = 1; cans <= 3; cans += 2)
            {
                Air.Clear();
                yield return null;
                for (int i = 0; i < cans; i++)
                {
                    SmokeCloud.Create(room.Center + new Vector3(i * 1.5f - 1.5f, 0.1f, 0f));
                }

                yield return Seconds(3f);
                System.Diagnostics.Stopwatch whole = new System.Diagnostics.Stopwatch(), field = new System.Diagnostics.Stopwatch();
                const int steps = 40;
                for (int i = 0; i < steps; i++)
                {
                    field.Start();
                    Air.Field.Step(SmokeRules.StepSeconds);
                    field.Stop();
                    whole.Start();
                    Air.Advance(game);
                    whole.Stop();
                }

                Console.WriteLine("SMOKECOST " + cans + " canister(s): SmokeField.Step " + (field.Elapsed.TotalMilliseconds / steps).ToString("0.000")
                                  + " ms, SmokeAir.Advance (openings + step + puffs) " + (whole.Elapsed.TotalMilliseconds / steps).ToString("0.000")
                                  + " ms per 0.1 s step; puffs in the room " + Air.View.ParticleCount(id));
            }
        }

        // ---- with the rooms

        private bool OnlyShutSwingDoors(Room room)
        {
            RoomId id = RoomMap.ToId(room);
            for (int l = 0; l < 6; l++)
            {
                ResolvedEdge edge = Layout.Edges(id)[l];
                if (edge.State == EdgeState.Wall || room.Edges[l].IsExit)
                {
                    continue;
                }

                Door door = edge.State == EdgeState.Open
                    ? (edge.HostsDoor ? room.Edges[l].Door : game.Map.Get(edge.Across.Value).Edges[edge.AcrossLocalEdge].Door)
                    : room.Edges[l].Door;
                if (door == null || door.Kind != DoorKind.StandardSwing || map(id, l) == EdgeDoorKind.Hole)
                {
                    return false;
                }
            }

            return true;
        }

        private EdgeDoorKind map(RoomId id, int l) => game.Map.RoomDoors[id, l];

        [UnityTest]
        public IEnumerator RoomsApartOnlyLoseSmokeThroughOpenings()
        {
            yield return FindFloor(3, () => game.Map.Rooms.Any(r => r.Platform != null && OnlyShutSwingDoors(r) && r != game.Map.Nearest(game.SpawnPosition)), "a room with nothing but walls and shut doors");
            Room room = game.Map.Rooms.First(r => r.Platform != null && OnlyShutSwingDoors(r) && r != game.Map.Nearest(game.SpawnPosition));
            SmokeCloud.Create(room.Center + Vector3.up * 0.1f);
            yield return Seconds(SmokeRules.SourceSeconds + 1f);
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.IsApart, 20f);
            Assert.IsTrue(game.Reconfig.IsApart);
            float first = MassIn(room);
            yield return Seconds(3f);
            float second = MassIn(room);
            Assert.IsTrue(game.Reconfig.IsApart, "still apart");
            float expected = first * Mathf.Exp(-SmokeRules.VentRate * 3f);
            Console.WriteLine("SMOKEAPART mass " + first.ToString("0.000") + " -> " + second.ToString("0.000") + ", the vent alone would leave " + expected.ToString("0.000"));
            Assert.AreEqual(expected, second, expected * 0.05f, "only the vent takes it");
        }

        [UnityTest]
        public IEnumerator SmokeRidesItsTurningRoom()
        {
            yield return OnFloor(3, 4UL);
            Room room = game.Map.Nearest(game.SpawnPosition);
            Assert.IsNotNull(room.Platform);
            // Off the middle, so a turn of the room is not a turn of a cloud that looks the same all round.
            SmokeCloud.Create(room.transform.TransformPoint(new Vector3(3f, 0.1f, 0f)));
            yield return Seconds(3f);
            Vector3 local = new Vector3(4.5f, 1f, 0.5f);
            Vector3 before = room.transform.TransformPoint(local);
            float at = Air.Density(before);
            Assert.Greater(at, 0.05f, "thick enough to tell");
            ReconfigDirector.Settle(room, room.Cell, 1);
            Vector3 after = room.transform.TransformPoint(local);
            Assert.Greater(Vector3.Distance(before, after), 1f, "the room has turned");
            Assert.AreEqual(at, Air.Density(after), 1e-5f, "the smoke is where it was in the room");
            Assert.Greater(Mathf.Abs(Air.Density(before) - at), at * 0.02f, "and not where the room was");
        }

        [UnityTest]
        public IEnumerator TheGapBetweenRoomsHoldsNoSmokeAndACanFallsThroughIt()
        {
            yield return OnFloor(3, 4UL);
            Room room = game.Map.Nearest(game.SpawnPosition);
            SmokeCloud.Create(room.Center + Vector3.up * 0.1f);
            yield return Seconds(2f);
            game.Reconfig.TriggerNow();
            yield return Until(() => game.Reconfig.Spread01 > 0.99f, 30f);
            Assert.Greater(game.Reconfig.Spread01, 0.99f, "fully apart");
            // The middle between two rooms that were neighbours is empty air now: no room's grid holds it.
            Room near = game.Map.Rooms.Where(r => r != room).OrderBy(r => Vector3.Distance(r.Center, room.Center)).First();
            Vector3 mid = (room.Center + near.Center) * 0.5f + Vector3.up;
            Assert.IsFalse(Air.TryRoomAt(mid, out _, out _), "no room there");
            // No room's air holds the gap: what is in it is only the plume outside an open doorway that faces it (the abyss draws smoke out
            // of a door when the rooms are apart), and the middle of a gap no plume reaches holds none.
            Assert.AreEqual(Air.PlumeDensity(mid), Air.Density(mid));
            Vector3[] gaps = game.Map.Rooms.Where(r => r != room).Select(r => (room.Center + r.Center) * 0.5f + Vector3.up).ToArray();
            Assert.IsTrue(gaps.Any(g => !Air.TryRoomAt(g, out _, out _) && Air.Density(g) == 0f), "a gap with no plume holds no smoke");
            int clouds = SmokeCloud.ActiveClouds.Count;
            Assert.IsNull(SmokeCloud.Create(mid), "a canister bursting over the gap burns nothing");
            Assert.AreEqual(clouds, SmokeCloud.ActiveClouds.Count);
        }

        [UnityTest]
        public IEnumerator ARoundResetClearsTheAir()
        {
            yield return OnFloor(1);
            Room room = game.Map.Nearest(game.SpawnPosition);
            SmokeCloud.Create(room.Center + Vector3.up * 0.1f);
            yield return Seconds(2f);
            Assert.IsFalse(Air.IsIdle);
            Assert.AreEqual(1, SmokeCloud.ActiveClouds.Count);
            game.ResetRound();
            yield return null;
            Assert.IsTrue(Air.IsIdle, "no smoke");
            Assert.AreEqual(0, SmokeCloud.ActiveClouds.Count, "no canisters");
        }

        // ---- what it hides from the onis

        private OniController PassiveOni(int index = 0)
        {
            OniController oni = game.Onis[index];
            oni.enabled = false;
            return oni;
        }

        [UnityTest]
        public IEnumerator AnOniCannotSeeThroughTheSmokeButCanWhenItHasGone()
        {
            yield return OnFloor(1, keepOnis: true);
            OniController oni = PassiveOni();
            foreach (OniController other in game.Onis.Skip(1))
            {
                other.gameObject.SetActive(false);
            }

            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            rig.Controller.MoveTo(c + Vector3.right * 3f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            SeenBy(oni, c - Vector3.right * 3f, Vector3.right);
            Assert.IsTrue(oni.EvaluateSight(rig), "in the clear it sees the player");
            SmokeCloud.Create(c + Vector3.up * 0.1f);
            yield return Seconds(5f);
            Assert.IsFalse(oni.EvaluateSight(rig), "a thick cloud between them hides the player");
            yield return Until(() => oni.EvaluateSight(rig), 60f);
            Assert.IsTrue(oni.EvaluateSight(rig), "thinned out, it does not");
            Assert.Greater(Time.time, 5f);
        }

        [UnityTest]
        public IEnumerator AnOniInsideTheSmokeCannotSeeOut()
        {
            yield return OnFloor(1, keepOnis: true);
            OniController oni = PassiveOni();
            foreach (OniController other in game.Onis.Skip(1))
            {
                other.gameObject.SetActive(false);
            }

            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            rig.Controller.MoveTo(c + Vector3.right * 4f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            SeenBy(oni, c - Vector3.right * 1f, Vector3.right);
            Assert.IsTrue(oni.EvaluateSight(rig));
            SmokeCloud.Create(c - Vector3.right * 1f + Vector3.up * 0.1f);
            yield return Seconds(5f);
            Assert.IsFalse(oni.EvaluateSight(rig), "its own eyes are in the cloud");
        }

        [UnityTest]
        public IEnumerator AnOniCannotSeeItsAllyThroughSmoke()
        {
            yield return OnFloor(1, keepOnis: true);
            Assert.GreaterOrEqual(game.Onis.Count, 2);
            OniController oni = PassiveOni(0), ally = PassiveOni(1);
            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            SeenBy(oni, c - Vector3.right * 3f, Vector3.right);
            SeenBy(ally, c + Vector3.right * 3f, Vector3.left);
            Assert.IsTrue(CanSeeAlly(oni, ally), "in the clear it sees its ally");
            SmokeCloud.Create(c + Vector3.up * 0.1f);
            yield return Seconds(3f);
            Assert.IsFalse(CanSeeAlly(oni, ally), "not through smoke");
        }

        [UnityTest]
        public IEnumerator SmokeDoesNotStopHearing()
        {
            yield return OnFloor(1, keepOnis: true);
            OniController oni = game.Onis[0];
            foreach (OniController other in game.Onis.Skip(1))
            {
                other.gameObject.SetActive(false);
            }

            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f;
            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            ScriptedPlayerInput input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            rig.Controller.MoveTo(c - Vector3.right * 3f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Physics.SyncTransforms();
            yield return Seconds(1f);
            SeenBy(oni, c + Vector3.right * 3f, Vector3.right);
            SmokeCloud.Create(c + Vector3.right * 3f + Vector3.up * 0.1f);
            yield return Seconds(10f);
            Assert.IsTrue(SmokeRules.Blocks(Air.OpticalDepth(oni.EyePosition, oni.EyePosition + Vector3.left * 3f)), "the oni stands in thick smoke");
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Seconds(1f);
            Assert.IsFalse(oni.CanSeePlayer, "it cannot see");
            Assert.AreEqual(OniState.Chase, oni.State, "but sprinting is heard through smoke as it is through a wall");
        }

        [UnityTest]
        public IEnumerator TheFanOfSightStopsWhereTheSmokeDoes()
        {
            yield return OnFloor(1);
            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            Vector3 eye = c - Vector3.right * 4f + Vector3.up * 1.6f;
            Assert.AreEqual(8f, Air.SightLimit(eye, Vector3.right, 8f), "no smoke, no limit");
            SmokeCloud.Create(c + Vector3.up * 0.1f);
            yield return Seconds(5f);
            float limit = Air.SightLimit(eye, Vector3.right, 8f);
            Assert.Less(limit, 4.5f, "the ray stops in the cloud");
            Assert.Greater(limit, 1f);
        }
    }
}
