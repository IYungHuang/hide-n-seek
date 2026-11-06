using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// A turnstile on a room that changed place falls (D-081): the frame tips over on its base, the cage is pushed out after it. One
    /// turnstile at (60, 0, 60) on a plane, its entry room (A) to the south, as <c>DoorTests</c> builds them; the frame is the shallow
    /// one of a floor that moves rooms.
    /// </summary>
    public sealed class ContactLogger : MonoBehaviour
    {
        private int logged;

        private void OnCollisionStay(Collision collision)
        {
            if (logged++ < 6)
            {
                Debug.Log($"DIAGFALL contact with {collision.collider.name} (on {collision.collider.transform.root.name}) mine {collision.GetContact(0).thisCollider.name} at {collision.GetContact(0).point}");
            }
        }
    }

    public class TurnstileCollapsePlayTests : GrabArenaTests
    {
        private static readonly Vector3 Mid = new Vector3(60f, 0f, 60f);

        private PlayerController player;
        private GameObject floor;
        private GameObject doorObject;
        private Door door;

        [TearDown]
        public void CollapseTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            Object.Destroy(floor);
            Object.Destroy(doorObject);
        }

        /// <param name="rim">The floor ends at the door's plane (the door faces the abyss).</param>
        private IEnumerator Scene(bool breaker = false, bool rim = false, OniArchetype kind = OniArchetype.Breaker)
        {
            GrayboxBootstrap.ArchetypesEnabled = breaker;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            player = rig.Controller;
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            game.Run.MarkGrabbed();
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (breaker && oni == null && each.Archetype == kind)
                {
                    oni = each;
                    each.HoldOff(600f);
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Time.captureFramerate = 60;
            if (rim)
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = new Vector3(60f, -0.5f, 55f);
                floor.transform.localScale = new Vector3(20f, 1f, 10f);
            }
            else
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.position = Mid;
                floor.transform.localScale = new Vector3(2f, 1f, 2f);
            }

            doorObject = new GameObject("CollapseDoor");
            door = doorObject.AddComponent<Door>();
            RoomId a = new RoomId(1, 0);
            door.BuildTurnstile(new DoorDefinition { OpeningWidth = 1.9f }, a, rim ? a : new RoomId(1, 1), Mid, Vector3.Cross(Vector3.up, Vector3.forward),
                Vector3.forward, 2.7f, game.Map.NoiseLog, 0.3f);
            if (rim)
            {
                game.Map.Doors.Add(door);
            }

            Teleport(player, new Vector3(60f, 0.1f, rim ? 52f : 64f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Physics.SyncTransforms();
            yield return null;
        }

        private bool WreckSettled => door.FrameWreck != null && door.FrameWreck.GetComponent<Rigidbody>() == null && door.FrameWreck.GetComponent<TurnstileWreck>() == null;

        private static Bounds BoundsOf(GameObject wreck)
        {
            Bounds bounds = new Bounds(wreck.transform.position, Vector3.zero);
            foreach (Collider each in wreck.GetComponentsInChildren<Collider>())
            {
                bounds.Encapsulate(each.bounds);
            }

            return bounds;
        }

        [UnityTest]
        public IEnumerator ACollapseLeavesAWalkableHole()
        {
            yield return Scene();
            Assert.IsFalse(door.CanOniPass(), "a standing turnstile is no way for an oni");
            door.Collapse(false);
            Assert.IsTrue(door.IsCollapsed);
            Assert.IsTrue(door.CanOniPass(), "the hole is a way");
            yield return Until(() => WreckSettled, 10f);
            Assert.IsTrue(WreckSettled, "the frame lies still and is part of the floor");
            Assert.IsTrue(door.FrameWreck.transform.position.z < Mid.z, "it fell into the room that owns the door (south)");

            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Seconds(7f);
            input.Current = default;
            Assert.Less(player.transform.position.z, Mid.z - 3f, "the player walked through the doorway, over the frame, past the cage");
        }

        [UnityTest]
        public IEnumerator ABreakerWalksThroughAfterACollapse([Values(1, 2, 3, 4, 5)] int seed)
        {
            yield return Scene(breaker: true);
            Assert.IsNotNull(oni, "setup: a Breaker");
            SeededRandom random = new SeededRandom((ulong)seed);
            float lateral = (random.NextFloat() - 0.5f) * 0.6f;
            float lean = (random.NextFloat() - 0.5f) * 40f;
            bool againstTheFall = random.NextInt(2) == 0;
            door.Collapse(false);
            Teleport(player, new Vector3(60f, 0.1f, 40f));
            yield return Seconds(4f);

            // Through the doorway from the side the wreck lies on, or from the other side, off centre and a little slanted.
            float side = againstTheFall ? -1f : 1f;
            Vector3 dir = Quaternion.Euler(0f, lean, 0f) * (Vector3.forward * -side);
            oni.ScriptedPress = Vector3.zero;
            oni.transform.rotation = Quaternion.LookRotation(dir);
            oni.MoveTo(Mid + new Vector3(lateral, oni.CurrentHeight * 0.5f + 0.05f, 6f * side) - dir * 0f);
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            oni.ScriptedPress = dir * oni.PatrolSpeed;
            float start = Time.time;
            while (Time.time - start < 20f && (oni.PhysicalPosition.z - Mid.z) * side > -5f)
            {
                yield return null;
            }

            Debug.Log($"COLLAPSEBREAKER seed {seed} lateral {lateral:F2} lean {lean:F0} against {againstTheFall} crossed in {Time.time - start:F1} s, at {oni.PhysicalPosition}");
            oni.ScriptedPress = null;
            Assert.Less((oni.PhysicalPosition.z - Mid.z) * side, -5f, "the Breaker got through within 20 s (seed " + seed + ")");
        }

        [UnityTest]
        public IEnumerator AStalkerGetsThroughFromTheSideTheWreckLiesOn()
        {
            yield return Scene(breaker: true, kind: OniArchetype.Stalker);
            Assert.IsNotNull(oni, "setup: a Stalker");
            door.Collapse(false);
            Teleport(player, new Vector3(60f, 0.1f, 40f));
            yield return Seconds(4f);
            oni.ScriptedPress = Vector3.zero;
            oni.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            oni.MoveTo(Mid + new Vector3(0f, oni.CurrentHeight * 0.5f + 0.05f, -6f));
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            oni.ScriptedPress = Vector3.forward * oni.PatrolSpeed;
            float start = Time.time;
            while (Time.time - start < 20f && oni.PhysicalPosition.z - Mid.z < 3f)
            {
                yield return null;
            }

            Debug.Log($"COLLAPSESTALKER crossed in {Time.time - start:F1} s, at {oni.PhysicalPosition}, cage {door.CageWreck.transform.TransformPoint(0f, 1.2f, 0f)}");
            oni.ScriptedPress = null;
            Assert.Greater(oni.PhysicalPosition.z - Mid.z, 3f, "the Stalker got through within 20 s");
        }

        [UnityTest]
        public IEnumerator APlayerShovesTheCageAsideAndWalksThrough()
        {
            yield return Scene();
            door.Collapse(false);
            yield return Until(() => WreckSettled, 10f);
            yield return Seconds(1f);
            Vector3 cage = door.CageWreck.transform.TransformPoint(0f, 1.2f, 0f);
            Debug.Log($"COLLAPSEPLAYER cage at {cage}, axis {door.CageWreck.transform.up}");

            // From beside it, across the way through.
            player.MoveTo(new Vector3(cage.x - 2.5f, 0.1f, cage.z));
            player.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Physics.SyncTransforms();
            input.Current = new PlayerInputFrame { MoveY = 1f };
            yield return Seconds(4f);
            Vector3 after = door.CageWreck.transform.TransformPoint(0f, 1.2f, 0f);
            Debug.Log($"COLLAPSEPLAYER cage shoved to {after}, player {player.PhysicalPosition}");

            // Then to the door, straight.
            player.MoveTo(Mid + new Vector3(0f, 0.1f, -4f));
            player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            float start = Time.time;
            while (Time.time - start < 8f && player.PhysicalPosition.z - Mid.z < 1f)
            {
                yield return null;
            }

            Debug.Log($"COLLAPSEPLAYER through in {Time.time - start:F1} s, at {player.PhysicalPosition}");
            Assert.Greater(player.PhysicalPosition.z - Mid.z, 1f, "the way is free once the cage has been shoved aside");
        }

        [UnityTest]
        public IEnumerator ATurnstileFallsAwayFromAFixedProp()
        {
            yield return Scene();
            GameObject prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.transform.position = Mid + new Vector3(0f, 1f, -1.6f);
            prop.transform.localScale = new Vector3(1f, 2f, 1f);
            Physics.SyncTransforms();
            Assert.AreEqual(1, door.CollapseSide(), "south is blocked: it falls north");
            door.Collapse(false);
            yield return Until(() => WreckSettled, 10f);
            Assert.IsTrue(WreckSettled);
            Assert.Greater(door.FrameWreck.transform.position.z, Mid.z, "the frame lies north of the doorway");
            Object.Destroy(prop);
        }

        [UnityTest]
        public IEnumerator ATurnstileBlockedOnBothSidesFallsIntoItsOwnRoom()
        {
            yield return Scene();
            GameObject south = GameObject.CreatePrimitive(PrimitiveType.Cube);
            south.transform.position = Mid + new Vector3(0f, 1f, -1.6f);
            south.transform.localScale = new Vector3(1f, 2f, 1f);
            GameObject north = GameObject.CreatePrimitive(PrimitiveType.Cube);
            north.transform.position = Mid + new Vector3(0f, 1f, 1.6f);
            north.transform.localScale = new Vector3(1f, 2f, 1f);
            Physics.SyncTransforms();
            Assert.AreEqual(-1, door.CollapseSide());
            Object.Destroy(south);
            Object.Destroy(north);
        }

        [UnityTest]
        public IEnumerator SomeoneInThePathIsHit()
        {
            yield return Scene();
            Teleport(player, new Vector3(60f, 0.1f, 58.3f));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            int hp = rig.Health.CurrentHealth;
            door.Collapse(false);
            yield return Seconds(4f);
            int lost = hp - rig.Health.CurrentHealth;
            Debug.Log($"COLLAPSEHIT lost={lost} hp={rig.Health.CurrentHealth} down={rig.Grab != null && rig.Grab.IsKnockedDown}");
            Assert.Greater(lost, 0, "the frame came down on somebody standing 1.7 m in front of it");
        }

        [UnityTest]
        public IEnumerator OutwardItFallsIntoTheAbyss()
        {
            yield return Scene(rim: true);
            Assert.IsTrue(door.FacesNothing);
            Assert.IsTrue(game.HasAbyss);
            door.Collapse(true);
            GameObject frame = door.FrameWreck;
            GameObject cage = door.CageWreck;
            Assert.IsNotNull(frame);
            Assert.IsNotNull(cage);
            yield return Until(() => frame == null && cage == null, 12f);
            Assert.IsTrue(frame == null, "the frame went into the abyss");
            Assert.IsTrue(cage == null, "and so did the cage");
            Assert.IsFalse(Physics.Raycast(Mid + new Vector3(0f, 1f, 1f), Vector3.down, 3f, GrayboxLayers.Queries), "nothing under the doorway: a hole to fall through");
            Assert.IsFalse(door.CanOniPass(), "it leads to nothing");
        }

        [UnityTest]
        public IEnumerator TheCrashIsHeard()
        {
            yield return Scene();
            int before = game.Map.NoiseLog.TotalAdded;
            door.Collapse(false);
            Assert.AreEqual(before, game.Map.NoiseLog.TotalAdded, "nothing yet: it is still going over");
            yield return Until(() => game.Map.NoiseLog.TotalAdded > before, 5f);
            Assert.Greater(Vector3.Angle(door.FrameWreck.transform.up, Vector3.up), 70f, "the crash comes when it has come down");
            Assert.AreEqual(before + 1, game.Map.NoiseLog.TotalAdded);
            DoorNoiseLog.Entry last = game.Map.NoiseLog.Entries[game.Map.NoiseLog.Entries.Count - 1];
            Assert.AreEqual(1f, last.Loudness);
            Assert.IsNull(last.Source);
            Assert.Less(Vector3.Distance(last.Position, Mid), 0.1f);
        }

        [UnityTest]
        public IEnumerator LyingFrameIsNoHigherThanAStep()
        {
            yield return Scene();
            door.Collapse(false);
            yield return Until(() => WreckSettled, 10f);
            Assert.IsTrue(WreckSettled);
            Bounds bounds = BoundsOf(door.FrameWreck);
            Debug.Log($"COLLAPSELYING frame top {bounds.max.y:F3} m, bounds {bounds.min} .. {bounds.max}");
            Assert.LessOrEqual(bounds.max.y - Mid.y, RigidCharacter.MaxStep);
        }

        [UnityTest, Explicit("diagnostic: prints the frame's fall")]
        public IEnumerator DiagTheFall()
        {
            yield return Scene();
            door.Collapse(false);
            GameObject frame = door.FrameWreck;
            frame.AddComponent<ContactLogger>();
            Rigidbody rb = frame.GetComponent<Rigidbody>();
            Debug.Log($"DIAGFALL start ang={rb.angularVelocity} com={rb.worldCenterOfMass} inertia={rb.inertiaTensor} mass={rb.mass}");
            for (int f = 0; f < 15; f++)
            {
                yield return new WaitForFixedUpdate();
                Debug.Log($"DIAGFALL f{f} ang={rb.angularVelocity} tilt={Vector3.Angle(frame.transform.up, Vector3.up):F2} pos={frame.transform.position}");
            }

            for (int i = 0; i < 24; i++)
            {
                yield return Seconds(0.5f);
                if (frame == null)
                {
                    Debug.Log("DIAGFALL frame gone");
                    break;
                }

                Rigidbody body = frame.GetComponent<Rigidbody>();
                Debug.Log($"DIAGFALL t={i * 0.5f + 0.5f:F1} pos={frame.transform.position} up={frame.transform.up} hinge={frame.GetComponent<HingeJoint>() != null} body={(body != null ? body.linearVelocity.magnitude.ToString("F2") + "/" + body.angularVelocity.magnitude.ToString("F2") + " sleep=" + body.IsSleeping() : "none")} wreck={frame.GetComponent<TurnstileWreck>() != null}");
            }

            GameObject cage = door.CageWreck;
            Debug.Log("DIAGFALL cage " + (cage != null ? cage.transform.position.ToString() + " up=" + cage.transform.up : "gone"));
        }

        [UnityTest, Explicit("diagnostic: prints the outward fall")]
        public IEnumerator DiagTheOutwardFall()
        {
            yield return Scene(rim: true);
            Debug.Log($"DIAGOUT doors={game.Map.Doors.Count} has={game.Map.Doors.Contains(door)} mapSame={ReferenceEquals(game.Map, GrayboxGame.Instance.Map)} abyss={game.HasAbyss}");
            door.Collapse(true);
            GameObject frame = door.FrameWreck;
            GameObject cage = door.CageWreck;
            for (int i = 0; i < 16; i++)
            {
                yield return Seconds(0.5f);
                Rigidbody body = frame != null ? frame.GetComponent<Rigidbody>() : null;
                Rigidbody cb = cage != null ? cage.GetComponent<Rigidbody>() : null;
                Debug.Log($"DIAGOUT doors={game.Map.Doors.Count} has={game.Map.Doors.Contains(door)} reconfig={game.Reconfig != null}");
                Debug.Log($"DIAGOUT prop={(frame != null && frame.GetComponent<PhysicalProp>() != null ? frame.GetComponent<PhysicalProp>().enabled.ToString() : "none")} abyss={game.HasAbyss} y={(body != null ? body.position.y.ToString("F1") : "-")} fall={AbyssRules.FallY}");
                Debug.Log($"DIAGOUT t={i * 0.5f + 0.5f:F1} frame={(frame != null ? frame.transform.position.ToString() + " up=" + frame.transform.up + " hinge=" + (frame.GetComponent<HingeJoint>() != null) + " v=" + (body != null ? body.linearVelocity.ToString() : "-") : "gone")} cage={(cage != null ? cage.transform.position.ToString() + " v=" + (cb != null ? cb.linearVelocity.ToString() : "-") : "gone")}");
            }
        }

        [UnityTest]
        public IEnumerator ALaidDownTurnstileIsAlreadyAWreck()
        {
            yield return Scene();
            door.LayDown();
            Assert.IsTrue(door.IsCollapsed);
            Assert.IsNotNull(door.FrameWreck);
            yield return null;
            Assert.IsNull(door.FrameWreck.GetComponent<Rigidbody>(), "no rigid body on a frame that lay from the start");
            Bounds bounds = BoundsOf(door.FrameWreck);
            Assert.LessOrEqual(bounds.max.y - Mid.y, RigidCharacter.MaxStep + 0.01f);
            Assert.IsTrue(door.CanOniPass());

            door.ResetCollapse();
            yield return null;
            Assert.IsFalse(door.IsCollapsed);
            Assert.IsNull(door.FrameWreck);
            Assert.IsFalse(door.CanOniPass(), "standing again");
        }
    }
}
