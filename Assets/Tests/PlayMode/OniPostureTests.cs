using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniPostureTests
    {
        private PlayerController player;
        private PlayerHealth health;
        private ScriptedPlayerInput input;
        private OniController oni;
        private RoomMap map;
        private Room room;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            oni = onis[0];
            oni.enabled = false;
            player = Object.FindObjectOfType<PlayerController>();
            health = player.GetComponent<PlayerHealth>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            room = map.Nearest(player.transform.position);
            Time.captureFramerate = 60;

            player.Teleport(room.Center + Vector3.up * 0.1f);
            player.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return Frames(30);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>Puts the oni at a spot in the room (its usual standing height) facing the player, and lets it run.</summary>
        private void PlaceOni(Vector3 offset, bool run = true)
        {
            Vector3 spot = room.Center + offset;
            spot.y = room.Center.y + 1f;
            oni.MoveTo(spot);
            Vector3 toPlayer = player.transform.position - spot;
            toPlayer.y = 0f;
            oni.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            Physics.SyncTransforms();
            oni.enabled = run;
        }

        private IEnumerator Crouch()
        {
            input.Current.Crouch = true;
            yield return Frames(30);
            Assert.AreEqual(1.1f, player.CurrentHeight, 0.02f);
        }

        private float FlatDistance()
        {
            Vector3 d = oni.transform.position - player.transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private bool OniTouchesProp()
        {
            Vector3 position = oni.transform.position;
            float radius = oni.Body.Radius * 0.9f;
            float half = Mathf.Max(0f, oni.CurrentHeight * 0.5f - radius);
            foreach (Collider hit in Physics.OverlapCapsule(position - Vector3.up * half, position + Vector3.up * half, radius))
            {
                if (hit.name.StartsWith("Prop_"))
                {
                    return true;
                }
            }

            return false;
        }

        [UnityTest]
        public IEnumerator OniSteersAroundCrate()
        {
            yield return Setup();
            player.Teleport(room.Center + new Vector3(0f, 0.1f, 3f));
            yield return Frames(20);
            GrayboxProps.Spawn(PropKind.Crate, room.Center, false, map, null);
            PlaceOni(new Vector3(0f, 0f, -3f));

            bool reached = false;
            for (int i = 0; i < 360 && !reached; i++)
            {
                yield return null;
                Assert.IsFalse(OniTouchesProp(), "frame " + i + ": pushed into the crate");
                reached = FlatDistance() <= 1.5f;
            }

            Assert.IsTrue(reached, "goes around the crate to the player within 6 s");
        }

        [UnityTest]
        public IEnumerator StandingOniCatchesCrouchedPlayer()
        {
            yield return Setup();
            yield return Crouch();
            PlaceOni(new Vector3(0f, 0f, -1f));
            int before = health.CurrentHealth;

            for (int i = 0; i < 60 && health.CurrentHealth == before; i++)
            {
                yield return null;
            }

            Assert.Less(health.CurrentHealth, before, "crouching hides from sight, not from a grab");
        }

        [UnityTest]
        public IEnumerator SlidingPastStandingOniIsNotCaught()
        {
            yield return Setup();
            Vector3 start = room.Center + new Vector3(0f, 0.1f, -6f);
            player.Teleport(start);
            Physics.SyncTransforms();
            yield return Frames(30);
            PlaceOni(new Vector3(0.9f, 0f, 0f), false);

            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            // Full sprint, then drop into the slide 2.3 m before the oni (low before it is in reach): the fast slide the spec means.
            for (int i = 0; i < 180 && player.transform.position.z < room.Center.z - 2.3f; i++)
            {
                yield return null;
            }

            input.Current.Crouch = true;
            yield return null;
            Assert.IsTrue(player.IsSliding);
            oni.enabled = true;
            int before = health.CurrentHealth;
            float nearest = float.MaxValue;
            while (player.IsSliding)
            {
                nearest = Mathf.Min(nearest, FlatDistance());
                Assert.AreEqual(before, health.CurrentHealth, $"caught while sliding (oni height {oni.CurrentHeight:F2}, player {player.CurrentHeight:F2})");
                yield return null;
            }

            Assert.Less(nearest, oni.Body.CatchReach, "the slide really went within reach");
        }

        [UnityTest]
        public IEnumerator CrouchedOniCreepsSlowerThanACrouchedPlayer()
        {
            yield return Setup();
            // The 1.2 m passage is narrower than the standard oni's shoulder plates (1.34 m, D-061): the oni that crawls in is a Stalker body.
            oni.ApplyArchetype(OniArchetype.Stalker);
            // Crouched inside the passage, so the crawl is the way to the player. A teleport stands the body up, so it comes first: into
            // the finished passage a standing body was pushed out of the far end, where the oni may as well walk round to it.
            player.Teleport(room.Center + new Vector3(0f, 0.02f, 0.9f));
            Physics.SyncTransforms();
            yield return Crouch();
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, false, map, null);
            Physics.SyncTransforms();
            yield return Frames(5);
            PlaceOni(new Vector3(0f, 0f, -6f));
            int before = health.CurrentHealth;

            float fastest = 0f;
            bool measured = false;
            for (int i = 0; i < 480 && health.CurrentHealth == before; i++)
            {
                yield return null;
                if (oni.CurrentHeight <= 1.15f)
                {
                    measured = true;
                    Vector3 planar = oni.PlanarVelocity;
                    fastest = Mathf.Max(fastest, new Vector2(planar.x, planar.z).magnitude);
                }
            }

            Assert.IsTrue(measured, "it crouched for the passage");
            Assert.LessOrEqual(fastest, 1.05f, "a crouched oni creeps at no more than 1 m/s");
            Assert.Less(fastest, player.CrouchSpeed, "slower than a crouching player");
        }

        [UnityTest]
        public IEnumerator OniCrouchesIntoPassageAndCatches()
        {
            yield return Setup();
            // The 1.2 m passage is narrower than the standard oni's shoulder plates (1.34 m, D-061): the oni that crawls in is a Stalker body.
            oni.ApplyArchetype(OniArchetype.Stalker);
            yield return Crouch();
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, false, map, null);
            PlaceOni(new Vector3(0f, 0f, -6f));
            int before = health.CurrentHealth;

            float lowest = oni.CurrentHeight;
            int postureChanges = 0;
            Posture last = oni.PostureState.Target;
            for (int i = 0; i < 480 && health.CurrentHealth == before; i++)
            {
                yield return null;
                lowest = Mathf.Min(lowest, oni.CurrentHeight);
                if (oni.PostureState.Target != last)
                {
                    postureChanges++;
                    last = oni.PostureState.Target;
                }

                Assert.IsFalse(OniTouchesProp(), $"frame {i}: the oni ran into the passage (height {oni.CurrentHeight:F2})");
            }

            Assert.LessOrEqual(lowest, 1.15f, "it crouched");
            Assert.Less(health.CurrentHealth, before, "and caught the player inside within 8 s");
            Assert.LessOrEqual(postureChanges, 3, "no flicker between standing and crouching");
        }

        [UnityTest]
        public IEnumerator TooBigOniStaysOutOfPassage()
        {
            yield return Setup();
            yield return Crouch();
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, false, map, null);
            oni.Body.Radius = 0.7f;
            oni.ApplyBody();
            PlaceOni(new Vector3(0f, 0f, -6f));
            int before = health.CurrentHealth;

            for (int i = 0; i < 360; i++)
            {
                yield return null;
                Assert.IsFalse(OniTouchesProp(), "frame " + i + ": too wide, yet it pushed into the passage");
                Assert.IsFalse(oni.LastIntent.Hold, "it never just stands guard here");
            }

            Assert.AreEqual(before, health.CurrentHealth, "walls between them: no catch");
            Assert.Less(FlatDistance(), 3f, "it waits as close as it fits");
        }
    }
}
