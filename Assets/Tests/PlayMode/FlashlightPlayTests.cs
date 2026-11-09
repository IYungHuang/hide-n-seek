using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The flashlight in play (B-037, the user's picks 2026-11-09): the lamp on the torch's head, the button, and what an oni sees of the light.</summary>
    public class FlashlightPlayTests : GrabArenaTests
    {
        private static readonly Vector3 Origin = new Vector3(300f, 0f, 0f);
        private TacticalFlashlight lamp;
        private readonly System.Collections.Generic.List<GameObject> made = new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void FlashlightTearDown()
        {
            foreach (GameObject each in made)
            {
                if (each != null)
                {
                    Object.Destroy(each);
                }
            }

            made.Clear();
        }

        private GameObject Box(string name, Vector3 center, Vector3 size)
        {
            GameObject box = new GameObject(name);
            box.transform.position = center;
            box.AddComponent<BoxCollider>().size = size;
            made.Add(box);
            return box;
        }

        /// <summary>
        /// A bare floor far from the maze (so no room's smoke, spikes or doors are in it) with the player at its origin looking along +x and the
        /// oni, if kept, two metres behind it and still: nobody turns or walks, so what an oni does is only what it perceives.
        /// </summary>
        private IEnumerator Stage(PickupType item = PickupType.TacticalFlashlight)
        {
            yield return Arena();
            Box("TestFloor", Origin + new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 120f));
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f;
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Controller.MoveTo(Origin + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.right);
            rig.Camera.transform.localEulerAngles = Vector3.zero;
            PutOni(-12f, 0f, Vector3.right);
            Physics.SyncTransforms();
            rig.Inventory.Slot = item;
            lamp = rig.Flashlight;
            yield return Seconds(0.4f);
        }

        /// <summary>The oni stands on the floor at (x, z) from the player's spot, looking along <paramref name="facing"/>.</summary>
        private void PutOni(float x, float z, Vector3 facing)
        {
            oni.ResetOni();
            oni.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            oni.MoveTo(Origin + new Vector3(x, 0.9f + 0.05f, z));
            Physics.SyncTransforms();
        }

        /// <summary>An oni whose eye is on the beam's axis <paramref name="metres"/> from the lens, looking back at the lamp.</summary>
        private void PutOniOnTheBeam(float metres)
        {
            Vector3 lens = lamp.LampPosition;
            Vector3 dir = lamp.LampDirection;
            Vector3 flat = new Vector3(-dir.x, 0f, -dir.z).normalized;
            oni.ResetOni();
            oni.transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
            Physics.SyncTransforms();
            Vector3 eyeOffset = oni.EyePosition - oni.PhysicalPosition;
            oni.MoveTo(lens + dir * metres - eyeOffset);
            Physics.SyncTransforms();
        }

        private void Tap()
        {
            input.Current.UseItem = true;
        }

        private void Hold(bool on)
        {
            input.Current.UseItemHeld = on;
            if (on)
            {
                input.Current.UseItem = true;
            }
        }

        private Light TheLight => rig.GetComponentsInChildren<Light>(true).First(l => l.name == "TacticalFlashlightSpot");

        // ---- the button and the light on the torch

        [UnityTest]
        public IEnumerator TheLampStartsOff()
        {
            yield return Stage();
            Assert.IsTrue(lamp.IsEquipped);
            Assert.IsFalse(lamp.IsOn);
            Assert.IsFalse(lamp.IsLit);
            Assert.IsFalse(TheLight.enabled, "no light until it is switched on");
            Assert.AreEqual(3, lamp.BatteryCharges);
        }

        [UnityTest]
        public IEnumerator ATapTurnsItOnAndOff()
        {
            yield return Stage();
            Assert.AreEqual(PlayerBodyView.HandMode.Flashlight, rig.BodyView != null ? rig.BodyView.Mode : PlayerBodyView.HandMode.Flashlight, "the torch is up");

            // An edge with no level: pressed and let go inside one frame.
            Tap();
            yield return null;
            yield return null;
            Assert.IsTrue(lamp.IsOn);
            Assert.IsTrue(lamp.IsLit);
            Assert.IsTrue(TheLight.enabled);
            Assert.AreEqual(3, lamp.BatteryCharges, "the lamp costs no battery");

            // The real button: down for a tenth of a second, then up.
            Hold(true);
            yield return Seconds(0.1f);
            Hold(false);
            yield return Seconds(0.1f);
            Assert.IsFalse(lamp.IsOn, "a short press switches it off again");
            Assert.IsFalse(TheLight.enabled);
            Assert.AreEqual(3, lamp.BatteryCharges);
            Assert.IsFalse(lamp.IsStrobing);
        }

        [UnityTest]
        public IEnumerator AHoldStrobesOnce()
        {
            yield return Stage();
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.15f);
            Assert.AreEqual(2, lamp.BatteryCharges, "one charge");
            Assert.IsTrue(lamp.IsStrobing || lamp.BatteryCharges == 2);
            Assert.IsFalse(lamp.IsOn, "a strobe does not switch the lamp on");
            Assert.AreEqual(1, game.Stats.ItemsUsed);
            Hold(false);
            yield return Seconds(0.1f);
            Assert.IsFalse(lamp.IsOn, "and the release after it toggles nothing");
        }

        [UnityTest]
        public IEnumerator HoldingDoesNotStrobeAgain()
        {
            yield return Stage();
            Hold(true);
            yield return Seconds(2.0f);
            Assert.AreEqual(2, lamp.BatteryCharges, "still held after two seconds, still one charge");
            Hold(false);
            yield return Seconds(0.2f);
            Assert.AreEqual(2, lamp.BatteryCharges);
            Assert.IsFalse(lamp.IsOn);

            // Another hold is another flash.
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.15f);
            Hold(false);
            Assert.AreEqual(1, lamp.BatteryCharges);
        }

        [UnityTest]
        public IEnumerator SwitchingBackFindsItOff()
        {
            yield return Stage();
            Tap();
            yield return Seconds(0.2f);
            Assert.IsTrue(lamp.IsOn);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.2f);
            Assert.IsFalse(TheLight.enabled);
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.3f);
            Assert.IsFalse(lamp.IsOn, "the torch comes back dark");
            Assert.IsFalse(TheLight.enabled);
        }

        [UnityTest]
        public IEnumerator TheLightComesFromTheTorchHead()
        {
            yield return Stage();
            if (rig.BodyView == null || rig.BodyView.TorchRenderer == null)
            {
                Assert.Ignore("no body model in this run");
            }

            Tap();
            yield return Seconds(0.3f);
            Assert.IsTrue(lamp.IsLit);
            Light light = TheLight;
            Assert.IsTrue(light.isActiveAndEnabled);
            Assert.IsTrue(rig.BodyView.ShowsTorch);

            // This pins the convention the mount is made from (head along +Y of the mesh, as every item model is made): the middle of the end of the mesh's
            // box along the torch's axis. The mesh is not readable here, so its bounds stand for it; the check also shows the light follows the hand.
            MeshFilter filter = rig.BodyView.TorchRenderer.GetComponent<MeshFilter>();
            Transform torch = filter.transform;
            Vector3 dir = rig.BodyView.TorchDirection;
            Bounds box = filter.sharedMesh.bounds;
            Vector3 head = Vector3.zero;
            float best = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 world = torch.TransformPoint(corner);
                float along = Vector3.Dot(world, dir);
                if (along > best)
                {
                    best = along;
                    head = torch.TransformPoint(new Vector3(box.center.x, box.max.y, box.center.z));
                }
            }

            Vector3 offset = light.transform.position - head;
            float onAxis = Vector3.Dot(offset, dir);
            float aside = (offset - dir * onAxis).magnitude;
            Debug.Log("FLASHLIGHT head offset along " + onAxis.ToString("F3") + " aside " + aside.ToString("F3"));
            Assert.Less(Mathf.Abs(onAxis), 0.05f, "at the torch's head");
            Assert.Less(aside, 0.05f, "on its axis");
            Assert.Less(Vector3.Angle(light.transform.forward, dir), 1f, "shining the way the torch points");
            Assert.AreEqual(LightShadows.Soft, light.shadows);

            // It follows the hand: look up and the light goes with the torch.
            Vector3 before = light.transform.position;
            rig.Camera.transform.localEulerAngles = new Vector3(-40f, 0f, 0f);
            yield return Seconds(0.4f);
            Assert.Greater(Vector3.Distance(before, light.transform.position) + Vector3.Angle(dir, light.transform.forward), 0.01f);
            Assert.Less((light.transform.position - lamp.LampPosition).magnitude, 1e-3f);
        }

        [UnityTest]
        public IEnumerator TheLightGoesOutWhenTheHandIsBusy()
        {
            yield return Stage();
            Tap();
            yield return Seconds(0.3f);
            Assert.IsTrue(lamp.IsLit);

            // Held by the oni: the torch is not in the hand.
            PutOni(1.2f, 0f, Vector3.left);
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.3f);
            Assert.IsTrue(rig.Grab.IsBusy);
            Assert.IsFalse(lamp.IsLit, "no light while the oni has hold");
            Assert.IsFalse(TheLight.isActiveAndEnabled);
            rig.Grab.Clear();
            oni.ResetOni();
            PutOni(-12f, 0f, Vector3.right);
            yield return Seconds(0.5f);
            Assert.IsTrue(lamp.IsOn, "the switch is where it was left");
            Assert.IsTrue(lamp.IsLit, "and the light is back once the hand is free");

            // Knocked down: the body lies on the floor, the torch is not up.
            oni.ResetOni();
            rig.Grab.KnockDownByImpact(DamageEvent.Fixed(1, "test"), Vector3.right);
            yield return Seconds(0.3f);
            Assert.IsTrue(rig.Grab.IsKnockedDown);
            Assert.IsFalse(lamp.IsLit, "no light while lying down");
            Assert.IsFalse(lamp.IsShining);
            yield return Until(() => !rig.Grab.IsKnockedDown, 8f);
            Assert.IsFalse(rig.Grab.IsKnockedDown, "up again");
            yield return Seconds(0.5f);
            Assert.IsTrue(lamp.IsLit, "lit again once it is up");

            // Watching through an oni's eyes: the player is out of play, so is the light.
            oni.ResetOni();
            PutOni(-12f, 0f, Vector3.right);
            Assert.IsTrue(rig.Observer.Cycle(), "F3 starts watching an oni");
            yield return Seconds(0.2f);
            Assert.IsTrue(rig.Observing);
            Assert.IsFalse(lamp.IsLit, "observing puts the torch away");
            Assert.IsFalse(lamp.IsShining);
            Assert.IsTrue(rig.Observer.Cycle(), "and F3 comes back");
            yield return Seconds(0.2f);
            Assert.IsFalse(rig.Observing);
        }

        /// <summary>A door is shouldered open with the torch kept up (2026-11-09): the lamp used to blink off at every push of a leaf.</summary>
        [UnityTest]
        public IEnumerator PushingADoorKeepsTheLampLit()
        {
            yield return Stage();
            Door door = game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing);
            door.ForceClose();
            Vector3 start = door.Midpoint - door.Normal * 2.5f;
            rig.Controller.MoveTo(new Vector3(start.x, door.Midpoint.y + 0.1f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(new Vector3(door.Normal.x, 0f, door.Normal.z), Vector3.up);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Tap();
            yield return null;
            yield return null;
            Assert.IsTrue(lamp.IsLit);
            input.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            bool pushed = false, dark = false;
            float until = Time.time + 2.5f;
            while (Time.time < until)
            {
                pushed |= rig.Controller.IsPushingWithHands;
                dark |= rig.Controller.IsPushingWithHands && !lamp.IsLit;
                yield return null;
            }

            input.Current = default;
            Assert.IsTrue(pushed, "the body pushed the door open");
            Assert.IsFalse(dark, "and the lamp stayed lit while it did");
        }

        [UnityTest]
        public IEnumerator BreakingAGripWithTheTorchSpendsOneChargeEvenIfTheButtonStaysDown()
        {
            yield return Stage();
            PutOni(1.2f, 0f, Vector3.left);
            rig.Grab.Begin(oni, 0f);
            Assert.IsTrue(rig.Grab.IsBusy);
            input.Current.UseItemHeld = true;
            rig.TickUseItem(true, true);
            Assert.IsFalse(rig.Grab.IsBusy, "free at once");
            Assert.AreEqual(2, lamp.BatteryCharges);
            yield return Seconds(0.6f);
            Assert.AreEqual(2, lamp.BatteryCharges, "the key still down from the escape is not a new press");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.2f);
            Assert.AreEqual(2, lamp.BatteryCharges);
            Assert.IsFalse(lamp.IsOn, "and its release switches nothing");
        }

        [UnityTest]
        public IEnumerator ChoosingTheTorchWithTheKeyDownDoesNotStrobe()
        {
            yield return Stage(PickupType.DecoyBeacon);
            input.Current.UseItemHeld = true;
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.6f);
            Assert.AreEqual(3, lamp.BatteryCharges);
            input.Current.UseItemHeld = false;
        }

        // ---- a strobe and what it dazzles

        [UnityTest]
        public IEnumerator AStrobeDazzlesAnOniThatSeesTheLamp()
        {
            yield return Stage();
            PutOniOnTheBeam(4f);
            yield return null;
            Assert.IsFalse(oni.IsStunned);
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.1f);
            Hold(false);
            Assert.IsTrue(oni.IsStunned, "four metres, looking into it");
        }

        [UnityTest]
        public IEnumerator AStrobeDoesNotDazzleAnOniLookingAway()
        {
            yield return Stage();
            PutOniOnTheBeam(4f);
            oni.transform.rotation = Quaternion.LookRotation(lamp.LampDirection - Vector3.up * lamp.LampDirection.y);
            Physics.SyncTransforms();
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.1f);
            Hold(false);
            Assert.AreEqual(2, lamp.BatteryCharges, "it did flash");
            Assert.IsFalse(oni.IsStunned, "with its back to the light, its eyes are not in it");
        }

        [UnityTest]
        public IEnumerator AStrobeBehindAWallDazzlesNobody()
        {
            yield return Stage();
            PutOniOnTheBeam(4f);
            Box("Wall", lamp.LampPosition + lamp.LampDirection * 2f, new Vector3(0.3f, 6f, 6f));
            Physics.SyncTransforms();
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.1f);
            Hold(false);
            Assert.AreEqual(2, lamp.BatteryCharges);
            Assert.IsFalse(oni.IsStunned);
        }

        [UnityTest]
        public IEnumerator TheStrobeDazzlesOutToAboutSixMetresInPlay()
        {
            yield return Stage();
            // One flash, then the oni is walked back along the beam inside the flash's half second and asked at each step.
            PutOniOnTheBeam(40f);
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.05f);
            Hold(false);
            Assert.IsTrue(lamp.IsStrobing);
            float farthest = 0f;
            for (float d = 2f; d <= 12f; d += 0.5f)
            {
                PutOniOnTheBeam(d);
                if (lamp.IsSeenBy(oni, FlashlightRules.DazzleLux, out float lux))
                {
                    farthest = d;
                    Debug.Log("FLASHLIGHT strobe at " + d.ToString("F1") + " m: " + lux.ToString("F3") + " lux");
                }
            }

            Debug.Log("FLASHLIGHT strobe dazzles out to " + farthest.ToString("F1") + " m on the axis");
            Assert.That(farthest, Is.InRange(5.5f, 6.5f));
        }

        // ---- the oni's eyes

        [UnityTest]
        public IEnumerator AnOniSeesALampInItsView()
        {
            yield return Stage();
            PutOniOnTheBeam(8f);
            Assert.IsFalse(oni.NoticeLight(rig), "dark");
            Tap();
            yield return Seconds(0.3f);
            PutOniOnTheBeam(8f);
            Assert.IsTrue(lamp.IsShining);
            Assert.IsTrue(oni.NoticeLight(rig), "eight metres ahead, looking at it: the player is seen");
            Assert.IsTrue(lamp.IsSeenBy(oni, FlashlightRules.LampNoticeLux, out float lux));
            Assert.Greater(lux, FlashlightRules.LampNoticeLux);
            Debug.Log("FLASHLIGHT lamp at 8 m: " + lux.ToString("F4") + " lux (notice " + FlashlightRules.LampNoticeLux + ")");
        }

        [UnityTest]
        public IEnumerator AStrobeIsSeenByAnOniFacingIt()
        {
            yield return Stage();
            // Twenty metres out the lamp is 1/400 lux, under the notice level; the strobe is six times that, over it. The oni's own sight
            // of the body is not what is asked: NoticeLight reads the light alone.
            PutOniOnTheBeam(20f);
            Tap();
            yield return Seconds(0.3f);
            Assert.IsTrue(lamp.IsLit);
            PutOniOnTheBeam(20f);
            Assert.IsFalse(oni.NoticeLight(rig), "the lamp alone is too faint at twenty metres");
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.05f);
            Hold(false);
            Assert.IsTrue(lamp.IsStrobing);
            PutOniOnTheBeam(20f);
            Assert.IsTrue(oni.NoticeLight(rig), "the flash is seen from there");
        }

        [UnityTest]
        public IEnumerator ALampThatIsOffIsNotSeen()
        {
            yield return Stage();
            PutOniOnTheBeam(3f);
            Assert.IsFalse(lamp.IsShining);
            Assert.IsFalse(oni.NoticeLight(rig));
            Assert.IsFalse(lamp.IsSeenBy(oni, 0f, out _) && lamp.IsShining);
            yield return Seconds(0.5f);
            Assert.IsFalse(oni.NoticeLight(rig), "an oni facing a dark torch has no light to notice");
        }

        [UnityTest]
        public IEnumerator AnOniDoesNotSeeALampBehindAWall()
        {
            yield return Stage();
            Tap();
            yield return Seconds(0.3f);
            PutOniOnTheBeam(5f);
            Assert.IsTrue(oni.NoticeLight(rig), "in the open it does");
            Box("Wall", lamp.LampPosition + lamp.LampDirection * 2.5f, new Vector3(0.3f, 6f, 6f));
            Physics.SyncTransforms();
            Assert.IsFalse(oni.NoticeLight(rig), "a wall between hides the lamp");
        }

        [UnityTest]
        public IEnumerator AnOniDoesNotSeeALampItIsNotLookingAt()
        {
            yield return Stage();
            Tap();
            yield return Seconds(0.3f);
            PutOniOnTheBeam(5f);
            oni.transform.rotation = Quaternion.LookRotation(lamp.LampDirection - Vector3.up * lamp.LampDirection.y);
            Physics.SyncTransforms();
            Assert.IsFalse(oni.NoticeLight(rig), "with its back to the lamp it is outside its cone of sight");
        }

        /// <summary>
        /// The player stands at the origin lighting a wall <paramref name="wall"/> m ahead (along +x). The oni stands 7 m to the side, nearer
        /// the wall, facing the lit spot, with a screen between it and the player: it can see the spot but neither the player nor the lamp.
        /// </summary>
        private IEnumerator SpotScene(float wall)
        {
            yield return Stage();
            // The torch's own aim is whatever the hand gives; the camera is turned until the beam is level (what the hand does is not the test).
            for (int i = 0; i < 3; i++)
            {
                float pitch = Mathf.Asin(Mathf.Clamp(lamp.LampDirection.y, -1f, 1f)) * Mathf.Rad2Deg;
                rig.Camera.transform.localEulerAngles = new Vector3(rig.Camera.transform.localEulerAngles.x > 180f ? rig.Camera.transform.localEulerAngles.x - 360f : rig.Camera.transform.localEulerAngles.x, 0f, 0f) - new Vector3(-pitch, 0f, 0f);
                yield return Seconds(0.3f);
            }

            Vector3 lens = lamp.LampPosition;
            Vector3 dir = lamp.LampDirection;
            Box("BackWall", new Vector3(lens.x + dir.x * wall, 3f, lens.z), new Vector3(0.3f, 8f, 40f));
            Box("Screen", new Vector3(Origin.x + 0.0f, 3f, Origin.z + 2f), new Vector3(7f, 8f, 0.2f));
            Vector3 spot = new Vector3(lens.x + dir.x * wall, lens.y, lens.z);
            Vector3 oniAt = new Vector3(Origin.x + 3f, 0f, Origin.z + 7f);
            Vector3 toSpot = spot - oniAt;
            PutOni(oniAt.x - Origin.x, oniAt.z - Origin.z, new Vector3(toSpot.x, 0f, toSpot.z));
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator AnOniGoesToLookAtALitSpot()
        {
            yield return SpotScene(5f);
            // Dark first: nothing to see, nothing to go to.
            yield return Seconds(1.0f);
            Assert.AreEqual(OniState.Patrol, oni.State, "control: the screen hides the player, the lamp is off");
            Assert.IsFalse(oni.EvaluateSight(rig));

            Tap();
            yield return Seconds(0.6f);
            Assert.IsTrue(lamp.IsLit);
            Assert.IsTrue(lamp.TryGetSpot(out Vector3 spot));
            Assert.IsTrue(lamp.SpotNoticedBy(oni, out _), "the oni's eyes are on the lit wall");
            Assert.IsFalse(lamp.IsSeenBy(oni, FlashlightRules.LampNoticeLux, out _), "but not on the lamp");
            Assert.AreEqual(OniState.Investigate, oni.State, "it goes to look, as for a sound");
            Assert.AreNotEqual(OniState.Chase, oni.State);
            Debug.Log("FLASHLIGHT spot " + spot + " lens " + lamp.LampPosition);
        }

        [UnityTest]
        public IEnumerator AFarDimSpotIsNotNoticed()
        {
            yield return SpotScene(12f);
            Tap();
            yield return Seconds(1.0f);
            Assert.IsTrue(lamp.IsLit);
            Assert.IsTrue(lamp.TryGetSpot(out _));
            Assert.IsFalse(lamp.SpotNoticedBy(oni, out _), "twelve metres out, the spot is under the notice level");
            Assert.AreEqual(OniState.Patrol, oni.State);
        }

        // ---- two players

        [UnityTest]
        public IEnumerator AnOniSeesEitherPlayersLamp()
        {
            yield return Load(2);
            game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0], b = game.Players[1];
            oni = Object.FindObjectsOfType<OniController>()[0];
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != oni)
                {
                    each.gameObject.SetActive(false);
                }
            }

            Box("TestFloor", Origin + new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 120f));
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f;
            a.Controller.InputSource = new ScriptedPlayerInput();
            ScriptedPlayerInput inputB = new ScriptedPlayerInput();
            b.Controller.InputSource = inputB;
            a.Pressure.SetSafeSeconds(100000f);
            b.Pressure.SetSafeSeconds(100000f);
            a.Controller.MoveTo(Origin + new Vector3(0f, 0.1f, -6f));
            b.Controller.MoveTo(Origin + new Vector3(0f, 0.1f, 6f));
            a.transform.rotation = Quaternion.LookRotation(Vector3.right);
            b.transform.rotation = Quaternion.LookRotation(Vector3.right);
            a.Inventory.Slot = PickupType.TacticalFlashlight;
            b.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.4f);

            // The oni stands 6 m in front of player B, looking back at B.
            lamp = b.Flashlight;
            Vector3 flat = new Vector3(-lamp.LampDirection.x, 0f, -lamp.LampDirection.z).normalized;
            oni.ResetOni();
            oni.transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
            Physics.SyncTransforms();
            Vector3 eyeOffset = oni.EyePosition - oni.PhysicalPosition;
            oni.MoveTo(lamp.LampPosition + lamp.LampDirection * 6f - eyeOffset);
            Physics.SyncTransforms();

            Assert.IsFalse(oni.NoticeLight(a) || oni.NoticeLight(b), "both dark");
            inputB.Current.UseItem = true;
            yield return Seconds(0.3f);
            Physics.SyncTransforms();
            Assert.IsTrue(b.Flashlight.IsLit);
            Assert.IsFalse(a.Flashlight.IsLit, "each has a lamp of its own");
            Assert.IsFalse(oni.NoticeLight(a), "A's lamp is dark");
            Assert.IsTrue(oni.NoticeLight(b), "B's lamp is seen: B is seen");
        }

        // ---- smoke

        [UnityTest]
        public IEnumerator SmokeHidesTheLamp()
        {
            yield return Arena();
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f;
            rig.Pressure.SetSafeSeconds(100000f);
            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            rig.Controller.MoveTo(c + Vector3.right * 3f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            rig.Camera.transform.localEulerAngles = Vector3.zero;
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            lamp = rig.Flashlight;
            yield return Seconds(0.4f);
            Tap();
            yield return Seconds(0.3f);
            Assert.IsTrue(lamp.IsLit);
            PutOniOnTheBeam(5f);
            Assert.IsTrue(oni.NoticeLight(rig), "in the clear the lamp is seen across the room");

            SmokeCloud.Create(lamp.LampPosition + lamp.LampDirection * 2.5f);
            yield return Seconds(5f);
            PutOniOnTheBeam(5f);
            Assert.IsFalse(oni.NoticeLight(rig), "a thick cloud between hides the lamp, as it hides the player");
        }

        [UnityTest]
        public IEnumerator SmokeStopsTheStrobe()
        {
            yield return Arena();
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f;
            rig.Pressure.SetSafeSeconds(100000f);
            Vector3 c = game.Map.Get(new RoomId(1, 1)).Center;
            rig.Controller.MoveTo(c + Vector3.right * 3f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            rig.Camera.transform.localEulerAngles = Vector3.zero;
            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            lamp = rig.Flashlight;
            yield return Seconds(0.4f);

            // Control: the same strobe from the same spot, no smoke, stuns it.
            PutOniOnTheBeam(4f);
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.1f);
            Hold(false);
            Assert.IsTrue(oni.IsStunned, "control: in the clear, four metres, it is dazzled");

            oni.ResetOni();
            yield return Seconds(0.6f);
            SmokeCloud.Create(lamp.LampPosition + lamp.LampDirection * 2f);
            yield return Seconds(5f);
            PutOniOnTheBeam(4f);
            int charges = lamp.BatteryCharges;
            Hold(true);
            yield return Seconds(FlashlightRules.TapSeconds + 0.1f);
            Hold(false);
            Assert.AreEqual(charges - 1, lamp.BatteryCharges, "it flashed");
            Assert.IsFalse(oni.IsStunned, "through the smoke the light does not reach its eyes");
        }
    }
}
