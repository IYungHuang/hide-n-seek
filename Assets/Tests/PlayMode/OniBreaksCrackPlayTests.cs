using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The staging of the oni-and-cracked-wall tests: a dead end whose only way out is a crack (D-082).
    /// </summary>
    public abstract class CrackArenaTests : GrabArenaTests
    {
        protected RoomMap map;
        protected PlayerRig player;

        [TearDown]
        public void CrackOniTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.timeScale = 1f;
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private List<int> OpenEdges(RoomId id) => Enumerable.Range(0, 6).Where(e => Layout.Edges(id)[e].State == EdgeState.Open).ToList();

        /// <summary>
        /// Floor 3 with one oni of <paramref name="kind"/> in a dead end whose only door is walled up and whose other wall onto a room is
        /// cracked, docked and ready to be hit. Returns the oni, the crack, the dead end and the room across.
        /// </summary>
        protected IEnumerator ShutIn(OniArchetype kind, System.Action<OniController, CrackedWall, Room, Room> then, bool realLook = false)
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = 52UL;
            // realLook: the oni of that kind with its own model (the floor makes a Breaker and a Stalker; a Standard has the heavy model at
            // scale 1), not the heavy model whatever the body says.
            GrayboxBootstrap.ArchetypesEnabled = realLook && kind != OniArchetype.Standard;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            player = game.Players[0];
            player.Pressure.SetSafeSeconds(100000f);
            RoomId exit = RoomMap.ToId(ExitGate.Instance.ExitRoom);
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            Room a = null;
            int wallEdge = -1;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                if (id == exit || id == spawn || OpenEdges(id).Count != 1)
                {
                    continue;
                }

                for (int e = 0; e < 6 && wallEdge < 0; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && edge.Across.Value != spawn && room.Edges[e]?.Panels != null)
                    {
                        a = room;
                        wallEdge = e;
                    }
                }

                if (wallEdge >= 0)
                {
                    break;
                }
            }

            Assert.IsNotNull(a, "the floor should have a dead end beside a wall");
            RoomId aId = RoomMap.ToId(a);
            Room b = map.Get(Layout.Edges(aId)[wallEdge].Across.Value);

            // Wall the dead end's door up.
            int doorEdge = OpenEdges(aId)[0];
            ResolvedEdge doorEdgeInfo = Layout.Edges(aId)[doorEdge];
            map.RoomDoors[aId, doorEdge] = EdgeDoorKind.None;
            if (doorEdgeInfo.Across.HasValue)
            {
                map.RoomDoors[doorEdgeInfo.Across.Value, doorEdgeInfo.AcrossLocalEdge] = EdgeDoorKind.None;
            }

            Layout.Refresh();
            RoomEdgeApplier.Apply(map, new (RoomId, int)[0]);
            RoomEdgeApplier.CloseWalls(map);
            Assert.AreEqual(0, OpenEdges(aId).Count, "the room has no door left");

            map.RoomDoors.SetCracked(aId, wallEdge, true);
            game.Reconfig.SyncCracks();
            CrackedWall crack = map.Cracks.Single(c => c.Room == a && c.LocalEdge == wallEdge);
            crack.Dock();
            map.RebuildAfterMove();

            OniController chosen = Object.FindObjectsOfType<OniController>().Where(o => o.gameObject.activeSelf && (!realLook || kind == OniArchetype.Standard || o.Archetype == kind)).OrderBy(o => o.name).First();
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (each != chosen)
                {
                    each.gameObject.SetActive(false);
                }
            }

            chosen.ApplyArchetype(kind);
            chosen.ForgetRoute();
            chosen.HoldOff(0f);
            chosen.MoveTo(a.Center + Vector3.up * (chosen.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            Teleport(player.Controller, new Vector3(map.Get(spawn).Center.x, 0.1f, map.Get(spawn).Center.z));
            oni = chosen;
            then(chosen, crack, a, b);
        }
    }

    /// <summary>
    /// An oni breaks a cracked wall down when it is the way (D-082, the user's rule 2026-11-08): every kind does, the Breaker with half the
    /// effort of a survivor, the others the same. A dead end whose only way out is a crack is the staging.
    /// </summary>
    public class OniBreaksCrackPlayTests : CrackArenaTests
    {
        [UnityTest]
        public IEnumerator AnOniShutInBehindACrackBreaksOut()
        {
            OniController shut = null;
            CrackedWall crack = null;
            Room dead = null, across = null;
            yield return ShutIn(OniArchetype.Standard, (o, c, a, b) => { shut = o; crack = c; dead = a; across = b; });
            Assert.IsTrue(map.RoomDoors.Cracked(RoomMap.ToId(dead), crack.LocalEdge));
            Time.timeScale = 3f;
            bool through = false;
            float start = Time.time;
            while (Time.time - start < 90f && !through)
            {
                // Out through the wall it broke and clear of it: in the room across, 1.5 m past the wall's middle. (Not "near the room's middle":
                // the falling rubble is heard, and the oni may turn to look into it before it gets there; 2026-11-09.)
                through = map.Nearest(shut.PhysicalPosition) == across && Vector3.Distance(shut.PhysicalPosition, crack.Midpoint) > 1.5f;
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsTrue(through, "the oni got out of its shut room through the wall it broke (blows landed: " + shut.CrackBlows + ")");
            Assert.IsTrue(crack.IsBroken);
            Assert.AreEqual(EdgeDoorKind.Hole, map.RoomDoors[RoomMap.ToId(dead), crack.LocalEdge]);
            Assert.AreEqual(5, shut.CrackBlows, "an ordinary oni needs the same five blows as a survivor");
            Assert.IsNull(shut.BashingCrack, "and stops once it is through");
        }

        [UnityTest]
        public IEnumerator AStandardOniTakesFiveBlowsABreakerThree([Values(OniArchetype.Standard, OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(kind, (o, c, a, b) => { shut = o; crack = c; });
            Time.timeScale = 3f;
            float start = Time.time;
            while (Time.time - start < 60f && !crack.IsBroken)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.IsTrue(crack.IsBroken, kind + " broke the wall (blows " + shut.CrackBlows + ")");
            Assert.AreEqual(kind == OniArchetype.Breaker ? 3 : 5, shut.CrackBlows, kind + " blows to break a wall");
        }

        // The punch cross-fades into its own next blow: a fade from the bash into the bash is still the bash.
        private static string BaseState(Animator animator) =>
            animator.IsInTransition(0)
                ? animator.GetCurrentAnimatorStateInfo(0).IsName("CrackBash") && animator.GetNextAnimatorStateInfo(0).IsName("CrackBash") ? "CrackBash" : "(fading)"
                : animator.GetCurrentAnimatorStateInfo(0).IsName("CrackBash") ? "CrackBash" : "other";

        [UnityTest]
        public IEnumerator TheBashStatePlaysWhileBashingAndNotOtherwise([Values(OniArchetype.Standard, OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(kind, (o, c, a, b) => { shut = o; crack = c; }, true);
            Animator animator = shut.GetComponentInChildren<Animator>();
            Assert.IsNotNull(animator);
            float start = Time.time;
            bool wasBashing = false;
            bool badWhileBashing = false;
            bool bashPlayedOutsideBashing = false;
            float bashingFor = 0f;
            while (Time.time - start < 30f && !crack.IsBroken)
            {
                bool inState = BaseState(animator) == "CrackBash";
                if (shut.BashingCrack != null)
                {
                    wasBashing = true;
                    bashingFor += Time.deltaTime;
                    // Past the cross-fade into it the state must be the bash.
                    if (bashingFor > 0.4f && !inState)
                    {
                        badWhileBashing = true;
                    }
                }
                else if (inState && !wasBashing)
                {
                    bashPlayedOutsideBashing = true;
                }

                yield return null;
            }

            Assert.IsTrue(crack.IsBroken);
            Assert.IsTrue(wasBashing);
            Assert.IsFalse(badWhileBashing, kind + " plays CrackBash while it bashes");
            Assert.IsFalse(bashPlayedOutsideBashing, kind + " does not play CrackBash before it bashes");
            // Through the hole and off: the state ends and the door push layer never held the pose.
            yield return Seconds(1f);
            Assert.AreNotEqual("CrackBash", BaseState(animator), kind + " leaves the bash once the wall is down");
            Assert.IsNull(shut.BashingCrack);
        }

        [UnityTest]
        public IEnumerator TheFirstBlowLandsAtTheClipsContactTimeThenEveryLoop([Values(OniArchetype.Standard, OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(kind, (o, c, a, b) => { shut = o; crack = c; }, true);
            Animator animator = shut.GetComponentInChildren<Animator>();
            float bashStart = -1f;
            float[] blowAt = new float[3];
            float[] phaseAt = new float[3];
            int seen = 0;
            float start = Time.time;
            while (Time.time - start < 40f && seen < 3)
            {
                if (bashStart < 0f && shut.BashingCrack != null)
                {
                    bashStart = Time.time;
                }

                if (shut.CrackBlows > seen && seen < 3)
                {
                    blowAt[seen] = Time.time;
                    // The clip's time into its loop at the blow (while it plays, not fading).
                    AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                    phaseAt[seen] = state.IsName("CrackBash") ? (state.normalizedTime % 1f) * state.length : -1f;
                    seen = shut.CrackBlows;
                }

                yield return null;
            }

            Assert.GreaterOrEqual(seen, 3, "three blows landed");
            float contact = shut.CrackContactSeconds;
            Assert.AreEqual(contact, blowAt[0] - bashStart, 0.06f, kind + ": the first blow lands the contact time after the bash starts");
            Assert.AreEqual(CrackRules.KickSeconds, blowAt[1] - blowAt[0], 0.06f, kind + ": then one every loop");
            Assert.AreEqual(CrackRules.KickSeconds, blowAt[2] - blowAt[1], 0.06f);
            // The animation is at its contact frame as the blow lands (the state's clock starts with the bash, within a frame and the fade).
            Assert.AreEqual(contact, phaseAt[1], 0.1f, kind + ": the clip is at its contact moment at the second blow");
            Assert.AreEqual(contact, phaseAt[2], 0.1f, kind + ": and at the third");
        }

        [UnityTest]
        public IEnumerator AnOniBashIsLoud()
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(OniArchetype.Standard, (o, c, a, b) => { shut = o; crack = c; });
            Time.timeScale = 2f;
            int seenBlows = 0;
            int loudBlows = 0;
            float start = Time.time;
            while (Time.time - start < 60f && seenBlows < 2)
            {
                if (shut.CrackBlows > seenBlows)
                {
                    seenBlows = shut.CrackBlows;
                    foreach (DoorNoiseLog.Entry entry in map.NoiseLog.Entries)
                    {
                        if (ReferenceEquals(entry.Source, shut) && Mathf.Approximately(entry.Loudness, CrackRules.KickLoudness) && Time.time - entry.Time < 0.1f)
                        {
                            loudBlows++;
                            break;
                        }
                    }
                }

                yield return null;
            }

            Time.timeScale = 1f;
            Assert.GreaterOrEqual(shut.CrackBlows, 2);
            Assert.AreEqual(shut.CrackBlows, loudBlows, "each blow makes a noise as loud as a kick, by this oni");
            Assert.IsFalse(crack.IsBroken, "two blows have not broken it");
            Assert.AreEqual(2f * CrackRules.Damage(CrackRules.OniBlowMomentum(1f)), crack.Damage, 1e-2f);
        }

        [UnityTest]
        public IEnumerator AnOniThatIsDistractedStopsAndTheWallKeepsTheDamage()
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(OniArchetype.Standard, (o, c, a, b) => { shut = o; crack = c; });
            Time.timeScale = 2f;
            float start = Time.time;
            while (Time.time - start < 60f && shut.CrackBlows < 1)
            {
                yield return null;
            }

            Assert.AreEqual(1, shut.CrackBlows);
            float damage = crack.Damage;
            Assert.Greater(damage, 0f);
            Assert.AreSame(crack, shut.BashingCrack);
            // Taken away from the wall (a plan elsewhere): it stops, and the wall keeps what it took.
            shut.MoveTo(crack.Room.Center + Vector3.up * (shut.Body.Height * 0.5f + 0.05f) - crack.Normal * 4f);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            Time.timeScale = 1f;
            Assert.AreEqual(damage, crack.Damage, 1e-3f);
            Assert.IsFalse(crack.IsBroken);
        }
    }
}
