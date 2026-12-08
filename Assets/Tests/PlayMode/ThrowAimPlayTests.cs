using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class ThrowAimPlayTests
    {
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
        }

        private IEnumerator Setup(PickupType item)
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            rig = GrayboxGame.Instance.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            rig.Inventory.Slot = item;
            yield return null;
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        /// <summary>Looks this many degrees down (negative = up). The cursor is not locked in a test run, so the controller leaves the camera pose alone.</summary>
        private IEnumerator Pitch(float degreesDown)
        {
            rig.Camera.transform.localEulerAngles = new Vector3(degreesDown, 0f, 0f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ATapThrowsAtOnce()
        {
            yield return Setup(PickupType.DecoyBeacon);
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Vector3 forward = rig.Camera.transform.forward;

            // Press and release inside one frame: an edge with no level.
            input.Current.UseItem = true;
            yield return null;

            Assert.NotNull(Object.FindObjectOfType<ThrowableCanister>(), "the canister is in the air");
            Assert.AreEqual(PickupType.None, rig.Inventory.Slot, "the item is spent");
            Assert.IsFalse(rig.ThrowAim.IsAiming);
            Vector3 expected = forward * 13f + Vector3.up * 3.2f;
            Assert.Less((rig.ThrowAim.LastVelocity - expected).magnitude, 0.05f, "the old fixed throw");
        }

        [UnityTest]
        public IEnumerator AThrowOnTheMoveCarriesTheThrowersSpeedAndTheArcShowsIt()
        {
            yield return Setup(PickupType.DecoyBeacon);
            Vector3 right = rig.Camera.transform.right;

            // Strafing right while aiming: the drawn arc bends the same way.
            input.Current.MoveX = 1f;
            input.Current.UseItemHeld = true;
            yield return Seconds(0.6f);
            Vector3 carried = rig.Controller.PlanarVelocity;
            Assert.Greater(Vector3.Dot(carried, right), 1f, "moving sideways");
            Assert.GreaterOrEqual(rig.ThrowAim.ArcPoints.Count, 2);
            Vector3 drawn = rig.ThrowAim.ArcPoints[rig.ThrowAim.ArcPoints.Count - 1] - rig.ThrowAim.ArcPoints[0];
            Assert.Greater(Vector3.Dot(drawn, right), 0.3f, "the arc leans with the run");

            // Released while still moving: the throw is the aimed one plus the runner's own velocity.
            input.Current.UseItemHeld = false;
            yield return null;
            Vector3 aimed = rig.ThrowAim.LastVelocity - rig.Controller.PlanarVelocity;
            Assert.Greater(Vector3.Dot(rig.ThrowAim.LastVelocity, right), 1f, "the runner's speed is in the throw");
            Assert.Less(Mathf.Abs(Vector3.Dot(aimed, right)), 0.5f, "beyond the run, the throw goes where the camera looks");
            Assert.NotNull(Object.FindObjectOfType<ThrowableCanister>());
        }

        [UnityTest]
        public IEnumerator HoldingShowsAnArcAndThrowsFarther()
        {
            yield return Setup(PickupType.DecoyBeacon);

            // Held while looking level: the arc is drawn and nothing is spent or thrown until the release.
            input.Current.UseItemHeld = true;
            yield return Seconds(1.2f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            Assert.GreaterOrEqual(rig.ThrowAim.HeldSeconds, 0.9f);
            Assert.GreaterOrEqual(rig.ThrowAim.ArcPoints.Count, 10, "an arc is drawn");
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot, "nothing is spent while aiming");
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>(), "nothing is thrown while aiming");
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsFalse(rig.ThrowAim.IsAiming);
            Assert.AreEqual(0, rig.ThrowAim.ArcPoints.Count, "the arc is gone");
            Assert.IsNotNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.Greater(rig.ThrowAim.LastVelocity.magnitude, 14f);
            Object.Destroy(Object.FindObjectOfType<ThrowableCanister>().gameObject);

            // Looking steeply down so the floor, not a wall, ends both throws: a full charge lands farther than a tap.
            yield return Pitch(30f);
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return null;
            input.Current.UseItem = true;
            yield return null;
            ThrowableCanister tap = Object.FindObjectOfType<ThrowableCanister>();
            Assert.NotNull(tap);
            yield return Seconds(1.5f);
            float tapRange = Vector3.ProjectOnPlane(tap.ImpactPoint - rig.Camera.transform.position, Vector3.up).magnitude;
            Object.Destroy(tap.gameObject);
            yield return null;

            rig.Inventory.Slot = PickupType.DecoyBeacon;
            input.Current.UseItemHeld = true;
            yield return Seconds(1.5f);
            input.Current.UseItemHeld = false;
            yield return null;
            Vector3 full = rig.Camera.transform.forward * 16f + Vector3.up * ThrowRules.Lift(16f, ThrowAim.Tuning);
            Assert.Less((rig.ThrowAim.LastVelocity - full).magnitude, 0.05f, "full charge");
            ThrowableCanister charged = Object.FindObjectOfType<ThrowableCanister>();
            Assert.NotNull(charged);
            yield return Seconds(1.5f);
            float chargedRange = Vector3.ProjectOnPlane(charged.ImpactPoint - rig.Camera.transform.position, Vector3.up).magnitude;
            Assert.Greater(chargedRange, tapRange + 0.1f, "charged " + chargedRange.ToString("0.00") + " m, tap " + tapRange.ToString("0.00") + " m");
        }

        [UnityTest]
        public IEnumerator SmokeIsThrownAndBloomsWhereItLands()
        {
            yield return Setup(PickupType.SmokeGrenade);
            yield return Pitch(-5f);
            Vector3 start = rig.transform.position;

            input.Current.UseItem = true;
            yield return null;
            ThrowableCanister can = Object.FindObjectOfType<ThrowableCanister>();
            Assert.NotNull(can, "thrown, not dropped at the feet");
            Assert.AreEqual(0, SmokeCloud.ActiveClouds.Count, "no cloud in the air");

            Vector3 rest = can.transform.position;
            float until = Time.time + 6f;
            while (can != null && Time.time < until)
            {
                rest = can.transform.position;
                yield return null;
            }

            Assert.AreEqual(1, SmokeCloud.ActiveClouds.Count, "the canister burst into a cloud");
            Vector3 cloud = SmokeCloud.ActiveClouds[0].transform.position;
            Assert.Less(Vector3.Distance(cloud, rest), 1f, "the cloud starts where the canister settled");
            Assert.Greater(Vector3.ProjectOnPlane(cloud - start, Vector3.up).magnitude, 3f, "well away from the player");
        }

        [UnityTest]
        public IEnumerator ReleasingAfterTheItemChangedThrowsNothing()
        {
            yield return Setup(PickupType.DecoyBeacon);
            rig.Inventory.HasBackpack = true;

            // The slot is swapped away mid-aim.
            input.Current.UseItemHeld = true;
            yield return Seconds(0.5f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            rig.Inventory.SelectSlot(1);
            yield return null;
            Assert.IsFalse(rig.ThrowAim.IsAiming, "the aim ends with the item");
            Assert.AreEqual(0, rig.ThrowAim.ArcPoints.Count);
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slots[0], "not spent");

            // The item is used up mid-aim.
            rig.Inventory.SelectSlot(0);
            yield return null;
            input.Current.UseItemHeld = true;
            yield return Seconds(0.4f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            rig.Inventory.Slot = PickupType.None;
            yield return null;
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.IsFalse(rig.ThrowAim.IsAiming);

            // Swapped to a different throwable and back to nothing new: holding on does not start a fresh aim.
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            rig.Inventory.Slots[1] = PickupType.SmokeGrenade;
            input.Current.UseItemHeld = true;
            yield return Seconds(0.3f);
            rig.Inventory.SelectSlot(1);
            yield return Seconds(0.3f);
            Assert.IsFalse(rig.ThrowAim.IsAiming, "still holding after the swap, but the aim was lost");
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.AreEqual(PickupType.SmokeGrenade, rig.Inventory.Slots[1]);
        }

        [UnityTest]
        public IEnumerator AimingWhileGrabbedIsImpossible()
        {
            yield return Setup(PickupType.DecoyBeacon);
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + Vector3.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));

            input.Current.UseItemHeld = true;
            yield return Seconds(0.5f);
            Assert.IsFalse(rig.ThrowAim.IsAiming);
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot);

            // Grabbed while already aiming: the aim is dropped and the release throws nothing.
            yield return Setup(PickupType.DecoyBeacon);
            GrayboxGame.Instance.Run.MarkGrabbed();
            oni = Object.FindObjectOfType<OniController>();
            input.Current.UseItemHeld = true;
            yield return Seconds(0.3f);
            Assert.IsTrue(rig.ThrowAim.IsAiming);
            oni.enabled = true;
            oni.transform.position = rig.transform.position + Vector3.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return null;
            Assert.IsFalse(rig.ThrowAim.IsAiming);
            input.Current.UseItemHeld = false;
            yield return null;
            Assert.IsNull(Object.FindObjectOfType<ThrowableCanister>());
            Assert.AreEqual(PickupType.DecoyBeacon, rig.Inventory.Slot);
        }

        [UnityTest]
        public IEnumerator AnInjectorStillWorksOnPress()
        {
            yield return Setup(PickupType.MedicalInjector);
            rig.Health.TakeDamage(30, "test");
            int before = rig.Health.CurrentHealth;

            input.Current.UseItem = true;
            input.Current.UseItemHeld = true;
            yield return null;
            input.Current.UseItemHeld = false;
            yield return null;

            Assert.AreEqual(PickupType.None, rig.Inventory.Slot, "used on the press");
            Assert.Greater(rig.Health.CurrentHealth, before);
            Assert.IsFalse(rig.ThrowAim.IsAiming);
        }
    }
}
