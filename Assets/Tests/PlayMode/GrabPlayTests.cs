using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GrabPlayTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static void Teleport(PlayerController player, Vector3 position)
        {
            player.MoveTo(position);
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static void DisableOnis()
        {
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }
        }

        [UnityTest]
        public IEnumerator AGrazeCostsTempoAndALittleHp()
        {
            yield return Load(1);
            DisableOnis();
            PlayerController player = GrayboxGame.Instance.Player;
            ScriptedPlayerInput input = new ScriptedPlayerInput();
            player.InputSource = input;
            input.Current.MoveY = 1f;
            float start = Time.time;
            while (Time.time - start < 1.0f)
            {
                yield return null;
            }

            float before = player.PlanarVelocity.magnitude;
            Assert.Greater(before, 2f, "running before the graze");
            Assert.IsFalse(player.IsStaggered);
            player.Stagger(0.4f, 0.5f);
            yield return null;
            Assert.LessOrEqual(player.PlanarVelocity.magnitude, before * 0.55f);
            Assert.IsTrue(player.IsStaggered);
            start = Time.time;
            while (Time.time - start < 0.5f)
            {
                yield return null;
            }

            Assert.IsFalse(player.IsStaggered);
        }

        [UnityTest]
        public IEnumerator AGrazeIsLoud()
        {
            yield return Load(1);
            DisableOnis();
            PlayerController player = GrayboxGame.Instance.Player;
            player.InputSource = new ScriptedPlayerInput();
            yield return Seconds(2f);
            float quiet = player.NoiseLevel;
            Assert.Less(quiet, 1f);
            player.EmitNoise(1.5f);
            Assert.AreEqual(1f, player.NoiseLevel);
            float start = Time.time;
            while (Time.time - start < 1.6f)
            {
                yield return null;
            }

            Assert.AreEqual(quiet, player.NoiseLevel, 1e-4f);
        }

        [UnityTest]
        public IEnumerator AChargingOniGrabsAStandingPlayerOnTheFirstTouch()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            PlayerController player = game.Player;
            PlayerHealth health = game.Health;
            PlayerRig rig = game.Players[0];
            OniController oni = Object.FindObjectOfType<OniController>();
            Assert.NotNull(oni);

            // The player stands 3 m in front of the oni: it sees them, charges, and its hand arrives on a still body.
            Teleport(player, oni.transform.position + oni.transform.forward * 3f + new Vector3(0f, -0.9f, 0f));
            float start = Time.time;
            while (Time.time - start < 4f && health.CurrentHealth == health.MaxHealth)
            {
                yield return null;
            }

            Assert.Less(health.CurrentHealth, health.MaxHealth, "the oni reached the player");
            Assert.IsTrue(rig.Grab.IsHolding, "the first touch on a standing player is a grab, not a graze");
            int removed = health.MaxHealth - health.CurrentHealth;
            Assert.GreaterOrEqual(removed, 3);
            Assert.LessOrEqual(removed, 8, "only the grab's own graze so far");
        }

        // ---- grabs ----

        private GrayboxGame game;
        private PlayerRig rig;
        private OniController oni;
        private ScriptedPlayerInput input;

        /// <summary>One player, one oni (the others off), the first-grab tutorial already spent, the player 1 m in front of the oni.</summary>
        private IEnumerator Arena(bool spendTutorial = true, bool keepOtherOnis = false)
        {
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                if (keepOtherOnis)
                {
                    onis[i].enabled = false;
                }
                else
                {
                    onis[i].gameObject.SetActive(false);
                }
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            if (spendTutorial)
            {
                game.Run.MarkGrabbed();
            }

            // No frame passes before the test acts: left alone the oni would grab by itself.
            Stand(rig, 1f, 0f);
        }

        /// <summary>Puts a player <paramref name="distance"/> metres from the oni (to its side by <paramref name="angle"/> degrees), facing it.</summary>
        private void Stand(PlayerRig who, float distance, float angle)
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * oni.transform.forward;
            // Measured from the physical bodies (the transforms are the interpolated look, up to a step behind, D-061).
            Vector3 at = oni.PhysicalPosition + dir * distance + new Vector3(0f, -0.9f, 0f);
            Teleport(who.Controller, at);
            Vector3 toOni = oni.PhysicalPosition - at;
            toOni.y = 0f;
            who.transform.rotation = Quaternion.LookRotation(toOni.normalized);
            Physics.SyncTransforms();
        }

        private IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds && !done())
            {
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ABeginningGrabCostsAGrazeAndHoldsThePlayer()
        {
            yield return Arena();
            Vector3 where = rig.transform.position;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            int removed = rig.Health.MaxHealth - rig.Health.CurrentHealth;
            Assert.GreaterOrEqual(removed, 3);
            Assert.LessOrEqual(removed, 8);
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreSame(oni, rig.Grab.GrabbedBy);

            input.Current.MoveY = 1f;
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.Grab.IsHolding);
            // The legs push toward the oni (D-061) and the grip is a spring: the player closes in only until the spring pushes
            // back as hard as the legs, F / k with k = reduced mass / GripSeconds^2, so the gap stays within that of the hold distance.
            PlayerController player = rig.Controller;
            float reduced = oni.Body.Mass * player.Body.Mass / (oni.Body.Mass + player.Body.Mass);
            float stretch = player.Body.DriveForce / (reduced / (PlayerGrab.GripSeconds * PlayerGrab.GripSeconds));
            float hold = GrabGeometry.HoldDistance(oni.Body, player.Body);
            Vector3 apart = oni.Rigid.position - player.Rigid.position;
            apart.y = 0f;
            Assert.GreaterOrEqual(apart.magnitude, hold - stretch * 1.15f, "held, not walking: the legs only stretch the spring");
            Assert.LessOrEqual(apart.magnitude, hold + 0.02f);
        }

        [UnityTest]
        public IEnumerator AWallBehindTheOniBracesItsGripLoose()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return null;
            Assert.IsFalse(rig.Grab.OniBraced, "open floor behind the oni");

            // A wall 0.5 m behind the oni, on the side away from the player.
            Vector3 back = oni.transform.position - rig.transform.position;
            back.y = 0f;
            back.Normalize();
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Prop_TestWall";
            wall.transform.position = new Vector3(oni.transform.position.x, rig.transform.position.y + 1f, oni.transform.position.z) + back * 0.55f;
            wall.transform.rotation = Quaternion.LookRotation(back);
            wall.transform.localScale = new Vector3(3f, 3f, 0.2f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.IsTrue(rig.Grab.OniBraced, "the oni's back is against the wall: its grip is halved");
            Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator PushingAwayWithSprintEscapesAndStunsTheOni()
        {
            yield return Arena();
            float stamina = rig.Stamina.Pool.Current;
            rig.Grab.Begin(oni, 0f);
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !rig.Grab.IsBusy, 2.6f);
            Assert.IsFalse(rig.Grab.IsBusy, "away + sprint breaks the grip inside the cap");
            Assert.IsTrue(oni.IsStunned);
            Assert.IsFalse(oni.IsGrabbing);
            Assert.GreaterOrEqual(stamina - rig.Stamina.Pool.Current, 29f, "even a clean escape costs stamina");
        }

        [UnityTest]
        public IEnumerator DoingNothingEndsInAKnockdownAndGettingUp()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            int afterGraze = rig.Health.CurrentHealth;
            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.IsTrue(rig.Grab.IsKnockedDown, "no input: the time cap knocks the player down");
            int lost = afterGraze - rig.Health.CurrentHealth;
            Assert.GreaterOrEqual(lost, 35);
            Assert.LessOrEqual(lost, 65);

            float down = Time.time;
            yield return Until(() => !rig.Grab.IsBusy, FlingRules.DownSeconds + FlingRules.RiseSeconds + 1f);
            Assert.IsFalse(rig.Grab.IsBusy);
            Assert.GreaterOrEqual(Time.time - down, 1.0f, "lying there for a moment first");
            Assert.AreEqual(PlayerStatus.Alive, rig.Status);
            Assert.IsTrue(oni.IsWatching, "the oni is on its guard instead of the player being invulnerable");
            Assert.IsFalse(oni.IsGrabbing);
            Assert.IsFalse(rig.Health.IsInvulnerable);
        }

        [UnityTest]
        public IEnumerator TooTiredWhenGrabbedFails()
        {
            yield return Arena();
            rig.Stamina.Pool.Drain(80f);
            rig.Grab.Begin(oni, 0f);
            yield return Until(() => rig.Status == PlayerStatus.Out, 3.5f);
            Assert.AreEqual(PlayerStatus.Out, rig.Status);
            StringAssert.Contains("被抓時太累", game.Message);
        }

        [UnityTest]
        public IEnumerator TooHurtFails()
        {
            yield return Arena();
            rig.Health.TakeDamage(75, "test");
            rig.Grab.Begin(oni, 0f);
            yield return Until(() => rig.Status == PlayerStatus.Out, 3.5f);
            Assert.AreEqual(PlayerStatus.Out, rig.Status);
            StringAssert.Contains("傷勢太重", game.Message);
        }

        [UnityTest]
        public IEnumerator AFlashlightBreaksTheGripAndUsesACharge()
        {
            yield return Arena();
            rig.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            int charges = rig.Flashlight.BatteryCharges;
            rig.Grab.Begin(oni, 0f);
            int afterGrab = rig.Health.CurrentHealth;
            rig.UseTacticalItem();
            Assert.IsFalse(rig.Grab.IsBusy, "free at once");
            Assert.AreEqual(charges - 1, rig.Flashlight.BatteryCharges);
            Assert.AreEqual(afterGrab - 3, rig.Health.CurrentHealth, "a graze more");
            Assert.IsTrue(oni.IsStunned);
        }

        [UnityTest]
        public IEnumerator UsingANonCaptureItemDoesNothing()
        {
            yield return Arena();
            rig.Inventory.Slots[0] = PickupType.DecoyBeacon;
            rig.Grab.Begin(oni, 0f);
            rig.UseTacticalItem();
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot);

            rig.Inventory.Slots[0] = PickupType.None;
            rig.UseTacticalItem();
            Assert.IsTrue(rig.Grab.IsHolding);
        }

        [UnityTest]
        public IEnumerator AnEmptyFlashlightDoesNotBreakTheGrip()
        {
            yield return Arena();
            rig.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            while (rig.Flashlight.BatteryCharges > 0)
            {
                rig.Flashlight.TryStrobe();
            }

            rig.Grab.Begin(oni, 0f);
            rig.UseTacticalItem();
            Assert.IsTrue(rig.Grab.IsHolding);
            Assert.AreEqual(PickupType.TacticalFlashlight, rig.Inventory.Slot);
        }

        [UnityTest]
        public IEnumerator TheHeldItemDropsOnlyOnAKnockdown()
        {
            yield return Arena();
            rig.Inventory.Slots[0] = PickupType.LockpickKit;
            rig.Inventory.Slots[1] = PickupType.SmokeGrenade;
            rig.Inventory.AddKeyItem(PickupType.BlueKeycard);
            rig.Grab.Begin(oni, 0f);
            yield return Frames(10);
            Assert.AreEqual(PickupType.LockpickKit, rig.Inventory.Slot, "still in hand while only held");

            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            // Measured from where the blow fell: going down face first and rising moves the body a metre or two (2026-11-09).
            Vector3 knockedAt = rig.transform.position;
            yield return Until(() => !rig.Grab.IsBusy, FlingRules.DownSeconds + FlingRules.RiseSeconds + 1f);
            // The knockdown can land the player on one of the map's own pickups (a seeded flashlight, say), so only the lockpick is checked.
            Assert.AreNotEqual(PickupType.LockpickKit, rig.Inventory.Slots[0], "not collected again after the get-up");
            bool dropped = false;
            foreach (PickupItem pickup in Object.FindObjectsOfType<PickupItem>())
            {
                float away = Vector3.Distance(pickup.transform.position, knockedAt);
                if (pickup.Type == PickupType.LockpickKit && away >= 1.9f && away <= 3.0f)
                {
                    dropped = true;
                }
            }

            Assert.IsTrue(dropped, "the lockpick lies 2-3 m away");
            Assert.AreEqual(PickupType.SmokeGrenade, rig.Inventory.Slots[1]);
            Assert.IsTrue(rig.Inventory.HasKeyItem(PickupType.BlueKeycard));
        }

        [UnityTest]
        public IEnumerator AKnockdownLeavesAnInjuryAndAStruggleIsLoud()
        {
            yield return Arena();
            int injuries = rig.Stamina.InjuryCount;
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.2f);
            Assert.AreEqual(1f, rig.Controller.NoiseLevel, "a struggle is loud");
            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.AreEqual(injuries + 1, rig.Stamina.InjuryCount);
        }

        [UnityTest]
        public IEnumerator TheGrabEndsIfTheOniGoesAway()
        {
            yield return Arena();
            Vector3 where = rig.transform.position;
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.1f);
            Object.Destroy(oni.gameObject);
            yield return Frames(3);
            Assert.IsFalse(rig.Grab.IsBusy);

            input.Current.MoveY = 1f;
            yield return Seconds(0.3f);
            // Steering is back (whether a wall is in the way depends on the seed, so the position is not checked).
            Assert.IsTrue(rig.Controller.IsMoving, "free to move again");
        }

        [UnityTest]
        public IEnumerator ResetRoundClearsAGrab()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return Frames(5);
            game.ResetRound();
            Assert.IsFalse(rig.Grab.IsBusy);
            Assert.IsFalse(oni.IsGrabbing);
        }

        [UnityTest]
        public IEnumerator ATeleportAwayLetsGo()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return Frames(3);
            Teleport(rig.Controller, rig.transform.position + new Vector3(12f, 0f, 0f));
            yield return Frames(3);
            Assert.IsFalse(rig.Grab.IsBusy, "a player moved far from the oni is not held any more");
            Assert.IsFalse(oni.IsGrabbing);
        }

        [UnityTest]
        public IEnumerator ASpikeDeathMidGrabEndsItCleanly()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return Frames(5);
            rig.Health.TakeDamage(100, "spikes");
            Assert.AreEqual(PlayerStatus.Out, rig.Status);
            Assert.IsFalse(rig.Grab.IsBusy);
            Assert.IsFalse(oni.IsGrabbing);
        }

        [UnityTest]
        public IEnumerator TheFirstGrabOfARunCannotFail()
        {
            yield return Arena(false);
            Assert.IsFalse(game.Run.HasBeenGrabbed);
            rig.Stamina.Pool.Drain(90f);
            rig.Grab.Begin(oni, 0f);
            Assert.IsTrue(game.Run.HasBeenGrabbed);
            Assert.IsTrue(rig.Grab.HasHint, "the first grab says how to get out");
            StringAssert.Contains("往反方向推", rig.Grab.Hint);

            yield return Until(() => rig.Grab.IsKnockedDown, 3.5f);
            Assert.IsTrue(rig.Grab.IsKnockedDown, "a lesson still ends in a knockdown");
            yield return Until(() => !rig.Grab.IsBusy, FlingRules.DownSeconds + FlingRules.RiseSeconds + 1f);
            Assert.AreEqual(PlayerStatus.Alive, rig.Status, "stamina 10 would fail a real grab; the first one gets up");
            Assert.Greater(rig.Health.CurrentHealth, 50, "and hurts half as much");

            // The second grab is a real one (after the one-second guard that follows getting up).
            yield return Seconds(1.1f);
            rig.Stamina.Pool.Drain(100f);
            Stand(rig, 1f, 0f);
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.IsFalse(rig.Grab.HasHint && rig.Grab.Hint != PlayerGrab.FirstGrabHint);
            yield return Until(() => rig.Status == PlayerStatus.Out, 4f);
            Assert.AreEqual(PlayerStatus.Out, rig.Status);
        }

        [UnityTest]
        public IEnumerator TheLooseMomentIsMarkedOncePerCycle()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            yield return Until(() => rig.Grab.Struggle == null || rig.Grab.Struggle.Elapsed >= 2.0f, 3f);
            Assert.AreEqual(2, rig.Grab.LooseCues, "a loose moment near 0.45 s and 1.35 s");
        }

        [UnityTest]
        public IEnumerator ATiredPlayerIsToldSo()
        {
            yield return Arena();
            rig.Stamina.Pool.Drain(80f);
            rig.Grab.Begin(oni, 0f);
            Assert.IsTrue(rig.Grab.TooTired);
            rig.Grab.Clear();
            Assert.IsFalse(rig.Grab.TooTired);
        }

        // ---- the oni's side ----

        [UnityTest]
        public IEnumerator AnOniCloseInFrontGrabsInsteadOfHitting()
        {
            yield return Arena();
            yield return Until(() => rig.Grab.IsHolding, 5f);
            Assert.IsTrue(rig.Grab.IsHolding, "a touch up close is a grab");
            Assert.AreSame(oni, rig.Grab.GrabbedBy);
            Assert.IsTrue(oni.IsGrabbing);
            Assert.AreSame(rig, oni.Holding);
        }

        [UnityTest]
        public IEnumerator AHoldingOniStaysPut()
        {
            yield return Arena();
            rig.Grab.Begin(oni, 0f);
            Vector3 where = oni.transform.position;
            yield return Seconds(1f);
            Assert.Less(Vector3.Distance(where, oni.transform.position), 0.05f);
        }

        [UnityTest]
        public IEnumerator AnOniHoldsOnlyOnePlayer()
        {
            yield return Load(2);
            game = GrayboxGame.Instance;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            game.Run.MarkGrabbed();
            input = new ScriptedPlayerInput();
            a.Controller.InputSource = input;
            Stand(a, 1f, 0f);
            Stand(b, 1f, 90f);
            Assert.IsTrue(a.Grab.Begin(oni, 0f));

            int hp = b.Health.CurrentHealth;
            yield return Seconds(1f);
            Assert.AreEqual(hp, b.Health.CurrentHealth, "the oni holding A does not touch B");
            Assert.IsFalse(b.Grab.IsBusy);
            Assert.IsFalse(b.Grab.Begin(oni, 0f), "an oni holding someone grabs nobody else");

            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !a.Grab.IsBusy, 3f);
            Assert.IsFalse(a.Grab.IsBusy);
            // A is out of the way; B stays where this oni's hands close (it may chase on) until it is taken. Farther than
            // the hold distance is only a graze.
            Teleport(a.Controller, a.transform.position + new Vector3(0f, 0f, 14f));
            // A few centimetres inside the hold distance: exactly on it, where the rigid oni has settled (D-061) decides
            // between a grab and a graze.
            float hold = GrabGeometry.HoldDistance(oni.Body, b.Controller.Body) - 0.05f;
            float until = Time.time + 6f;
            while (Time.time < until && !b.Grab.IsHolding)
            {
                Stand(b, hold, 90f);
                yield return null;
            }

            Assert.IsTrue(b.Grab.IsHolding, "after A is free B can be grabbed");
        }

        [UnityTest]
        public IEnumerator ASecondOniCannotGrabABusyPlayer()
        {
            yield return Arena(true, true);
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            Assert.GreaterOrEqual(onis.Length, 2, "the maze spawns two onis");
            OniController other = onis[0] == oni ? onis[1] : onis[0];
            other.enabled = true;
            other.transform.position = oni.transform.position + oni.transform.right * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            Assert.IsFalse(rig.Grab.Begin(other, 0f), "already held");
            yield return Seconds(1.5f);
            Assert.IsTrue(oni.IsGrabbing);
            Assert.IsFalse(other.IsGrabbing);
        }

        [UnityTest]
        public IEnumerator TheHeavyOniHoldingAPlayerStaysOutOfTheirView()
        {
            // The heavy model's attack swing reached 1.17 m forward at eye height against a 1.0 m hold, straight through the view.
            GrayboxBootstrap.ArchetypesEnabled = true;
            try
            {
                yield return Load(1);
            }
            finally
            {
                GrayboxBootstrap.ArchetypesEnabled = false;
            }

            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            PlayerRig held = game.Players[0];
            held.Controller.InputSource = new ScriptedPlayerInput();
            OniController breaker = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each.Archetype == OniArchetype.Breaker && each.GetComponentInChildren<HeavyOniCharacterView>() != null)
                {
                    breaker = each;
                }
                else
                {
                    each.enabled = false;
                }
            }

            if (breaker == null)
            {
                Assert.Ignore("no heavy oni model in this scene");
            }

            // Without a rendering camera (batch mode) the model's Animator would cull and never play the swing.
            foreach (Animator animator in breaker.GetComponentsInChildren<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Vector3 ahead = breaker.transform.forward;
            Teleport(held.Controller, breaker.transform.position + ahead * 1.0f + new Vector3(0f, -0.9f, 0f));
            held.transform.rotation = Quaternion.LookRotation(-ahead);
            Physics.SyncTransforms();
            Assert.IsTrue(held.Grab.Begin(breaker, 0f));
            float start = Time.time;
            float closest = 99f;
            Mesh baked = new Mesh();
            while (Time.time - start < 2f && held.Grab.IsHolding)
            {
                yield return null;
                Vector3 eye = held.Camera.transform.position;
                foreach (SkinnedMeshRenderer skin in breaker.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked, true);
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    foreach (Vector3 vertex in baked.vertices)
                    {
                        closest = Mathf.Min(closest, Vector3.Distance(toWorld.MultiplyPoint3x4(vertex), eye));
                    }
                }
            }

            Object.Destroy(baked);
            Debug.Log("Heavy oni closest to the held player's eye: " + closest.ToString("F2") + " m");
            Assert.Greater(closest, 0.2f, "the heavy oni's body never comes within 0.2 m of the held player's eye");
        }
    }
}
