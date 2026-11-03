using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The heavy oni's roar is authored standing on planted feet. Standing, it plays whole; moving, only the upper body roars
    /// (CharacterPipeline's upper-body layer) and the legs keep the stride, so the feet never slide under the roaring stance.
    /// </summary>
    public class OniRoarPlayTests : GrabArenaTests
    {
        private Animator animator;

        private IEnumerator HeavyArena()
        {
            yield return Arena();
            HeavyOniCharacterView view = oni.GetComponentInChildren<HeavyOniCharacterView>();
            if (view == null)
            {
                Assert.Ignore("no heavy oni model in this scene");
            }

            animator = view.GetComponentInChildren<Animator>();
            // Without a rendering camera (batch mode) the Animator would cull and never play.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Assert.Greater(animator.layerCount, 1, "the controller has the upper-body layer (Hide-N-Seek > Rebuild Heavy Oni Animator)");
            oni.HoldOff(60f);
            Teleport(rig.Controller, rig.Controller.transform.position + Vector3.right * 30f);
        }

        private bool BaseIs(string state) => animator.GetCurrentAnimatorStateInfo(0).IsName(state);

        [UnityTest]
        public IEnumerator AMovingOniRoarsWithItsUpperBodyOnly()
        {
            yield return HeavyArena();
            oni.ScriptedPress = oni.transform.forward * oni.PatrolSpeed;
            yield return Seconds(1.5f);
            Assert.Greater(oni.PlanarVelocity.magnitude, HeavyOniCharacterView.StandingSpeed, "setup: the oni walks");

            oni.TriggerRoar();
            yield return Seconds(0.5f);
            Assert.IsTrue(BaseIs("Locomotion"), "the legs keep walking");
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(1).IsName("Roar"), "the upper body roars");
            Assert.Greater(animator.GetLayerWeight(1), 0.99f);
        }

        [UnityTest]
        public IEnumerator AStandingOniRoarsWithItsWholeBody()
        {
            yield return HeavyArena();
            oni.ScriptedPress = Vector3.zero;
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            yield return Seconds(1.5f);
            Assert.Less(oni.PlanarVelocity.magnitude, HeavyOniCharacterView.StandingSpeed, "setup: the oni stands");

            oni.TriggerRoar();
            yield return Seconds(0.5f);
            Assert.IsTrue(BaseIs("Roar"), "the whole body roars");
            Assert.Less(animator.GetLayerWeight(1), 0.01f, "the upper-body layer stays out");
        }

        [UnityTest]
        public IEnumerator AWholeRoarHandsOverToTheUpperBodyWhenTheOniMoves()
        {
            yield return HeavyArena();
            oni.ScriptedPress = Vector3.zero;
            oni.PatrolSpeed = 0f;
            oni.InvestigateSpeed = 0f;
            oni.ChaseSpeed = 0f;
            yield return Seconds(1.5f);
            oni.TriggerRoar();
            yield return Seconds(0.3f);
            Assert.IsTrue(BaseIs("Roar"), "setup: a whole-body roar");

            oni.ScriptedPress = oni.transform.forward * 1.6f;
            yield return Seconds(0.6f);

            Assert.Greater(oni.PlanarVelocity.magnitude, HeavyOniCharacterView.StandingSpeed, "setup: the oni walks off");
            Assert.IsFalse(BaseIs("Roar"), "the legs leave the roaring stance");
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(1).IsName("Roar"), "the upper body finishes the roar");
        }
    }
}
