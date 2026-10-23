using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    public class OniChaseTests
    {
        private IEnumerator LoadGraybox()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static void Teleport(PlayerController player, Vector3 position)
        {
            CharacterController cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = position;
            cc.enabled = true;
        }

        [UnityTest]
        public IEnumerator OniCatchesPlayerStandingNextToIt()
        {
            yield return LoadGraybox();

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
            OniController oni = Object.FindObjectOfType<OniController>();
            Assert.NotNull(player);
            Assert.NotNull(oni);

            Teleport(player, oni.transform.position + new Vector3(3f, -0.9f, 0f));
            float start = Time.time;
            while (Time.time - start < 4f)
            {
                yield return null;
                Debug.Log("t=" + (Time.time - start).ToString("F1") +
                          " oni=" + oni.transform.position + " state=" + oni.State +
                          " room=" + (oni.CurrentRoom != null ? oni.CurrentRoom.Coord.ToString() : "null") +
                          " player=" + player.transform.position + " hp=" + health.CurrentHealth);
            }

            Assert.Less(health.CurrentHealth, health.MaxHealth, "oni never hurt a player standing next to it");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator OniCatchesQuietPlayerInAdjacentRoomOrDoorway()
        {
            yield return LoadGraybox();

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
            OniController oni = Object.FindObjectOfType<OniController>();
            foreach (OniController other in Object.FindObjectsOfType<OniController>())
            {
                if (other != oni)
                {
                    other.enabled = false;
                }
            }

            Room[] rooms = Object.FindObjectsOfType<Room>();
            int failures = 0;
            int trials = 0;
            foreach (Room a in rooms)
            {
                foreach (Room b in a.Neighbors)
                {
                    for (int mode = 0; mode < 2; mode++)
                    {
                        health.ResetHealth();
                        oni.ResetOni();
                        oni.transform.position = a.Center + Vector3.up;
                        Vector3 target = mode == 0 ? b.Center : (a.Center + b.Center) * 0.5f;
                        Teleport(player, target + Vector3.up * 0.1f);

                        float start = Time.time;
                        while (Time.time - start < 12f && health.CurrentHealth == health.MaxHealth)
                        {
                            yield return null;
                        }

                        trials++;
                        if (health.CurrentHealth == health.MaxHealth)
                        {
                            failures++;
                            Debug.Log("NOCATCH oni=" + a.Coord + " player=" + (mode == 0 ? "center " : "door ") + b.Coord +
                                      " oniPos=" + oni.transform.position + " state=" + oni.State);
                        }
                    }
                }
            }

            Debug.Log("TRIALS=" + trials + " FAILURES=" + failures);
            Assert.AreEqual(0, failures);
        }

        [UnityTest]
        public IEnumerator SpikesAreLoweredWhenPlayerMovesToAnotherRoom()
        {
            yield return LoadGraybox();

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            PlayerPressure pressure = Object.FindObjectOfType<PlayerPressure>();
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            Room a = null;
            foreach (Room room in Object.FindObjectsOfType<Room>())
            {
                if (room.Coord == new Vector2Int(0, 0))
                {
                    a = room;
                }
            }

            Room b = a.Neighbors[0];
            Teleport(player, a.Center + Vector3.up * 0.1f);
            float start = Time.time;
            while (!pressure.IsOverstay && Time.time - start < 20f)
            {
                yield return null;
            }

            Assert.IsTrue(a.Hazard.IsActive, "spikes should be raised after overstaying");

            Teleport(player, b.Center + Vector3.up * 0.1f);
            start = Time.time;
            while (Time.time - start < 1f)
            {
                yield return null;
            }

            Assert.AreEqual(b, pressure.CurrentRoom);
            Assert.IsFalse(a.Hazard.IsActive, "old room's spikes must not stay raised");
        }
    }
}
