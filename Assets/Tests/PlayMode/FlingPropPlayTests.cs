using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A body lying on the floor and sliding (thrown) that meets a prop hands it momentum, as the engine solves it.</summary>
    public class FlingPropPlayTests : PropArenaTests
    {
        [UnityTest]
        public IEnumerator ASlidingBodyThatHitsACrateSetsItMoving()
        {
            yield return PropArena();
            Vector3 at = InSpawnRoom(2.5f, 0f);
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, at);
            yield return Settled(crate, 4f);
            Vector3 crateStart = crate.transform.position;

            rig.Controller.MoveTo(InSpawnRoom(0f, 0f) + Vector3.up * 1f);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            rig.Grab.KnockDownByImpact(DamageEvent.Fixed(1, "test"), Vector3.right);
            Assert.IsTrue(rig.Grab.IsKnockedDown);
            rig.Controller.Rigid.linearVelocity = Vector3.right * 4f;
            yield return Seconds(1.0f);

            Vector3 moved = crate.transform.position - crateStart;
            moved.y = 0f;
            Assert.Greater(moved.magnitude, 0.1f, "the crate was pushed by the sliding body");
            Assert.Greater(moved.x, 0f, "along the way the body was going");
        }
    }
}
