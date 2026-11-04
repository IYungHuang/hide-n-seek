using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class ClippingTests
    {
        private PlayerController player;
        private ScriptedPlayerInput input;
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            player = Object.FindObjectOfType<PlayerController>();
            input = new ScriptedPlayerInput();
            player.InputSource = input;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static int SceneryOverlaps(Vector3 center, float radius)
        {
            Collider[] hits = Physics.OverlapCapsule(center + Vector3.up * -0.4f, center + Vector3.up * 0.9f, radius, ~0, QueryTriggerInteraction.Ignore);
            int count = 0;
            foreach (Collider c in hits)
            {
                if (c.name.StartsWith("Wall") || c.name.StartsWith("DoorPost"))
                {
                    count++;
                }
            }

            return count;
        }

        [UnityTest]
        public IEnumerator TheOniIsPushedOutOfWallsAndDoorPosts()
        {
            yield return Setup();
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            player.Teleport(map.Get(new RoomId(0, 0)).Center + Vector3.up * 0.1f);
            Vector3 c = map.Get(new RoomId(1, 1)).Center;

            // On a wall segment (inside this room's half-thickness wall: on the edge line itself the two halves meet and a body put exactly
            // between them is pushed both ways at once), and beside a door post (posts are centred at +-1.025 along the edge, inner faces at 0.9).
            foreach (Vector3 offset in new[] { new Vector3(6.3f, 0f, 3f), new Vector3(6.3f, 0f, 1.0f), new Vector3(-6.3f, 0f, -2.5f) })
            {
                oni.ResetOni();
                oni.MoveTo(c + offset + Vector3.up);
                Assert.Greater(SceneryOverlaps(oni.transform.position, 0.44f), 0, "setup: the oni starts inside geometry at " + offset);

                // The engine pushes a body out of a wall it overlaps at no more than its depenetration speed (10 m/s by default): a
                // capsule at most one radius deep is out well inside 0.3 s of game time.
                float until = Time.time + 0.3f;
                while (Time.time < until)
                {
                    yield return null;
                }

                Assert.AreEqual(0, SceneryOverlaps(oni.transform.position, 0.42f), "the oni is out of the wall again at " + offset);
            }
        }

        [UnityTest]
        public IEnumerator SprintingAtADoorFromAnyAngleNeverPutsTheCameraInsideTheLeaf()
        {
            yield return Setup();
            oni.enabled = false;
            Door door = map.Doors[0];

            int cameraInLeaf = 0;
            int bodyInLeaf = 0;
            foreach (float lateral in new[] { 0f, 2.2f, -2.2f, 3.5f })
            {
                door.ForceClose();
                Vector3 start = door.Midpoint - door.Normal * 4.5f + door.Direction * lateral;
                player.Teleport(start + Vector3.up * 0.1f);
                player.transform.rotation = Quaternion.LookRotation(door.Midpoint - start, Vector3.up);
                Physics.SyncTransforms();
                input.Current = default;
                yield return Frames(30);

                input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
                // What the lens shows starts at its near plane: a leaf closer than the plane's corners would show from inside. (A
                // 0.12 m ball was used while the eye sat on the body's axis; it is 0.16 m ahead of it now, 0.09 m inside the capsule.)
                // Sampled after every LateUpdate, as the frame is drawn (the lens is drawn back out of a leaf there, look only).
                LensProbe probe = player.gameObject.AddComponent<LensProbe>();
                probe.Lens = player.Cam;
                for (int i = 0; i < 75; i++)
                {
                    yield return null;

                    Vector3 p = player.transform.position;
                    foreach (Collider hit in Physics.OverlapCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, player.Body.Radius - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.name.StartsWith("Leaf")) bodyInLeaf++;
                    }
                }

                cameraInLeaf += probe.InLeaf;
                Object.Destroy(probe);
            }

            Assert.AreEqual(0, cameraInLeaf, "the door swings clear before the camera arrives");
            Assert.LessOrEqual(bodyInLeaf, 3, "and the body barely touches it");
        }

        /// <summary>Counts frames whose lens near plane is inside a door leaf, after every LateUpdate (as the frame is drawn).</summary>
        [DefaultExecutionOrder(10000)]
        private sealed class LensProbe : MonoBehaviour
        {
            public Camera Lens;
            public int InLeaf;

            private void LateUpdate()
            {
                if (Lens == null) return;
                float halfHeight = Mathf.Tan(Lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float nearCorner = Lens.nearClipPlane * Mathf.Sqrt(1f + halfHeight * halfHeight * (1f + Lens.aspect * Lens.aspect));
                foreach (Collider hit in Physics.OverlapSphere(Lens.transform.position, nearCorner, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.name.StartsWith("Leaf")) InLeaf++;
                }
            }
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }
    }
}
