using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniDoorBlockTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator ASolidJammedDoorLeafStopsTheOniLikeAWall()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            OniController oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            Door door = GrayboxGame.Instance.Map.Doors[0];
            door.enabled = false;
            door.GetType().GetMethod("SetSolid", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(door, new object[] { true });
            Assert.IsTrue(door.LeavesBlockMovement);
            Time.captureFramerate = 60;

            // Put the oni right inside the leaf; it has to be pushed back out, as it is from a wall.
            Collider leaf = door.GetComponentInChildren<BoxCollider>();
            Physics.SyncTransforms();
            oni.ResetOni();
            // Only the engine's push out is measured: no legs walking it back in.
            oni.PatrolSpeed = oni.InvestigateSpeed = oni.ChaseSpeed = 0f;
            oni.MoveTo(new Vector3(leaf.transform.position.x, 1f, leaf.transform.position.z));
            Physics.SyncTransforms();
            // The engine pushes a body out of a solid leaf it overlaps at no more than its depenetration speed (10 m/s).
            float until = Time.time + 0.3f;
            while (Time.time < until)
            {
                yield return null;
            }

            Vector3 flat = new Vector3(oni.transform.position.x, leaf.bounds.center.y, oni.transform.position.z);
            float distance = Vector3.Distance(leaf.ClosestPoint(flat), flat);
            Assert.GreaterOrEqual(distance, 0.3f, "the oni is not standing inside a solid door leaf");
        }
    }
}
