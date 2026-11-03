using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The heavy onis walk up to a doorway and through it instead of running into the wall beside it (the user's pick, 2026-11-02,
    /// "改成先對準門口"). Before, an oni headed for the next room's centre: its wide body met the wall beside the door, slid along
    /// it still facing the wall, and the legs played a fast side step (the body moved about 70 degrees off its facing). Each oni
    /// patrols on its own brain with the player out of reach; the share of its moving time spent side-stepping is the symptom.
    /// </summary>
    public class OniDoorApproachPlayTests : GrabArenaTests
    {
        [TearDown]
        public void ApproachTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator APatrollingHeavyOniWalksThroughDoorsWithoutSlidingAlongWalls([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind)
        {
            GrayboxBootstrap.ArchetypesEnabled = kind == OniArchetype.Breaker;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && each.Archetype == kind)
                {
                    oni = each;
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Assert.IsNotNull(oni, "an oni of " + kind);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            rig.Controller.MoveTo(rig.Controller.transform.position + Vector3.up * 30f);
            rig.Controller.Rigid.isKinematic = true;
            oni.HoldOff(600f);

            // Real time: steering runs per frame, and a sped-up clock under a loaded full run coarsened it (9 % once, 2-3 % alone).
            float moving = 0f, shuffling = 0f, end = Time.time + 45f;
            int rooms = 0;
            Room last = oni.CurrentRoom;
            while (Time.time < end)
            {
                yield return null;
                float dt = Time.deltaTime;
                float speed = new Vector2(oni.Rigid.linearVelocity.x, oni.Rigid.linearVelocity.z).magnitude;
                if (speed > 0.3f)
                {
                    moving += dt;
                    if (oni.IsSideStepping && !oni.IsPushingDoor)
                    {
                        shuffling += dt;
                    }
                }

                if (oni.CurrentRoom != last && oni.CurrentRoom != null)
                {
                    rooms++;
                    last = oni.CurrentRoom;
                }
            }

            float share = moving > 0f ? shuffling / moving : 0f;
            Debug.Log($"DOORAPPROACH {kind}: moving {moving:F1} s, side-stepping while moving and not pushing a door {shuffling:F1} s ({share * 100f:F1} %), rooms entered {rooms}");
            Assert.Greater(rooms, 1, "it patrols through doors");
            // A leaf pushing the body aside while it pushes the door is contact, not a wall slide, so those frames are not counted.
            // Before the change 13 % (Standard) and 24 % (Breaker) side-stepped in all; after, what is left is a turn the velocity
            // has not caught up with yet.
            Assert.Less(share, 0.08f, "it walks, it does not shuffle sideways along walls");
        }
    }
}
