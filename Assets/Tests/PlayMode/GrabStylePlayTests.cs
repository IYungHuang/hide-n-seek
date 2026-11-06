using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GrabStylePlayTests : GrabArenaTests
    {
        private Room NeighbourOfOni()
        {
            Room here = game.Map.Nearest(oni.transform.position);
            Assert.IsNotEmpty(here.Neighbors);
            return here.Neighbors[0];
        }

        private void HeadFor(Room room)
        {
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(room) };
        }

        [UnityTest]
        public IEnumerator ABreakerPins()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Breaker);
            Stand(rig, 1f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.AreEqual(GrabStyle.Pin, rig.Grab.Style);
            int afterGraze = rig.Health.CurrentHealth;
            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.IsTrue(rig.Grab.IsKnockedDown);
            int lost = Lost(rig, afterGraze);
            Assert.GreaterOrEqual(lost, 45);
            Assert.LessOrEqual(lost, 65);
        }

        [UnityTest]
        public IEnumerator AStalkerDragsTowardItsNextRoom()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1f, 0f);
            Room target = NeighbourOfOni();
            HeadFor(target);
            Vector3 start = rig.transform.position;
            float before = Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(target.Center.x, 0f, target.Center.z));
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.AreEqual(GrabStyle.Drag, rig.Grab.Style);
            yield return Seconds(1.8f);
            Vector3 now = rig.transform.position;
            float after = Vector3.Distance(new Vector3(now.x, 0f, now.z), new Vector3(target.Center.x, 0f, target.Center.z));
            // 0.8 s toward 2 m/s after the 1 s tell (the pair takes about 0.6 s to get up to speed), less the angle between the drag and the line to the room's centre.
            Assert.GreaterOrEqual(before - after, 0.6f, "dragged toward the oni's own next room");
        }

        [UnityTest]
        public IEnumerator ADragEndsInAThrowThatLandsThePlayerOnTheFloor()
        {
            // The user's call, 2026-11-03: the throw is felt (the body really thrown), it lands, lies, and gets up unsteady.
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1f, 0f);
            HeadFor(NeighbourOfOni());
            rig.Inventory.Slots[0] = PickupType.DecoyBeacon;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            int afterGraze = rig.Health.CurrentHealth;
            yield return Until(() => rig.Grab.LastFlung, 3f);
            Assert.IsTrue(rig.Grab.LastFlung);
            Assert.That(rig.Grab.LastThrowSpeed, Is.InRange(2.2f, 2.9f), "the Stalker's arms through their reach");
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            // The arms push it away from the oni; the drag's own speed may go the other way, so the throw is read against the oni.
            Vector3 away = rig.Controller.PhysicalPosition - oni.PhysicalPosition;
            away.y = 0f;
            Vector3 rel = rig.Controller.Rigid.linearVelocity - oni.Rigid.linearVelocity;
            rel.y = 0f;
            Assert.Greater(Vector3.Dot(rel, away.normalized), rig.Grab.LastThrowSpeed * 0.6f, "the body leaves the oni at about the throw speed");
            Vector3 v;
            Assert.IsTrue(rig.Grab.IsKnockedDown, "thrown down on the floor");
            Assert.GreaterOrEqual(Lost(rig, afterGraze), 20);
            Assert.LessOrEqual(Lost(rig, afterGraze), 30);
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot, "a throw does not jar the item loose");
            Assert.IsFalse(oni.IsStunned);

            // It slides to a stop on the floor's friction, then lies until it gets up.
            // The floor's friction alone from here: the oni stops (walking on, it would push the lying body along, as it should).
            // And out of the way: the capsule lying down along the body reaches the oni 0.8 m off, and the two push apart.
            oni.enabled = false;
            oni.Rigid.linearVelocity = Vector3.zero;
            oni.Rigid.isKinematic = true;
            oni.MoveTo(oni.PhysicalPosition + Vector3.up * 20f);
            Vector3 landed = rig.Controller.PhysicalPosition;
            yield return Seconds(1.2f);
            v = rig.Controller.Rigid.linearVelocity;
            v.y = 0f;
            Assert.Less(v.magnitude, 0.1f, "stopped");
            Vector3 slid = rig.Controller.PhysicalPosition - landed;
            slid.y = 0f;
            float most = FlingRules.SlideDistance(rig.Controller.Body, 2f + rig.Grab.LastThrowSpeed, -Physics.gravity.y) + 0.2f;
            Assert.LessOrEqual(slid.magnitude, most, "no further than the friction allows");
            Assert.IsTrue(rig.Grab.IsKnockedDown, "still down");
            Assert.IsTrue(rig.Grab.IsLying, "on the ground, not yet rising");
            CapsuleCollider body = rig.Controller.GetComponent<CapsuleCollider>();
            Assert.AreEqual(2, body.direction, "its collider lies along the body");
            Assert.AreEqual(rig.Controller.Body.Height, body.height, 1e-3f, "a body's length");
            // In the onis' way like a prop of its own mass (a costly cell they go round), not something to walk onto.
            Assert.IsTrue(rig.Grab.LyingBlockFiled, "the lying body is in the onis' nav grids");
            RoomId lyingRoom = RoomMap.ToId(game.Map.Nearest(rig.Controller.PhysicalPosition));
            bool listed = false;
            foreach (PropBox box in game.Map.PropsIn(lyingRoom))
            {
                listed |= Mathf.Approximately(box.Mass, rig.Controller.Body.Mass) && Mathf.Approximately(box.Friction, rig.Controller.Body.LyingFriction);
            }

            Assert.IsTrue(listed, "as a block of the body's mass and lying friction");
            yield return Until(() => !rig.Grab.IsKnockedDown, FlingRules.DownSeconds + FlingRules.RiseSeconds);
            Assert.IsFalse(rig.Grab.IsBusy, "up again");
            Assert.IsFalse(rig.Grab.LyingBlockFiled, "and out of the nav grids");
            Assert.IsTrue(rig.Controller.IsStaggered, "and unsteady on its legs for a while");
        }

        [UnityTest]
        public IEnumerator ADragStopsWhenSpikesRiseAhead()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1f, 0f);
            Room target = NeighbourOfOni();
            HeadFor(target);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => rig.Grab.Struggle != null && rig.Grab.Struggle.IsDragging, 1.5f);
            yield return Seconds(0.2f);
            Assert.IsFalse(rig.Grab.LastFlung, "still dragging");
            target.Hazard.SetActiveState(true);
            yield return null;
            Vector3 stoppedAt = rig.transform.position;
            yield return Seconds(0.3f);
            Assert.Less(Vector3.Distance(stoppedAt, rig.transform.position), 0.35f, "the drag stops short of the spikes");
            Assert.IsFalse(rig.Grab.LastFlung, "held in place, not thrown at once (playtest 2026-10-29)");
            yield return Until(() => rig.Grab.LastFlung, 2f);
            Assert.IsTrue(rig.Grab.LastFlung, "thrown when the drag time is up");
            target.Hazard.SetActiveState(false);
        }

        [UnityTest]
        public IEnumerator ADragIntoAWallStopsAtTheWall()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Room target = NeighbourOfOni();
            HeadFor(target);
            Vector3 dir = target.Center - oni.transform.position;
            dir.y = 0f;
            dir.Normalize();

            // The player is the one ahead on the way, with a wall 1 m further on.
            Teleport(rig.Controller, oni.transform.position + dir * 1f + new Vector3(0f, -0.9f, 0f));
            rig.transform.rotation = Quaternion.LookRotation(-dir);
            Vector3 wallAt = oni.transform.position + dir * 2f;
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall_TestBlock";
            wall.transform.position = new Vector3(wallAt.x, rig.transform.position.y + 1f, wallAt.z);
            wall.transform.rotation = Quaternion.LookRotation(dir);
            wall.transform.localScale = new Vector3(8f, 3f, 0.2f);
            Physics.SyncTransforms();

            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            float deepest = -999f;
            float start = Time.time;
            while (Time.time - start < 3f && !rig.Grab.LastFlung)
            {
                deepest = Mathf.Max(deepest, Vector3.Dot(rig.transform.position - wallAt, dir));
                yield return null;
            }

            Assert.IsTrue(rig.Grab.LastFlung, "the drag time still ends in a throw");
            Assert.Less(deepest, 0f, "the player never passed the wall plane");
            Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator NoDragWhenTheNextRoomIsThisRoomHoldsInPlace()
        {
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, GrabGeometry.HoldDistance(oni.Body, rig.Controller.Body), 0f); // placed at this oni's hold distance
            HeadFor(game.Map.Nearest(oni.transform.position));
            Vector3 start = rig.transform.position;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Seconds(1.3f);
            Assert.IsFalse(rig.Grab.LastFlung, "no throw when the tell ends: the struggle goes on (playtest 2026-10-29)");
            Assert.IsTrue(rig.Grab.IsHolding);
            yield return Until(() => rig.Grab.LastFlung, 1.6f);
            Assert.IsTrue(rig.Grab.LastFlung, "thrown in place when the drag time is up");
            Assert.Less(Vector3.Distance(start, rig.transform.position), 0.3f);
        }
    }
}
