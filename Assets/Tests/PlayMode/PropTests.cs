using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class PropTests
    {
        private RoomMap map;

        private IEnumerator Load()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            map = Object.FindObjectOfType<GrayboxGame>().Map;
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PropsEnabled = false;
            Time.captureFramerate = 0;
        }

        private int RegisteredBoxes()
        {
            int total = 0;
            foreach (RoomId room in map.Layout.Rooms)
            {
                total += map.PropsIn(room).Count;
            }

            return total;
        }

        [UnityTest]
        public IEnumerator PropsAreOffInTests()
        {
            yield return Load();
            Assert.AreEqual(0, RegisteredBoxes());
        }

        [UnityTest]
        public IEnumerator PropsSpawnWhenEnabled()
        {
            GrayboxBootstrap.PropsEnabled = true;
            yield return Load();

            int colliders = 0;
            foreach (Collider box in Object.FindObjectsOfType<Collider>())
            {
                if (box.name.StartsWith("Prop_"))
                {
                    colliders++;
                }
            }

            Assert.Greater(colliders, 0);
            Assert.AreEqual(colliders, RegisteredBoxes(), "every block is registered with its room");
            Assert.IsNotNull(GameObject.Find("Prop_CoolingTower"), "the cooling tower stands in the spawn room");
        }

        [UnityTest]
        public IEnumerator SpawnRoomPropsKeepOutOfTheCoolingTower()
        {
            GrayboxBootstrap.PropsEnabled = true;
            yield return Load();

            BoxCollider tower = GameObject.Find("Prop_CoolingTower").GetComponent<BoxCollider>();
            Bounds towerBounds = tower.bounds;
            foreach (Collider box in Object.FindObjectsOfType<Collider>())
            {
                if (box != tower && box.name.StartsWith("Prop_"))
                {
                    Assert.IsFalse(box.bounds.Intersects(towerBounds), box.name + " at " + box.transform.position);
                }
            }
        }

        [UnityTest]
        public IEnumerator SpawnRegistersInTheNearestRoom()
        {
            yield return Load();
            Room room = map.Get(new RoomId(1, 1));
            int version = map.PropVersion;
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center + new Vector3(0f, 0f, 4.2f), false, map, null);

            Assert.AreEqual(3, map.PropsIn(new RoomId(1, 1)).Count);
            Assert.Greater(map.PropVersion, version);
            PropBox roof = map.PropsIn(new RoomId(1, 1))[2];
            Assert.AreEqual(1.2f, roof.Bottom, 1e-4f);
            Assert.AreEqual(room.Center.z + 4.2f, roof.CenterZ, 1e-3f);
        }

        [UnityTest]
        public IEnumerator SpawningAPassageRegistersIt()
        {
            yield return Load();
            Room room = map.Get(new RoomId(1, 1));
            GrayboxProps.Spawn(PropKind.LowPassage, room.Center, true, map, null);

            Assert.AreEqual(1, map.Passages.Count);
            Assert.AreEqual(0, map.PassageAt(room.Center.x, room.Center.z, 0f));
        }

        [UnityTest]
        public IEnumerator OniIsPushedOutOfCrate()
        {
            yield return Load();
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].enabled = false;
            }

            OniController oni = onis[0];
            Room room = map.Nearest(oni.transform.position);
            Vector3 spot = room.Center + new Vector3(2f, 0f, 0f);
            GameObject crate = GrayboxProps.Spawn(PropKind.Crate, spot, false, map, null);
            oni.transform.position = spot + new Vector3(0.7f, oni.Body.Height * 0.5f, 0f);
            Physics.SyncTransforms();
            // The engine pushes a body out of a prop it overlaps at no more than its depenetration speed (10 m/s).
            float until = Time.time + 0.3f;
            while (Time.time < until)
            {
                yield return null;
            }

            Physics.SyncTransforms();

            Collider block = crate.GetComponentInChildren<BoxCollider>();
            Vector3 position = oni.transform.position;
            float half = oni.Body.Height * 0.5f - oni.Body.Radius;
            Collider[] hits = Physics.OverlapCapsule(position - Vector3.up * half, position + Vector3.up * half, oni.Body.Radius * 0.98f);
            CollectionAssert.DoesNotContain(hits, block);
        }
    }
}
