using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Wind and dust tell a door onto the abyss from a door onto a room, whatever the light.</summary>
    public class AbyssDraftPlayTests : GrabArenaTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        [TearDown]
        public void DraftTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
        }

        private IEnumerator OnFloorOne()
        {
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 41UL;
            yield return Load(1);
            GrayboxBootstrap.PropsEnabled = false;
            game = GrayboxGame.Instance;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
        }

        private IEnumerator StandBefore(Door door, float distance)
        {
            Room room = door.GetComponentInParent<Room>();
            Vector3 outward = door.Midpoint - room.Center;
            outward.y = 0f;
            outward.Normalize();
            Vector3 at = door.Midpoint - outward * distance;
            rig.Controller.MoveTo(new Vector3(at.x, 0.1f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        [UnityTest]
        public IEnumerator ADoorOntoTheAbyssDrawsAndAPeekDrawsHarder()
        {
            yield return OnFloorOne();
            Door door = game.Map.Doors.First(d => d.FacesNothing && d.Kind == DoorKind.StandardSwing);
            AbyssDraft draft = door.GetComponent<AbyssDraft>();
            yield return StandBefore(door, 1f);
            Assert.IsTrue(draft.IsDrawing);
            Assert.AreEqual(AbyssDraftRules.ShutStrength, draft.Strength, 0.03f, "shut, a little comes through");

            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(1.2f);
            Assert.Greater(draft.Strength, 0.9f, "the crack lets it all through");
            Assert.Greater(draft.DustPerSecond, 0f, "dust hangs outside");
        }

        [UnityTest]
        public IEnumerator ADoorOntoARoomDoesNotDraw()
        {
            yield return OnFloorOne();
            Door door = game.Map.Doors.First(d => !d.FacesNothing && d.Kind == DoorKind.StandardSwing);
            AbyssDraft draft = door.GetComponent<AbyssDraft>();
            yield return StandBefore(door, 1f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(1.2f);
            Assert.Greater(Mathf.Abs(door.Angle), 15f, "setup: the door is ajar");
            Assert.IsFalse(draft.IsDrawing);
            Assert.AreEqual(0f, draft.Strength);
        }

        [UnityTest]
        public IEnumerator FarFromEveryPlayerItIsStill()
        {
            yield return OnFloorOne();
            Door door = game.Map.Doors.First(d => d.FacesNothing && d.Kind == DoorKind.StandardSwing);
            AbyssDraft draft = door.GetComponent<AbyssDraft>();
            Vector3 outward = (door.Midpoint - door.GetComponentInParent<Room>().Center).normalized;
            rig.Controller.Frozen = true;
            rig.Controller.MoveTo(door.Midpoint + outward * AbyssDraft.ActiveDistance * 1.5f + Vector3.up * 3f);
            yield return null;
            yield return null;
            Assert.IsFalse(draft.IsDrawing);
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }
    }
}
