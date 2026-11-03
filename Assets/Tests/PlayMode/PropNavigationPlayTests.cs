using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A prop that fell changes where the oni can walk, but only once it has settled.</summary>
    public class PropNavigationPlayTests : PropArenaTests
    {
        [UnityTest]
        public IEnumerator AnOniWalksAroundAToppledProp()
        {
            yield return PropArena(1, true);
            Vector3 middle = InSpawnRoom(0f, 0f);
            Vector3 start = InSpawnRoom(-4f, 0f);
            Vector3 goal = InSpawnRoom(4f, 0f);
            // The prop falls first, with the oni switched off and out of its way: an oni already walking round it could stand
            // where it falls (the run seed decides which side it goes round), and a standing array between the two blocks the
            // oni's sight. This test is about the route round the fallen prop.
            oni.enabled = false;
            oni.MoveTo(new Vector3(start.x, oni.transform.position.y, start.z));
            Teleport(rig.Controller, new Vector3(goal.x, 0.05f, goal.z));
            Physics.SyncTransforms();
            PhysicalProp prop = SpawnProp(PropKind.GasCylinder, new Vector3(middle.x, 0f, middle.z));
            yield return Seconds(0.8f);
            int version = map.PropVersion;
            prop.TakeImpulseAt(new Vector3(0f, 0f, 600f), prop.transform.position + Vector3.up * 1.5f, null);
            yield return Seconds(0.3f);
            Assert.AreEqual(version, map.PropVersion, "the grid is not touched while the prop is still falling");
            yield return Settled(prop, 3f);
            Assert.IsTrue(prop.IsToppled);
            Assert.Greater(map.PropVersion, version, "the settled prop was registered");

            oni.transform.rotation = Quaternion.LookRotation(Vector3.right);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
            oni.ChaseSpeed = 1.8f;
            oni.enabled = true;
            yield return Until(() => oni.IsChasing, 3f);
            Assert.IsTrue(oni.IsChasing, "the oni sees the player over the fallen prop");

            float closest = float.MaxValue;
            float flat = float.MaxValue;
            float until = Time.time + 12f;
            while (Time.time < until && flat > 1.6f)
            {
                yield return null;
                Vector3 centre = oni.transform.position;
                Vector3 nearest = prop.ClosestPoint(new Vector3(centre.x, 0.4f, centre.z));
                closest = Mathf.Min(closest, Vector2.Distance(new Vector2(centre.x, centre.z), new Vector2(nearest.x, nearest.z)));
                flat = Vector2.Distance(new Vector2(centre.x, centre.z), new Vector2(goal.x, goal.z));
            }

            Assert.LessOrEqual(flat, 1.6f, "the oni got round it to the player");
            Assert.Greater(closest, 0.3f, "and never stood inside it");
        }

        [UnityTest]
        public IEnumerator TheOniPushesASmallCrateOutOfTheWay()
        {
            yield return PropArena(1, true);
            Vector3 middle = InSpawnRoom(0f, 0f);
            // A wall of fixed crates across the room with one gap, and a small crate standing in it: the only way through.
            // The gap is 1.6 m (the crates beside it move out by 0.4 m): the standard oni's lower body (boots and greaves, 1.14 m across
            // from 0.35 to 1.13 m) no longer fits the 1.2 m gap between two 1.2 m crates (D-061, "加下半身塊").
            for (int i = -5; i <= 5; i++)
            {
                if (i != 0)
                {
                    GrayboxProps.Spawn(PropKind.Crate, new Vector3(middle.x, 0f, middle.z + i * 1.2f + Mathf.Sign(i) * 0.4f), false, map, null);
                }
            }

            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, new Vector3(middle.x, 0f, middle.z));
            yield return Seconds(1f);
            Vector3 crateStart = crate.transform.position;

            Vector3 start = InSpawnRoom(-4f, 0f);
            Vector3 goal = InSpawnRoom(4f, 0f);
            oni.transform.position = new Vector3(start.x, oni.transform.position.y, start.z);
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Teleport(rig.Controller, new Vector3(goal.x, 0.05f, goal.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
            oni.ChaseSpeed = 3f;

            yield return Until(() => oni.transform.position.x > middle.x + 0.8f, 6f);

            Assert.Greater(oni.transform.position.x, middle.x + 0.8f, "the oni got through the gap");
            Assert.Greater(Vector3.Distance(crate.transform.position, crateStart), 0.5f, "by shoving the crate along");
        }
    }
}
