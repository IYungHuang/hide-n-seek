using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The observe camera (F3): a development tool that follows an oni while the player is out of play.</summary>
    public class OniObserverPlayTests : GrabArenaTests
    {
        private static void Freeze(OniController who)
        {
            who.PatrolSpeed = 0f;
            who.InvestigateSpeed = 0f;
            who.ChaseSpeed = 0f;
            who.TurnSharpness = 0f; // a stopped oni still turns toward its goal; these checks need a fixed facing
        }

        [UnityTest]
        public IEnumerator TheF3ListenerExistsFromTheStart()
        {
            // The key is read in the observer's own Update: if the component only appeared on first use, nothing would ever read F3
            // in play (the tests used to make it by calling rig.Observer, which hid that).
            yield return Arena();
            Assert.IsNotNull(rig.GetComponent<OniObserver>(), "the observer is on the rig before anyone asks for it");
            Assert.IsTrue(rig.GetComponent<OniObserver>().isActiveAndEnabled, "and it runs its Update");
        }

        [UnityTest]
        public IEnumerator F3GoesThroughTheOnisAndBackToTheOwnEyes()
        {
            yield return Arena(1, keepOtherOnis: true);
            OniObserver observer = rig.Observer;
            int active = 0;
            foreach (OniController each in game.Onis)
            {
                active++;
            }

            Assert.GreaterOrEqual(active, 2, "the scene has more than one oni");
            Assert.IsFalse(rig.Observing);

            game.Onis[1].gameObject.SetActive(false); // an inactive oni is skipped
            for (int i = 0; i < game.Onis.Count; i++)
            {
                if (i == 1)
                {
                    continue;
                }

                Assert.IsTrue(observer.Cycle(), "step " + i);
                Assert.IsTrue(rig.Observing);
                Assert.AreSame(game.Onis[i], observer.Target, "step " + i);
                Assert.IsTrue(observer.Camera.enabled);
                Assert.IsFalse(rig.Camera.enabled);
            }

            Assert.IsTrue(observer.Cycle(), "after the last oni it goes back");
            Assert.IsFalse(rig.Observing);
            Assert.IsNull(observer.Target);
            Assert.IsTrue(rig.Camera.enabled);
            Assert.IsFalse(observer.Camera.enabled);
        }

        [UnityTest]
        public IEnumerator F3IsRefusedWhenPausedOrWithTwoPlayers()
        {
            yield return Arena();
            game.TogglePause();
            Assert.IsFalse(rig.Observer.Cycle(), "paused");
            game.TogglePause();
            Assert.IsTrue(rig.Observer.Cycle(), "running");
            rig.Observer.Stop();

            yield return Arena(2);
            Assert.IsFalse(game.Players[0].Observer.Cycle(), "two players");
            Assert.IsFalse(game.Players[0].Observing);
        }

        [UnityTest]
        public IEnumerator LeavingGivesTheExactPlayerBack()
        {
            yield return Arena();
            oni.enabled = false;
            Vector3 spot = rig.transform.position;
            Quaternion facing = rig.transform.rotation;
            Vector3 eye = rig.Camera.transform.localPosition;
            Quaternion eyeTurn = rig.Camera.transform.localRotation;
            float stamina = rig.Stamina.Pool.Current;
            Assert.IsTrue(rig.Controller.Capsule.enabled);

            rig.Observer.Cycle();
            input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true, LookX = 5f };
            yield return Seconds(1.5f);
            Assert.IsFalse(rig.Controller.Capsule.enabled, "no collider while watching");
            Assert.IsTrue(rig.Controller.Frozen);
            Assert.Less(Vector3.Distance(rig.transform.position, spot), 0.01f, "the body stands where it was");
            Assert.AreEqual(facing.eulerAngles.y, rig.transform.rotation.eulerAngles.y, 0.01f, "no input turns it");

            input.Current = default;
            Assert.IsTrue(rig.Observer.Cycle());
            Assert.IsFalse(rig.Observing);
            Assert.IsTrue(rig.Controller.Capsule.enabled);
            Assert.IsFalse(rig.Controller.Frozen);
            Assert.IsTrue(rig.Camera.enabled);
            Assert.IsFalse(rig.Observer.Camera.enabled);
            Assert.Less(Vector3.Distance(rig.transform.position, spot), 0.01f);
            Assert.Less(Vector3.Distance(rig.Camera.transform.localPosition, eye), 1e-4f);
            Assert.Less(Quaternion.Angle(rig.Camera.transform.localRotation, eyeTurn), 0.01f);
            Assert.AreEqual(stamina, rig.Stamina.Pool.Current, 0.01f, "stamina neither drained nor regained");
            Assert.IsTrue(rig.Camera.GetComponent<AudioListener>().enabled);
        }

        [UnityTest]
        public IEnumerator TheObserveCameraNeverDrawsTheFirstPersonLayers()
        {
            yield return Arena();
            rig.Observer.Cycle();
            int mask = rig.Observer.Camera.cullingMask;
            for (int i = 0; i < 2; i++)
            {
                Assert.Zero(mask & (1 << (GrayboxLayers.FirstViewmodel + i)), "viewmodel " + i);
                Assert.Zero(mask & (1 << (GrayboxLayers.SelfBody + i)), "self body " + i);
                Assert.Zero(mask & (1 << (GrayboxLayers.SelfHands + i)), "self hands " + i);
            }

            Assert.Zero(mask & (1 << GrayboxLayers.MapWall), "map walls");
            Assert.NotZero(mask & (1 << GrayboxLayers.TallWall), "the real walls");
            Assert.NotZero(mask & (1 << GrayboxLayers.Oni), "the oni");
            Assert.NotZero(mask & 1, "layer 0");
        }

        [UnityTest]
        public IEnumerator AnOniWithThePlayerInItsConeNeitherSeesNorCatchesWhileObserving()
        {
            yield return Arena();
            Freeze(oni);
            Stand(rig, 1.5f, 0f);
            yield return Seconds(2f);
            Assert.IsTrue(oni.CanSeePlayer || oni.State == OniState.Chase || rig.Health.CurrentHealth < rig.Health.MaxHealth,
                "control: a player standing in the cone is noticed");

            yield return Arena();
            Freeze(oni);
            Stand(rig, 1.5f, 0f);
            Assert.IsTrue(rig.Observer.Cycle());
            int hp = rig.Health.CurrentHealth;
            yield return Seconds(4f);
            Assert.IsFalse(oni.CanSeePlayer, "does not see");
            Assert.AreNotEqual(OniState.Chase, oni.State, "does not chase");
            Assert.IsFalse(rig.Grab.IsBusy, "does not grab");
            Assert.AreEqual(hp, rig.Health.CurrentHealth, "does not hurt");
            Assert.IsFalse(oni.Intel == null, "its own intel runs on");
        }

        [UnityTest]
        public IEnumerator RoomPressureWaitsWhileObservingAndResumesAfter()
        {
            yield return Arena();
            oni.enabled = false;
            rig.Pressure.SetSafeSeconds(3f);
            yield return Seconds(1f);
            float before = rig.Pressure.CurrentRoomTime;
            Assert.Greater(before, 0.5f);

            rig.Observer.Cycle();
            yield return Seconds(5f);
            Assert.AreEqual(before, rig.Pressure.CurrentRoomTime, 0.1f, "the stay clock stood still");
            Assert.IsFalse(rig.Pressure.IsOverstay);
            Assert.AreEqual(rig.Health.MaxHealth, rig.Health.CurrentHealth, "no spike damage");

            rig.Observer.Stop();
            yield return Seconds(1f);
            Assert.Greater(rig.Pressure.CurrentRoomTime, before + 0.5f, "it runs again");
            yield return Seconds(3f);
            Assert.Less(rig.Health.CurrentHealth, rig.Health.MaxHealth, "and the spikes come at the usual time");
        }

        [UnityTest]
        public IEnumerator ObservingTimeIsNotFloorTime()
        {
            yield return Arena();
            oni.enabled = false;
            yield return Seconds(1f);
            float played = game.Stats.Seconds;
            rig.Observer.Cycle();
            yield return Seconds(2f);
            Assert.AreEqual(played, game.Stats.Seconds, 0.1f);
            Assert.AreEqual(2f, game.Stats.ObservedSeconds, 0.3f);
            rig.Observer.Stop();
            yield return Seconds(1f);
            Assert.Greater(game.Stats.Seconds, played + 0.8f);
        }

        [UnityTest]
        public IEnumerator TheCameraStaysInsideTheRoomWhenTheOniStandsAgainstAWall()
        {
            yield return Arena();
            oni.enabled = false;
            Vector3 centre = game.Map.Nearest(oni.transform.position).Center;
            Vector3 chest = centre + Vector3.up;
            RaycastHit wall = default;
            Vector3 toWall = Vector3.zero;
            float best = float.MaxValue;
            for (int deg = 0; deg < 360; deg += 30)
            {
                Vector3 d = Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                if (Physics.Raycast(chest, d, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.gameObject.layer == GrayboxLayers.TallWall && hit.distance < best)
                {
                    best = hit.distance;
                    wall = hit;
                    toWall = d;
                }
            }

            Assert.Less(best, 30f, "found a wall");
            // The oni's back to the wall, so the camera behind it wants to be inside the wall.
            Vector3 spot = wall.point - toWall * (oni.Body.Radius + 0.15f);
            oni.MoveTo(new Vector3(spot.x, oni.CurrentHeight * 0.5f, spot.z));
            oni.transform.rotation = Quaternion.LookRotation(-toWall);
            Physics.SyncTransforms();

            rig.Observer.Cycle();
            rig.Observer.Look(0f, 0f);
            rig.Observer.Follow(true);
            Vector3 cam = rig.Observer.Camera.transform.position;
            Assert.Less(rig.Observer.ShownDistance, rig.Observer.Distance - 0.5f, "the wall shortened the camera's distance");
            Assert.Less(Vector3.Dot(cam - wall.point, toWall), 0f, "the camera is on the room side of the wall");
            Assert.Greater(cam.y, 0.2f, "and above the floor");
        }

        [UnityTest]
        public IEnumerator BackedAgainstAWallTheCameraRisesOverTheOniInsteadOfEnteringIt()
        {
            yield return Arena();
            oni.enabled = false;
            Vector3 centre = game.Map.Nearest(oni.transform.position).Center;
            Vector3 chest = centre + Vector3.up;
            RaycastHit wall = default;
            Vector3 toWall = Vector3.zero;
            float best = float.MaxValue;
            for (int deg = 0; deg < 360; deg += 30)
            {
                Vector3 d = Quaternion.Euler(0f, deg, 0f) * Vector3.forward;
                if (Physics.Raycast(chest, d, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.gameObject.layer == GrayboxLayers.TallWall && hit.distance < best)
                {
                    best = hit.distance;
                    wall = hit;
                    toWall = d;
                }
            }

            // The oni's back a hand's width off the wall: straight behind it there is no room for the camera outside its body.
            float back = Mathf.Max(oni.Body.Radius, oni.Body.ArmourReach) + 0.1f;
            Vector3 spot = wall.point - toWall * back;
            oni.MoveTo(new Vector3(spot.x, oni.CurrentHeight * 0.5f, spot.z));
            oni.transform.rotation = Quaternion.LookRotation(-toWall);
            Physics.SyncTransforms();

            rig.Observer.Cycle();
            rig.Observer.Look(0f, 0f);
            rig.Observer.Follow(true);
            Vector3 cam = rig.Observer.Camera.transform.position;
            Debug.Log($"[Observe] against the wall: shown pitch {rig.Observer.ShownPitch:F0} (chosen {rig.Observer.Pitch:F0}), distance {rig.Observer.ShownDistance:F2}");
            Assert.Greater(rig.Observer.ShownPitch, rig.Observer.Pitch, "the camera rose");
            foreach (Collider part in oni.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled || part.isTrigger) continue;
                Vector3 nearest = part.ClosestPoint(cam);
                Assert.Greater(Vector3.Distance(nearest, cam), OniObserver.ClearRadius * 0.5f, "the camera is outside the oni's " + part.name);
            }

            Assert.Less(Vector3.Dot(cam - wall.point, toWall), 0f, "and on the room side of the wall");
        }

        [UnityTest]
        public IEnumerator MouseAndWheelMoveTheCameraWithinTheirLimits()
        {
            yield return Arena();
            oni.enabled = false;
            OniObserver observer = rig.Observer;
            observer.Cycle();
            observer.Look(0f, -500f);
            Assert.AreEqual(OniObserver.MinPitch, observer.Pitch, 1e-4f, "never under the floor");
            observer.Look(0f, 500f);
            Assert.AreEqual(OniObserver.MaxPitch, observer.Pitch, 1e-4f);
            observer.Zoom(100f);
            Assert.AreEqual(OniObserver.MinDistance, observer.Distance, 1e-4f);
            observer.Zoom(-1000f);
            Assert.AreEqual(OniObserver.MaxDistance, observer.Distance, 1e-4f);
            observer.Look(0f, -observer.Pitch + OniObserver.MinPitch);
            observer.Follow(true);
            Assert.Greater(observer.Camera.transform.position.y, 0.3f);
        }

        [UnityTest]
        public IEnumerator ADoorPushedJustBeforeIsNoEvidenceOnceTheWatchingStarts()
        {
            yield return Arena();
            rig.Observer.Cycle();
            // The log skips the entries of an observing player (what a door they pushed a moment ago would have told the onis).
            DoorNoiseLog log = new DoorNoiseLog();
            log.Add(new RoomId(0, 0), new RoomId(0, 1), 1f, Vector3.zero, rig.Controller);
            var into = new System.Collections.Generic.List<DoorNoise>();
            log.Collect(Vector3.zero, oni, into);
            Assert.AreEqual(0, into.Count);
            rig.Observer.Stop();
            log.Collect(Vector3.zero, oni, into);
            Assert.AreEqual(1, into.Count);
        }
    }
}
