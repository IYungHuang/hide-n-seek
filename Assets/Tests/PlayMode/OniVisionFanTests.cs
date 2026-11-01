using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class OniVisionFanTests
    {
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            oni.TurnSharpness = 0f; // a stopped oni still turns toward its goal; the fan checks need a fixed facing
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private static float Farthest(Mesh mesh, Vector3 from)
        {
            float best = 0f;
            foreach (Vector3 v in mesh.vertices)
            {
                best = Mathf.Max(best, Vector3.Distance(new Vector3(v.x, 0f, v.z), new Vector3(from.x, 0f, from.z)));
            }

            return best;
        }

        private IEnumerator PlaceOni(Vector3 position, Vector3 facing)
        {
            oni.ResetOni();
            oni.transform.position = position + Vector3.up;
            oni.transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryOniShowsItsVisionAsAFan()
        {
            yield return Setup();
            OniVisionFan fan = oni.GetComponent<OniVisionFan>();
            Assert.NotNull(fan, "the oni carries a vision fan");
            Assert.Greater(fan.Mesh.vertexCount, 10);
        }

        [UnityTest]
        public IEnumerator TheFanStopsAtAWallAndReachesFarInTheOpen()
        {
            yield return Setup();
            OniVisionFan fan = oni.GetComponent<OniVisionFan>();
            Vector3 c = map.Get(new RoomId(1, 1)).Center;

            yield return PlaceOni(c + Vector3.right * 5.5f, Vector3.right);
            Assert.Less(Farthest(fan.Mesh, oni.transform.position), 2.6f, "facing a wall one metre away");

            yield return PlaceOni(c + Vector3.right * 5.5f, Vector3.left);
            Assert.Greater(Farthest(fan.Mesh, oni.transform.position), 8f, "facing across the room");
        }

        [UnityTest]
        public IEnumerator TheFanOpensTowardTheFacingDirectionOnly()
        {
            yield return Setup();
            OniVisionFan fan = oni.GetComponent<OniVisionFan>();
            Vector3 c = map.Get(new RoomId(1, 1)).Center;
            yield return PlaceOni(c, Vector3.forward);

            foreach (Vector3 v in fan.Mesh.vertices)
            {
                Vector3 flat = new Vector3(v.x - oni.transform.position.x, 0f, v.z - oni.transform.position.z);
                if (flat.magnitude < 0.01f)
                {
                    continue;
                }

                Assert.LessOrEqual(Vector3.Angle(Vector3.forward, flat), 61f, "no vertex outside the 120 degree cone");
            }
        }

        [UnityTest]
        public IEnumerator TheOniHasEyesOnItsFront()
        {
            yield return Setup();
            Transform eyes = oni.transform.Find("Eyes");
            Assert.NotNull(eyes);
            Assert.Greater(eyes.localPosition.z, 0.3f, "eyes sit on the front (+Z) side");
            Assert.IsNull(eyes.GetComponent<Collider>());
        }
    }
}
