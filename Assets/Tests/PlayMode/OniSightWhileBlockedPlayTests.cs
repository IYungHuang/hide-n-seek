using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// An oni up against something it presses into keeps looking the way it faces: the shoving of a contact (a body sliding a few tenths of a
    /// metre a second along the face) is not travel. Its sight followed that jitter as a side step (above 0.08 m/s, more sideways than ahead)
    /// and it lost the player in front of it (2026-11-25: up against a knee-high wall, blind 599 of 602 blocked frames).
    /// </summary>
    public class OniSightWhileBlockedPlayTests : GrabArenaTests
    {
        [UnityTest]
        public IEnumerator AnOniPressedAgainstALowWallKeepsSeeingThePlayerBeyondIt()
        {
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null)
                {
                    oni = each;
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Room room = game.Map.Nearest(game.SpawnPosition);
            Vector3 ahead = Vector3.forward;
            Vector3 from = room.Center - ahead * 3f;
            oni.HoldOff(600f);
            oni.transform.rotation = Quaternion.LookRotation(ahead);
            oni.MoveTo(new Vector3(from.x, room.Center.y + oni.CurrentHeight * 0.5f + 0.02f, from.z));
            Vector3 to = room.Center + ahead * 3f;
            Teleport(rig.Controller, new Vector3(to.x, room.Center.y + 0.05f, to.z));
            rig.Controller.Frozen = true;

            // Knee-high, so the eyes see over it; not a prop, so the grid does not know of it and the oni runs straight into it.
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "UnfiledWall";
            wall.transform.SetPositionAndRotation(room.Center + Vector3.up * 0.5f, Quaternion.identity);
            wall.transform.localScale = new Vector3(3.2f, 1f, 0.3f);
            Physics.SyncTransforms();

            System.Reflection.FieldInfo sees = typeof(OniController).GetField("canSeePlayer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int blocked = 0, blind = 0, sideways = 0;
            float worstOff = 0f;
            float begun = Time.time;
            while (Time.time - begun < 6f)
            {
                yield return new WaitForFixedUpdate();
                Vector3 toWall = room.Center - oni.PhysicalPosition;
                toWall.y = 0f;
                // Up against the wall: its front within a hand of the face, pressing on, getting nowhere.
                bool atWall = Vector3.Dot(toWall, ahead) < 1.0f && oni.PlanarVelocity.magnitude < 0.6f && oni.LastIntent.PursueDirect;
                if (!atWall)
                {
                    continue;
                }

                blocked++;
                blind += (bool)sees.GetValue(oni) ? 0 : 1;
                sideways += oni.IsSideStepping ? 1 : 0;
                Vector3 face = oni.transform.forward;
                face.y = 0f;
                worstOff = Mathf.Max(worstOff, Vector3.Angle(oni.SightDirection, face));
            }

            Object.Destroy(wall);
            Debug.Log($"SIGHTBLOCKED blocked steps {blocked} blind {blind} side-stepping {sideways} widest sight off the facing {worstOff:F0} deg");
            Assert.Greater(blocked, 50, "setup: it spends a while up against the wall, chasing");
            Assert.Less(blind, blocked / 10, "it keeps seeing the player while up against the wall");
            Assert.Less(worstOff, 30f, "its sight stays with its facing");
        }
    }
}
