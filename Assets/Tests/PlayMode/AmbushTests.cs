using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class AmbushTests
    {
        private OniController[] onis;
        private PlayerController player;
        private GrayboxGame game;
        private RoomMap map;

        /// <summary>
        /// The world with no evidence at all for <paramref name="lone"/> oni: the player far outside the maze, and the other onis switched
        /// off, because an ally's door is heard like any door (the user's pick, 2026-11-03) and would restart the clock.
        /// </summary>
        private IEnumerator LoneSetup()
        {
            yield return Setup();
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            onis = new[] { onis[0] };
        }

        private IEnumerator Setup()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            onis = Object.FindObjectsOfType<OniController>();
            player = Object.FindObjectOfType<PlayerController>();
            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;

            // The player is far outside the maze: silent, out of sight, no spike noise. The onis get no evidence at all.
            Object.FindObjectOfType<PlayerPressure>().SafeSeconds = 1000000f;
            Object.FindObjectOfType<PlayerHealth>().MaxHealth = 999;
            Object.FindObjectOfType<PlayerHealth>().ResetHealth();
            player.InputSource = new ScriptedPlayerInput();
            player.Teleport(new Vector3(1000f, 0.1f, 1000f));
            Time.captureFramerate = 60;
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

        private OniController Holder() => onis.FirstOrDefault(o => o.IsHolding);

        private IEnumerator WaitForHold(float maxSeconds)
        {
            float start = Time.time;
            while (Holder() == null && Time.time - start < maxSeconds)
            {
                // Each oni keeps its own no-evidence clock, so two may stand at doors at once (D-043).
                yield return null;
            }
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator AfterTwentyFourSecondsWithNoEvidenceOneOniStandsAtADoor()
        {
            yield return LoneSetup();
            float begun = Time.time;
            yield return WaitForHold(60f);

            OniController holder = Holder();
            Assert.NotNull(holder, "an oni should have settled into an ambush");
            // Each oni's clock starts at its share of the period (OniIntel.StaggeredStart), so the first ambush comes after the rest of it.
            float after = holder.Intel.Tuning.AmbushAfterSeconds - holder.Intel.ClockStart;
            Assert.GreaterOrEqual(Time.time - begun, after - 1f, "not before its own clock has run the 24 s of finding nothing");

            // Entering the room starts it; the oni may still have to walk to the spot beside the door.
            float walking = Time.time;
            while (!holder.IsAtAmbushSpot && Time.time - walking < 10f)
            {
                yield return null;
            }

            Assert.IsTrue(holder.IsAtAmbushSpot, "it reaches the spot");
            yield return Frames(60);
            Assert.AreEqual(OniState.Ambush, holder.State);
            Assert.IsTrue(holder.IsHolding);

            Vector3 roomCenter = map.Get(holder.LastIntent.AmbushRoom).Center;
            Vector3 watchCenter = map.Get(holder.LastIntent.AmbushWatch).Center;
            Vector3 doorMid = (roomCenter + watchCenter) * 0.5f;
            Vector3 flat = new Vector3(holder.transform.position.x, 0f, holder.transform.position.z);
            Assert.That(Vector3.Distance(flat, new Vector3(doorMid.x, 0f, doorMid.z)), Is.InRange(1.1f, 2.2f), "stands just inside the door");

            Vector3 toDoor = doorMid - holder.transform.position;
            toDoor.y = 0f;
            Assert.Greater(Vector3.Dot(holder.transform.forward, toDoor.normalized), 0.85f, "and faces it");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator TheAmbushEndsAndTheOniGoesBackToSearching()
        {
            yield return LoneSetup();
            yield return WaitForHold(60f);
            OniController holder = Holder();
            Assert.NotNull(holder);

            // Walking to the spot beside the door is not part of the waiting; the six seconds count from arrival.
            float walking = Time.time;
            while (!holder.IsAtAmbushSpot && Time.time - walking < 12f)
            {
                yield return null;
            }

            Assert.IsTrue(holder.IsAtAmbushSpot, "it reaches the spot");

            float start = Time.time;
            while (holder.State == OniState.Ambush && Time.time - start < 20f)
            {
                yield return null;
            }

            Assert.AreNotEqual(OniState.Ambush, holder.State, "the ambush is short");
            Assert.That(Time.time - start, Is.InRange(5f, 7.5f), "about six seconds of waiting once in position");
        }

        /// <summary>
        /// Something the oni's grid does not know of (here a bare block, in play an open door leaf) stands between it and its spot: it backs off
        /// as it does on any other walk (the diag of 2026-11-22: a Breaker pressed an open leaf for the whole 20 s an ambush is
        /// given, because the back-off was off from the moment the ambush began, the walk to the spot included).
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator SomethingInTheWayToTheAmbushSpotMakesItBackOff()
        {
            yield return LoneSetup();
            yield return WaitForHold(60f);
            OniController holder = Holder();
            Assert.NotNull(holder);
            Assert.IsFalse(holder.IsAtAmbushSpot, "setup: it has still to walk to the spot");

            Vector3 roomCenter = map.Get(holder.LastIntent.AmbushRoom).Center;
            Door door = map.GetDoorBetween(holder.LastIntent.AmbushRoom, holder.LastIntent.AmbushWatch);
            Vector3 doorMid = (roomCenter + map.Get(holder.LastIntent.AmbushWatch).Center) * 0.5f;
            Vector3 inward = roomCenter - doorMid;
            inward.y = 0f;
            inward.Normalize();
            float hingeToSpot = door.LeafLength + Mathf.Max(holder.Body.Radius, holder.Body.ArmourReach) + 0.05f;
            float sideways = 1.0f - door.Definition.OpeningWidth * 0.5f;
            float inside = Mathf.Max(1.2f, Mathf.Sqrt(hingeToSpot * hingeToSpot - sideways * sideways));
            Vector3 spot = doorMid + inward * inside + Vector3.Cross(Vector3.up, inward).normalized;
            Vector3 toSpot = spot - holder.PhysicalPosition;
            toSpot.y = 0f;
            if (toSpot.magnitude < 2.5f)
            {
                // It began the ambush close by: start the walk from the middle of the room instead (the room is bare, no props in these tests).
                holder.MoveTo(new Vector3(roomCenter.x, roomCenter.y + holder.CurrentHeight * 0.5f + 0.02f, roomCenter.z));
                Physics.SyncTransforms();
                yield return null;
                toSpot = spot - holder.PhysicalPosition;
                toSpot.y = 0f;
            }

            Assert.Greater(toSpot.magnitude, 2.5f, "setup: far enough from the spot to put something between");

            Vector3 at = holder.PhysicalPosition + toSpot.normalized * 1.4f;
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "UnfiledBlock";
            block.transform.SetPositionAndRotation(new Vector3(at.x, roomCenter.y + 1f, at.z), Quaternion.LookRotation(toSpot.normalized));
            block.transform.localScale = new Vector3(1.4f, 2f, 0.3f);
            Physics.SyncTransforms();

            // The back-off is a jolt aside, not a way round, so it does not always clear the block before the ambush is given up: what the
            // walk must do is back off at all (it pressed the block until the 20 s were up before).
            System.Reflection.FieldInfo count = typeof(OniController).GetField("unstickCount", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int before = (int)count.GetValue(holder);
            float walking = Time.time;
            while ((int)count.GetValue(holder) == before && !holder.IsAtAmbushSpot && holder.State == OniState.Ambush && Time.time - walking < 8f)
            {
                yield return null;
            }

            Object.Destroy(block);
            Assert.IsTrue((int)count.GetValue(holder) > before || holder.IsAtAmbushSpot, $"it backs off from the block on its way (after {Time.time - walking:F1} s, state {holder.State})");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator AnAmbushIsBrokenWhenThePlayerAppearsInFrontOfTheOni()
        {
            yield return LoneSetup();
            yield return WaitForHold(60f);
            OniController holder = Holder();
            Assert.NotNull(holder);
            yield return Frames(30);

            player.Teleport(holder.transform.position + holder.transform.forward * 3f - Vector3.up * 0.9f);
            Physics.SyncTransforms();
            yield return Frames(45);

            Assert.AreEqual(OniState.Chase, holder.State);
            Assert.IsFalse(holder.IsHolding);
        }

        [UnityTest]
        public IEnumerator TheOnisClocksAreSpreadOverTheAmbushPeriod()
        {
            yield return Setup();
            Assert.AreEqual(2, onis.Length, "setup: two onis");
            var starts = onis.Select(o => o.Intel.ClockStart).OrderBy(x => x).ToArray();
            float period = onis[0].Intel.Tuning.AmbushAfterSeconds;
            Assert.AreEqual(0f, starts[0], 1e-3f);
            Assert.AreEqual(period * 0.5f, starts[1], 1e-3f, "half a period apart (the user's pick, 2026-11-03, 計時錯開)");
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator ResetRoundClearsBeliefHabitsAndAmbush()
        {
            yield return LoneSetup();
            yield return WaitForHold(60f);
            Assert.NotNull(Holder());

            OniIntel intel = onis[0].Intel;
            intel.ReportSeen(new RoomId(2, 2));
            intel.ReportSeen(new RoomId(2, 1));
            Assert.Greater(intel.Belief[new RoomId(2, 1)], 0.5f);

            game.ResetRound();

            foreach (RoomId room in map.Layout.Rooms)
            {
                Assert.AreEqual(1f / 16f, intel.Belief[room], 0.01f, "belief is uniform again at " + room);
            }

            Assert.AreEqual(0f, intel.Habits.Frequency(new RoomId(2, 2), new RoomId(2, 1)));
            Assert.AreEqual(intel.ClockStart, intel.SecondsSinceEvidence, 0.05f, "the clock is back at this oni's start");
            foreach (OniController oni in onis)
            {
                Assert.AreNotEqual(OniState.Ambush, oni.State);
                Assert.IsFalse(oni.IsHolding);
            }
        }

        [UnityTest]
        public IEnumerator AnOniHearsAnAllysDoorUnlessItSeesTheAllyPushIt()
        {
            yield return Setup();
            Assert.GreaterOrEqual(onis.Length, 2);
            OniController listener = onis[0], ally = onis[1];
            System.Collections.Generic.List<DoorNoise> heard = new System.Collections.Generic.List<DoorNoise>();
            Vector3 at = map.Get(new RoomId(1, 2)).Center;
            at.y = 0f;

            void Place(OniController oni, Vector3 where, Vector3 facing)
            {
                oni.transform.rotation = Quaternion.LookRotation(facing);
                oni.MoveTo(where + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
                oni.Rigid.linearVelocity = Vector3.zero;
            }

            // The ally 3 m straight ahead: the listener sees who pushed, so that door is not the player.
            Place(listener, at, Vector3.forward);
            Place(ally, at + Vector3.forward * 3f, Vector3.forward);
            Physics.SyncTransforms();
            map.NoiseLog.Add(new RoomId(1, 2), new RoomId(1, 3), 1f, ally.PhysicalPosition, ally);
            map.NoiseLog.Collect(listener.PhysicalPosition, listener, heard, listener.RecognisesPusher);
            Assert.AreEqual(0, heard.Count, "a door it sees the ally push is not the player");

            // The same ally behind it: a door is heard being pushed, whoever pushed it.
            Place(ally, at - Vector3.forward * 3f, Vector3.forward);
            Physics.SyncTransforms();
            map.NoiseLog.Collect(listener.PhysicalPosition, listener, heard, listener.RecognisesPusher);
            Assert.AreEqual(1, heard.Count, "an ally's door it only hears is heard");

            map.NoiseLog.Clear();
            map.NoiseLog.Add(new RoomId(1, 2), new RoomId(1, 3), 1f, listener.PhysicalPosition, player);
            map.NoiseLog.Collect(listener.PhysicalPosition, listener, heard, listener.RecognisesPusher);
            Assert.AreEqual(1, heard.Count, "the player's door still counts");
        }
    }
}
