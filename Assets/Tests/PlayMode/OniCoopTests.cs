using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniCoopTests
    {
        private GrayboxGame game;
        private OniController[] onis;
        private PlayerRig a;
        private PlayerRig b;
        private OniController oni;
        private RoomMap map;

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
        }

        private IEnumerator Setup()
        {
            GrayboxBootstrap.PlayerCount = 2;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            // The rest off the board, not only switched off: a switched-off oni still has a body, and one may start in the room these
            // tests run in, in the line of sight.
            onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].enabled = false;
                onis[i].gameObject.SetActive(false);
            }

            game = GrayboxGame.Instance;
            map = game.Map;
            a = game.Players[0];
            b = game.Players[1];
            foreach (PlayerRig rig in game.Players)
            {
                rig.Health.MaxHealth = 999;
                rig.Health.ResetHealth();
                rig.Controller.InputSource = new ScriptedPlayerInput();
            }

            Time.captureFramerate = 60;
            Physics.SyncTransforms();
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private Vector3 RoomCenter => map.Get(new RoomId(1, 1)).Center;

        private void PlaceOni(Vector3 position, Vector3 facing)
        {
            oni.ResetOni();
            // The rigidbody is the body (D-061): placing only the transform loses to the interpolated pose.
            oni.MoveTo(position + Vector3.up * (oni.CurrentHeight * 0.5f));
            oni.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private static void Place(PlayerRig rig, Vector3 position, Vector3 facing)
        {
            rig.Controller.Teleport(position + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up);
            Physics.SyncTransforms();
        }

        private void Freeze()
        {
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f; // a stopped oni still turns toward its goal; this check needs a fixed facing
        }

        [UnityTest]
        public IEnumerator TheOniSeesTheVisiblePlayerAndNotTheOneBehindIt()
        {
            yield return Setup();
            oni.enabled = false;
            Vector3 c = RoomCenter;
            PlaceOni(c, Vector3.right);
            Place(a, c + Vector3.right * 3f, Vector3.left);
            Place(b, c - Vector3.right * 3f, Vector3.right);

            Assert.IsTrue(oni.EvaluateSight(a), "player 1 is in front");
            Assert.IsFalse(oni.EvaluateSight(b), "player 2 is behind the oni");
        }

        [UnityTest]
        public IEnumerator TheOniChasesTheVisiblePlayer()
        {
            yield return Setup();
            Freeze();
            Vector3 c = RoomCenter;
            // Half a metre in from the centre: the player behind is 5.5 m off, clear of QuietHearingRange (5 m) rather than on
            // its edge, where a millimetre of where the rigidbody settles (D-061) decided whether it was heard.
            PlaceOni(c + Vector3.right * 0.5f, Vector3.right);
            Place(b, c + Vector3.right * 4f, Vector3.left);
            Place(a, c - Vector3.right * 5f, Vector3.right);

            yield return Frames(40);
            Assert.AreEqual(OniState.Chase, oni.State);
            Assert.AreEqual(b.Id, oni.LastIntent.TargetPlayerId, "the oni follows the one it sees, not just the first player");
        }

        [UnityTest]
        public IEnumerator TheOniSwitchesToTheNewlySeenPlayerWithoutFlickering()
        {
            yield return Setup();
            Freeze();
            Vector3 c = RoomCenter;
            // Off the centre for the same reason as above: the player behind stays clear of QuietHearingRange.
            PlaceOni(c + Vector3.right * 0.5f, Vector3.right);
            Place(a, c + Vector3.right * 4f, Vector3.left);
            Place(b, c - Vector3.right * 5f, Vector3.right);
            yield return Frames(40);
            Assert.AreEqual(a.Id, oni.LastIntent.TargetPlayerId);

            Place(a, c - Vector3.right * 5f + Vector3.forward * 2f, Vector3.right);
            Place(b, c + Vector3.right * 4f, Vector3.left);
            int last = oni.LastIntent.TargetPlayerId;
            int switches = 0;
            for (int i = 0; i < 300; i++)
            {
                yield return null;
                int now = oni.LastIntent.TargetPlayerId;
                if (now != last)
                {
                    switches++;
                    last = now;
                }
            }

            Assert.AreEqual(b.Id, last, "now chasing the one in front");
            Assert.LessOrEqual(switches, 2, "5 s: switches once, does not jitter between the two");
        }

        [UnityTest]
        public IEnumerator AnOutPlayerIsNeverChasedOrHurtAgain()
        {
            yield return Setup();
            Vector3 c = RoomCenter;
            Place(b, map.Get(new RoomId(3, 0)).Center, Vector3.right);
            Place(a, c + Vector3.right * 1f, Vector3.left);
            PlaceOni(c, Vector3.right);
            a.SetOut();
            int healthBefore = a.Health.CurrentHealth;

            yield return Frames(120);
            Assert.AreEqual(healthBefore, a.Health.CurrentHealth, "the oni standing on an out player does not hurt them");
            Assert.IsFalse(oni.State == OniState.Chase && oni.LastIntent.TargetPlayerId == a.Id, "not chasing the out player");
        }

        [UnityTest]
        public IEnumerator WhenTheTargetEscapesTheOniKeepsMovingAndDoesNotThrow()
        {
            yield return Setup();
            Vector3 c = RoomCenter;
            Place(b, map.Get(new RoomId(3, 0)).Center, Vector3.right);
            Place(a, c + Vector3.right * 4f, Vector3.left);
            PlaceOni(c, Vector3.right);
            yield return Frames(30);
            Assert.AreEqual(OniState.Chase, oni.State, "chasing player 1 first");

            game.PlayerEscaped(a);
            Assert.IsFalse(game.RoundOver, "player 2 is still in the maze");

            Vector3 mark = oni.transform.position;
            float travelled = 0f;
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                travelled += Vector3.Distance(mark, oni.transform.position);
                mark = oni.transform.position;
            }

            Assert.Greater(travelled, 0.5f, "the oni goes searching instead of standing there");
        }

        [UnityTest]
        public IEnumerator TwoQuietPlayersDoNotMakeTheOniStandStill()
        {
            yield return Setup();
            Place(a, map.Get(new RoomId(3, 3)).Center + Vector3.left * 2f, Vector3.right);
            Place(b, map.Get(new RoomId(3, 3)).Center + Vector3.right * 2f, Vector3.left);
            oni.ResetOni();

            Vector3 mark = oni.transform.position;
            float stillFor = 0f;
            float worst = 0f;
            for (int i = 0; i < 60 * 40; i++)
            {
                yield return null;
                bool onAPlayer = Vector3.Distance(oni.transform.position, a.transform.position) < 2f ||
                                 Vector3.Distance(oni.transform.position, b.transform.position) < 2f;
                if ((oni.transform.position - mark).sqrMagnitude > 0.0004f || oni.IsHolding || oni.IsScanning || onAPlayer)
                {
                    stillFor = 0f;
                }
                else
                {
                    stillFor += Time.deltaTime;
                    worst = Mathf.Max(worst, stillFor);
                }

                mark = oni.transform.position;
            }

            Assert.Less(worst, 3f, "never stands idle for long, even with two targets to think about");
        }

        [UnityTest]
        public IEnumerator AClosedDoorBetweenThemMeansNoCatchAndNoChase()
        {
            yield return Setup();
            Freeze();
            Door door = map.Doors[0];
            door.ForceClose();
            oni.enabled = false;
            Place(b, map.Get(new RoomId(3, 0)).Center, Vector3.right);
            Place(a, door.Midpoint + door.Normal * 0.6f, door.Normal);
            yield return Frames(90); // let the landing noise from the teleport die down
            PlaceOni(door.Midpoint - door.Normal * 0.6f, -door.Normal);
            oni.enabled = true;
            int before = a.Health.CurrentHealth;

            yield return Frames(90);
            Assert.AreEqual(before, a.Health.CurrentHealth, "not caught through a closed door");
            Assert.AreNotEqual(OniState.Chase, oni.State, "not noticed through a closed door");
        }

        [UnityTest]
        public IEnumerator TwoOnisFacingEachOtherInDoorwayResolveAndDoNotDeadlock()
        {
            yield return Setup();
            Assert.GreaterOrEqual(onis.Length, 2, "need at least 2 onis for coop test");
            OniController oni0 = onis[0];
            OniController oni1 = onis[1];
            oni1.gameObject.SetActive(true);
            oni0.enabled = true;
            oni1.enabled = true;

            Door door = map.Doors[0];
            // Place players far away so onis don't chase players
            Place(a, map.Get(new RoomId(3, 3)).Center, Vector3.forward);
            Place(b, map.Get(new RoomId(3, 3)).Center, Vector3.forward);

            // Place onis head to head facing each other right at the door
            oni0.ResetOni();
            oni1.ResetOni();
            oni0.MoveTo(door.Midpoint - door.Normal * 0.7f + Vector3.up);
            oni0.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            oni1.MoveTo(door.Midpoint + door.Normal * 0.7f + Vector3.up);
            oni1.transform.rotation = Quaternion.LookRotation(-door.Normal, Vector3.up);
            Physics.SyncTransforms();

            yield return Frames(120);

            // Physical capsule separation keeps them from occupying the exact same spot
            float dist = Vector3.Distance(oni0.transform.position, oni1.transform.position);
            Assert.GreaterOrEqual(dist, 0.4f, "onis maintain physical separation");
            // Two bodies leaning on a leaf from both sides is a jam for as long as they lean: one giving way ends it.
            for (int i = 0; i < 480 && door.LeavesBlockMovement; i++)
            {
                yield return null;
            }

            Assert.IsFalse(door.LeavesBlockMovement, "the jam resolves: door leaves do not stay solid");
        }

        [UnityTest]
        public IEnumerator PlayerAndOniDoNotPenetrateEachOther()
        {
            yield return Setup();
            oni.enabled = true;
            oni.ResetOni();

            Vector3 spot = map.Get(new RoomId(1, 1)).Center;
            Place(a, spot, Vector3.forward);
            oni.MoveTo(spot + Vector3.forward * 0.4f + Vector3.up);
            Physics.SyncTransforms();

            // Run player forward directly into the oni
            ScriptedPlayerInput input = a.Controller.InputSource as ScriptedPlayerInput;
            input.Current.MoveY = 1f;

            yield return Frames(30);

            float flatDist = Vector2.Distance(
                new Vector2(a.transform.position.x, a.transform.position.z),
                new Vector2(oni.transform.position.x, oni.transform.position.z));

            Assert.GreaterOrEqual(flatDist, 0.65f, "player and oni maintain solid physical separation and do not penetrate");
        }
    }
}
