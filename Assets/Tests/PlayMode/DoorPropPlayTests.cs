using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Spec 5.7 and 7: a door pushes a movable prop standing in its swing through the leaf, with the pusher's force.</summary>
    public class DoorPropPlayTests : PropArenaTests
    {
        private Door door;
        private Vector3 toward;

        /// <summary>The first door of the spawn room, and the way a body in the spawn room pushes through it.</summary>
        private void FindDoor()
        {
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn))
                {
                    door = each;
                    toward = each.Normal;
                    break;
                }

                if (each.RoomB.Equals(spawn))
                {
                    door = each;
                    toward = -each.Normal;
                    break;
                }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }
        }

        private void StandBack(float metres)
        {
            Vector3 at = door.Midpoint - toward * metres;
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            Physics.SyncTransforms();
        }

        private PhysicalProp ArrayBehind(float gap = 0.3f)
        {
            Vector3 at = door.Midpoint + toward * (gap + PropShapes.GasCylinderHalfZ);
            float yaw = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
            return SpawnProp(PropKind.GasCylinder, new Vector3(at.x, 0f, at.z), yaw);
        }

        /// <summary>Flung means sideways speed; a prop tipping over also falls.</summary>
        private static float HorizontalSpeed(PhysicalProp prop)
        {
            Vector3 v = prop.Body.linearVelocity;
            return new Vector2(v.x, v.z).magnitude;
        }

        /// <summary>How fast an array slides along the floor while it still stands; once it rocks over, its own fall is not the door's doing.</summary>
        private static float SlideSpeed(PhysicalProp prop) => prop.transform.up.y > 0.95f ? HorizontalSpeed(prop) : 0f;

        private IEnumerator Arena()
        {
            yield return PropArena(1, true);
            FindDoor();
            oni.enabled = false;
        }

        [UnityTest]
        public IEnumerator TheArrayBehindADoorJamsItForOnePlayer()
        {
            yield return Arena();
            PhysicalProp array = ArrayBehind();
            yield return Seconds(1f);
            Vector3 start = array.transform.position;
            StandBack(2f);
            input.Current.MoveY = 1f;
            float max = 0f;
            float peakSpeed = 0f;
            float until = Time.time + 3f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                max = Mathf.Max(max, Mathf.Abs(door.Angle));
                peakSpeed = Mathf.Max(peakSpeed, rig.Controller.Velocity.magnitude);
            }

            // A running player pushes 407 N at the array, under its friction, so it is never shoved along; but it arrives with the
            // work of its run (half m v^2 at the speed it hit with), which can slide the array that much over its friction, and the
            // leaves open as far as the array made room: asin((gap + moved) / leaf length).
            float friction = array.Spec.Friction * array.Spec.Mass * TipRules.Gravity;
            float moved = Vector3.Distance(array.transform.position, start);
            float knock = 0.5f * rig.Controller.Body.Mass * peakSpeed * peakSpeed / friction;
            float allowed = Mathf.Asin(Mathf.Min(1f, (0.3f + moved) / door.LeafLength)) * Mathf.Rad2Deg;
            Debug.Log($"DOORNUM runner maxAngle={max} moved={moved} knock<={knock} peakSpeed={peakSpeed} allowedAngle={allowed}");
            Assert.LessOrEqual(moved, knock, "the array moves no further than the run's own work");
            Assert.LessOrEqual(max, allowed + 2f, "the door opens no wider than the array has made room for");
            // Asked once the player has stopped: the frames fall on the physics steps as the machine's speed decides (no fixed frame
            // rate), and with the player still running into the door the last step can be one where it knocks the array again.
            input.Current.MoveY = 0f;
            yield return Seconds(1f);
            Assert.Less(HorizontalSpeed(array), 0.05f, "the array lies still");
        }

        [UnityTest]
        public IEnumerator TheBreakerOpensTheDoorAgainstTheArray()
        {
            yield return Arena();
            PhysicalProp array = ArrayBehind();
            yield return Seconds(1f);
            oni.enabled = true;
            oni.ApplyArchetype(OniArchetype.Breaker);
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            Vector3 at = door.Midpoint - toward * 3f;
            oni.transform.position = new Vector3(at.x, oni.transform.position.y, at.z);
            oni.transform.rotation = Quaternion.LookRotation(toward);
            Teleport(rig.Controller, InSpawnRoom(-4f, -4f) + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            oni.ScriptedPress = toward * 4.15f;

            // What the array feels from the Breaker: its legs' push (drive, but never more than its soles grip) at the chest on the
            // leaves (0.9 m from each hinge, centred) over the tips' reach (0.93 m) where the leaves meet the array. Beyond the
            // array's static friction it is shoved aside and the door gets by; below it, the door jams.
            float push = Mathf.Min(oni.Body.DriveForce, BodyMotion.TractionLimit(oni.Body));
            float atArray = push * (door.Definition.OpeningWidth * 0.5f) / door.LeafLength;
            float friction = array.Spec.Friction * array.Spec.Mass * TipRules.Gravity;
            Debug.Log($"DOORNUM breaker push {push} N, {atArray} N at the array against {friction} N");
            Assert.Less(atArray, friction, "setup: the Breaker's push is less than the array's friction, so the door jams");
            Vector3 arrayStart = array.transform.position;
            float max = 0f;
            float peakSpeed = 0f;
            float until = Time.time + 5f;
            while (Time.time < until)
            {
                yield return null;
                max = Mathf.Max(max, Mathf.Abs(door.Angle));
                peakSpeed = Mathf.Max(peakSpeed, oni.Rigid.linearVelocity.magnitude);
            }

            // Static, the push cannot shift the array. But the Breaker arrives running, and the work it brought (half m v^2) can slide
            // the array at most that over its friction; the leaves then open as far as the array has gone: they meet its face at
            // asin((gap + moved) / leaf length).
            float moved = Vector3.Distance(array.transform.position, arrayStart);
            float knock = 0.5f * oni.Body.Mass * peakSpeed * peakSpeed / friction;
            float allowed = Mathf.Asin(Mathf.Min(1f, (0.3f + moved) / door.LeafLength)) * Mathf.Rad2Deg;
            Debug.Log($"DOORNUM breaker maxAngle={max} moved={moved} knock<={knock} peakSpeed={peakSpeed} allowedAngle={allowed}");
            Assert.LessOrEqual(moved, knock, "the array moves no further than the Breaker's own work");
            Assert.LessOrEqual(max, allowed + 2f, "and the door opens no wider than the array has made room for");
            Assert.Less(HorizontalSpeed(array), 0.05f, "then the array lies still");
        }

        /// <summary>Seconds of a push through the door until it first stands open by <paramref name="degrees"/>; 99 if never.</summary>
        private IEnumerator TimeToOpen(float degrees, System.Action<float> got, PhysicalProp watch = null, System.Action<float> speed = null)
        {
            StandBack(2f);
            input.Current.MoveY = 1f;
            float start = Time.time;
            float fastest = 0f;
            float reached = 99f;
            while (Time.time - start < 3f)
            {
                yield return null;
                if (watch != null)
                {
                    fastest = Mathf.Max(fastest, HorizontalSpeed(watch));
                }

                if (reached > 98f && Mathf.Abs(door.Angle) >= degrees)
                {
                    reached = Time.time - start;
                }
            }

            input.Current.MoveY = 0f;
            got(reached);
            speed?.Invoke(fastest);
        }

        [UnityTest]
        public IEnumerator ASingleCylinderOnlySlowsTheDoor()
        {
            yield return Arena();
            // The same push with nothing behind the door, for comparison. 45 degrees: a body walking through a clear door with
            // the 2 s closer pushes the leaves to about 58 degrees, so a higher mark is never reached without the bottle.
            float clear = 0f;
            yield return TimeToOpen(45f, t => clear = t);
            door.ForceClose();
            yield return Seconds(1f);

            float radius = PropShapes.SingleCylinderRadius;
            Vector3 at = door.Midpoint + toward * (0.3f + radius);
            PhysicalProp bottle = SpawnProp(PropKind.SingleCylinder, new Vector3(at.x, 0f, at.z));
            yield return Seconds(0.3f);
            // Lying along the door, across the swing.
            bottle.Apply(new PropState
            {
                Position = new Vector3(at.x, radius, at.z),
                Rotation = Quaternion.LookRotation(door.Direction, Vector3.up) * Quaternion.Euler(90f, 0f, 0f),
                Asleep = true
            });
            yield return Seconds(1f);
            float slowed = 0f;
            float fastest = 0f;
            yield return TimeToOpen(45f, t => slowed = t, bottle, f => fastest = f);

            Debug.Log($"DOORNUM bottle tClear={clear} tBottle={slowed} fastestProp={fastest}");
            Assert.Less(slowed, 2.5f, "the door gets past 45 degrees within two seconds and a half");
            // A rolling bottle resists with only its rolling drag, 0.02 * 70 kg * g = 14 N, next to a body's 420 N push: it barely
            // slows the door, so it must not open sooner than the clear door by more than two physics steps (how the contact falls on a step varies by one).
            Assert.GreaterOrEqual(slowed, clear - 2f * Time.fixedDeltaTime, "and not sooner than with nothing in the way");
            Assert.Less(fastest, 3f);
        }
    }
}
