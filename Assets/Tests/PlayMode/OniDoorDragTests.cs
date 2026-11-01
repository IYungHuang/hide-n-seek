using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniDoorDragTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        public static float Offset;

        [UnityTest]
        public IEnumerator PassingADoorSlowsTheOniAndNeverOverlapsTheLeaves([Values(0f, 0.4f, 0.8f)] float offset, [Values(1f, 0.4f)] float speedScale)
        {
            Offset = offset;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            OniController oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].enabled = false;
            }

            GrayboxGame game = GrayboxGame.Instance;
            Object.FindObjectOfType<PlayerHealth>().MaxHealth = 999;
            Object.FindObjectOfType<PlayerHealth>().ResetHealth();
            Door door = game.Map.Doors[0];
            Time.captureFramerate = 60;

            // The player sprints away on the far side so the oni hears it and comes through the door.
            ScriptedPlayerInput input = new ScriptedPlayerInput();
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            game.Player.InputSource = input;
            oni.ChaseSpeed *= speedScale;
            oni.enabled = false;
            game.Player.Teleport(door.Midpoint + door.Normal * 5f + Vector3.up * 0.1f);
            game.Player.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            oni.ResetOni();
            oni.transform.position = door.Midpoint - door.Normal * 2.5f + door.Direction * Offset + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            oni.enabled = true;

            CapsuleCollider shape = oni.GetComponent<CapsuleCollider>();
            int overlapFrames = 0;
            float worst = 0f;
            Collider[] hits = new Collider[16];
            float free = 0f;
            float inDoor = float.MaxValue;
            Vector3 last = oni.PhysicalPosition;
            for (int i = 0; i < 240; i++)
            {
                yield return null;
                // The physical body (the interpolated look trails it by up to a physics step, 9 cm at a chase).
                Vector3 now = oni.PhysicalPosition;
                float speed = Vector3.Distance(last, now) / Time.deltaTime;
                Physics.SyncTransforms();
                int n = Physics.OverlapCapsuleNonAlloc(now + Vector3.up * -0.65f, now + Vector3.up * 0.65f, 0.45f, hits, ~0, QueryTriggerInteraction.Ignore);
                bool inside = false;
                for (int h = 0; h < n; h++)
                {
                    if (hits[h].name.StartsWith("Leaf") &&
                        Physics.ComputePenetration(shape, now, oni.transform.rotation, hits[h], hits[h].transform.position, hits[h].transform.rotation, out Vector3 dir, out float depth))
                    {
                        // Resting exactly against a leaf is contact, not clipping.
                        if (depth > 0.02f)
                        {
                            inside = true;
                            worst = Mathf.Max(worst, depth);
                        }
                    }

                    if (hits[h].name.StartsWith("Leaf"))
                    {
                        // Eyes bar sticks out the front: probe the point 0.6 m ahead of the body centre at eye height.
                        Vector3 eyes = now + oni.transform.forward * 0.6f;
                        Vector3 closest = hits[h].ClosestPoint(new Vector3(eyes.x, now.y + 0.3f, eyes.z));
                        float gap = Vector2.Distance(new Vector2(closest.x, closest.z), new Vector2(eyes.x, eyes.z));
                        if (gap < 0.01f)
                        {
                            inside = true;
                            worst = Mathf.Max(worst, 1f);
                        }
                    }
                }

                if (inside)
                {
                    overlapFrames++;
                }

                last = now;
                float toDoor = Vector3.Distance(new Vector3(now.x, 0f, now.z), new Vector3(door.Midpoint.x, 0f, door.Midpoint.z));
                if (toDoor > 2.2f && oni.State != OniState.Patrol)
                {
                    free = Mathf.Max(free, speed);
                }
                else if (toDoor < 1.1f && speed > 0.05f)
                {
                    inDoor = Mathf.Min(inDoor, speed);
                }
            }

            Assert.AreEqual(0, overlapFrames, "the oni's body never overlaps a door leaf while passing (worst depth " + worst + ")");
            Assert.Less(inDoor, free - 0.3f, "shouldering the door open costs the oni some speed too");
        }
    }
}
