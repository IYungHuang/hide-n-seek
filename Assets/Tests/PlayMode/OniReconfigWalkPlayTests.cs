using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// An oni standing on a floor that moves (the user's playtest, 2026-11-09: onis walked in place through a whole move): it stands still
    /// against the floor, so its legs must show it standing, not the speed it had when the move began.
    /// </summary>
    public class OniReconfigWalkPlayTests : GrabArenaTests
    {
        [TearDown]
        public void WalkTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
        }

        [UnityTest]
        public IEnumerator AnOniCarriedByAMovingFloorDoesNotWalkInPlace()
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(1);
            game = GrayboxGame.Instance;
            game.Players[0].Pressure.SetSafeSeconds(100000f);
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            // Let them get going first, so a stale pose would show a walk or a run.
            yield return Seconds(2f);
            game.Reconfig.TriggerNow();
            float until = Time.time + 30f;
            while (Time.time < until && !game.Reconfig.IsApart)
            {
                yield return null;
            }

            Assert.IsTrue(game.Reconfig.IsApart);
            yield return Seconds(1.5f);
            int checkedViews = 0;
            foreach (OniController oni in onis)
            {
                HeavyOniCharacterView view = oni.GetComponentInChildren<HeavyOniCharacterView>();
                if (view == null || !oni.isActiveAndEnabled)
                {
                    continue;
                }

                checkedViews++;
                Debug.Log($"ONIWALKAPART {oni.name} planar {oni.PlanarVelocity.magnitude:F2} legs read {view.LastLocal.magnitude:F2}");
                Assert.Less(oni.PlanarVelocity.magnitude, 0.2f, oni.name + " stands still on its floor");
                Assert.Less(view.LastLocal.magnitude, 0.2f, oni.name + "'s legs show it standing, not the speed it had before the move");
            }

            Assert.Greater(checkedViews, 0, "an oni with legs to look at");
        }
    }
}
