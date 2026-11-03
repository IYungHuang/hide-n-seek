using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>An oni going across a room goes round a body lying on the floor instead of over it (the user's call, 2026-11-03).</summary>
    public class LyingBodyNavPlayTests : PropArenaTests
    {
        [UnityTest]
        public IEnumerator AnOniWalksRoundALyingBody()
        {
            yield return PropArena(1, true);
            Vector3 middle = InSpawnRoom(0f, 0f);
            Vector3 start = InSpawnRoom(-4f, 0f);
            Vector3 goal = InSpawnRoom(4f, 0f);
            oni.enabled = false;
            oni.MoveTo(new Vector3(start.x, oni.transform.position.y, start.z));
            Teleport(rig.Controller, new Vector3(goal.x, 0.05f, goal.z));
            // A body lying across the oni's straight line, filed as PlayerGrab files one (its mass and lying friction).
            var box = new PropBox(middle.x, middle.z, PlayerGrab.LyingHalfWidth, rig.Controller.Body.Height * 0.5f, 0f, 2f * PlayerController.LyingRadius)
            {
                Mass = rig.Controller.Body.Mass,
                Friction = rig.Controller.Body.LyingFriction
            };
            map.SetPropBlocks(this, new[] { box });
            oni.transform.rotation = Quaternion.LookRotation(Vector3.right);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
            oni.ChaseSpeed = 1.8f;
            oni.enabled = true;
            yield return Until(() => oni.IsChasing, 3f);
            Assert.IsTrue(oni.IsChasing, "the oni sees the player across the room");

            float deepest = float.MaxValue;
            float flat = float.MaxValue;
            float until = Time.time + 12f;
            while (Time.time < until && flat > 1.6f)
            {
                yield return null;
                Vector3 p = oni.PhysicalPosition;
                // How far outside the body's footprint the oni's axis stays (negative: over it).
                float outside = Mathf.Max(Mathf.Abs(p.x - box.CenterX) - box.HalfX, Mathf.Abs(p.z - box.CenterZ) - box.HalfZ);
                deepest = Mathf.Min(deepest, outside);
                flat = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(goal.x, goal.z));
            }

            map.ClearPropBlocks(this);
            Assert.LessOrEqual(flat, 1.6f, "the oni got to the player");
            Assert.Greater(deepest, 0f, "going round the lying body, never with its axis over it");
        }
    }
}
