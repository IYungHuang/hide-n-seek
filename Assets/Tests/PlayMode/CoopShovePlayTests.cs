using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class CoopShovePlayTests : GrabArenaTests
    {
        private PlayerRig mate;
        private ScriptedPlayerInput mateInput;

        private IEnumerator TwoPlayerArena()
        {
            yield return Arena(2);
            mate = game.Players[1];
            mateInput = new ScriptedPlayerInput();
            mate.Controller.InputSource = mateInput;
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
        }

        private void RunAtOni(float metres, bool sprint)
        {
            // Run in from a side with open floor: a wall or crate in the way would stop the shove before it lands.
            float[] angles = { 90f, -90f, 0f, 180f, 45f, -45f, 135f, -135f };
            float chosen = angles[0];
            foreach (float angle in angles)
            {
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * oni.transform.forward;
                Vector3 from = oni.transform.position + dir * metres;
                Vector3 high = oni.transform.position;
                Vector3 low = high + Vector3.down * 0.6f;
                bool blocked = Physics.Linecast(high, from, ~0, QueryTriggerInteraction.Ignore) ||
                               Physics.Linecast(low, from + Vector3.down * 0.6f, ~0, QueryTriggerInteraction.Ignore) ||
                               Physics.CheckSphere(from + Vector3.down * 0.5f, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                {
                    chosen = angle;
                    break;
                }
            }

            Stand(mate, metres, chosen);
            mateInput.Current.MoveY = 1f;
            mateInput.Current.Sprint = sprint;
        }

        [UnityTest]
        public IEnumerator ASprintingTeammateShoveRaisesEscapeProgress()
        {
            yield return TwoPlayerArena();
            float stamina = mate.Stamina.Pool.Current;
            RunAtOni(6f, true);
            yield return Until(() => oni.LastShover == mate, 3.5f);
            Assert.AreSame(mate, oni.LastShover, "no shove: dist " + Vector3.Distance(mate.transform.position, oni.transform.position) + " speed " + mate.Controller.PlanarVelocity.magnitude + " stamina " + mate.Stamina.Pool.Current + " impact " + mate.Controller.LastOniImpactSpeed + " mateRoom " + game.Map.Nearest(mate.transform.position).Coord + " oniRoom " + game.Map.Nearest(oni.transform.position).Coord);
            Assert.GreaterOrEqual(rig.Grab.Struggle.Progress, 0.2f, "mate speed after shove " + mate.Controller.PlanarVelocity.magnitude + " dist " + Vector3.Distance(mate.transform.position, oni.transform.position));
            Assert.IsTrue(mate.Controller.IsStaggered);
            Assert.GreaterOrEqual(stamina - mate.Stamina.Pool.Current, 20f);
            Assert.IsTrue(rig.Grab.IsHolding, "a shove tips the struggle, it does not free");
        }

        [UnityTest]
        public IEnumerator AShoveCountsTheSpeedAtImpact()
        {
            yield return TwoPlayerArena();
            RunAtOni(4f, true);
            float approach = 0f;
            float start = Time.time;
            while (Time.time - start < 3.5f && oni.LastShover != mate)
            {
                approach = Mathf.Max(approach, mate.Controller.PlanarVelocity.magnitude);
                yield return null;
            }

            Assert.AreSame(mate, oni.LastShover);
            float expected = ShoveRules.Progress(mate.Controller.Body.Mass, approach, oni.Body.Mass, oni.Shove);
            Assert.AreEqual(expected, rig.Grab.Struggle.Progress, expected * 0.3f, "progress follows the speed at impact");
        }

        [UnityTest]
        public IEnumerator AWalkingTouchIsNotAShove()
        {
            yield return TwoPlayerArena();
            mateInput.Current.Crouch = true;
            yield return Seconds(0.5f);
            RunAtOni(3f, false);
            yield return Seconds(2.0f);
            Assert.IsNull(oni.LastShover);
            Assert.AreEqual(0f, rig.Grab.Struggle.Progress, 1e-4f);
        }

        [UnityTest]
        public IEnumerator TheHeldPlayerCannotShoveItsOwnOni()
        {
            yield return TwoPlayerArena();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(0.8f);
            Assert.IsNull(oni.LastShover);
        }

        [UnityTest]
        public IEnumerator ShovesAloneDoNotFree()
        {
            yield return TwoPlayerArena();
            // Shoves until the grab's own clock runs out (2.5 s cap): three full run-ups no longer fit inside it once the
            // shover can be startled by a scream, so count what landed instead of a fixed number.
            int landed = 0;
            for (int i = 0; i < 3 && rig.Grab.IsHolding; i++)
            {
                float last = oni.LastShoveAt;
                // A short run-up: the whole round of shoves must fit inside the grab's own 2.5 s clock.
                RunAtOni(2f, true);
                yield return Until(() => oni.LastShoveAt != last || !rig.Grab.IsHolding, 1.2f);
                if (oni.LastShoveAt != last)
                {
                    landed++;
                }

                mateInput.Current.MoveY = 0f;
                yield return Seconds(0.3f);
            }

            Assert.GreaterOrEqual(landed, 1, "a shove landed (the Core test ShovesAloneNeverFree covers many)");
            Assert.IsTrue(rig.Grab.IsHolding || rig.Grab.IsKnockedDown, "still held after the shoves");
            Assert.IsTrue(rig.Status == PlayerStatus.Alive);
            Assert.IsFalse(oni.IsStunned, "nobody got free");
            if (rig.Grab.IsHolding)
            {
                Assert.LessOrEqual(rig.Grab.Struggle.Progress, 0.95f + 1e-4f);
            }

            yield return Until(() => rig.Grab.IsKnockedDown, 3f);
            Assert.IsTrue(rig.Grab.IsKnockedDown, "the held player's own push is what finishes it");
        }

        [UnityTest]
        public IEnumerator TheOniTurnsOnTheShover()
        {
            yield return TwoPlayerArena();
            RunAtOni(3f, true);
            yield return Until(() => oni.LastShover == mate, 3.5f);
            Assert.AreSame(mate, oni.LastShover);

            // The shover gets away from the oni at once; then the held player breaks free within the window.
            mateInput.Current.MoveY = 0f;
            Stand(mate, 10f, 90f);
            Vector3 awayFromOni = mate.transform.position - oni.transform.position;
            awayFromOni.y = 0f;
            mate.transform.rotation = Quaternion.LookRotation(awayFromOni.normalized);
            Physics.SyncTransforms();
            input.Current.MoveY = -1f;
            input.Current.Sprint = true;
            yield return Until(() => !rig.Grab.IsBusy, 2f);
            Assert.IsFalse(rig.Grab.IsBusy, "got free");
            input.Current = default;
            yield return Until(() => oni.LastIntent.TargetPlayerId == mate.Id, 0.5f);
            Assert.AreEqual(mate.Id, oni.LastIntent.TargetPlayerId,
                "the oni pursues the one who shoved it (target " + oni.LastIntent.TargetPlayerId + ", state " + oni.LastIntent.State + ")");
        }
    }
}
