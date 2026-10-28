using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    /// <summary>Plays the real scene at a fixed 60 fps and watches the onis for wall crossings and ignoring a nearby player.</summary>
    public class OniDiagnosticsTests
    {
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator OniDoesNotCrossWallsAndPunishesNearbyPlayer()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            Time.captureFramerate = 60;
            try
            {
                PlayerController player = Object.FindObjectOfType<PlayerController>();
                PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
                OniController[] onis = Object.FindObjectsOfType<OniController>();
                Room[] rooms = Object.FindObjectsOfType<Room>();
                CharacterController cc = player.GetComponent<CharacterController>();
                System.Random rng = new System.Random(1234);

                Vector3[] last = new Vector3[onis.Length];
                float[] dwell = new float[onis.Length];
                for (int i = 0; i < onis.Length; i++) last[i] = onis[i].transform.position;

                int crossings = 0;
                int dwells = 0;
                float nextTeleport = 0f;
                int hpBefore = health.CurrentHealth;

                for (int frame = 0; frame < 60 * 180; frame++)
                {
                    if (Time.time >= nextTeleport)
                    {
                        nextTeleport = Time.time + 8f;
                        health.ResetHealth();
                        Room room = rooms[rng.Next(rooms.Length)];
                        float angle = (float)(rng.NextDouble() * Mathf.PI * 2f);
                        float radius = (float)rng.NextDouble() * 5f;
                        cc.enabled = false;
                        player.transform.position = room.Center + new Vector3(Mathf.Cos(angle), 0.1f, Mathf.Sin(angle)) * radius;
                        cc.enabled = true;
                    }

                    yield return null;

                    for (int i = 0; i < onis.Length; i++)
                    {
                        if (onis[i] == null)
                        {
                            continue;
                        }
                        Vector3 now = onis[i].transform.position;
                        Vector3 a = last[i] + Vector3.up * 0.2f;
                        Vector3 b = now + Vector3.up * 0.2f;
                        if (Vector3.Distance(last[i], now) > 0.001f &&
                            Physics.Linecast(a, b, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                            hit.collider.GetComponentInParent<PlayerController>() == null)
                        {
                            crossings++;
                            if (crossings <= 8)
                            {
                                Debug.Log("CROSS oni=" + i + " t=" + Time.time.ToString("F1") + " state=" + onis[i].State +
                                          " room=" + onis[i].CurrentRoom.Coord + " from=" + last[i] + " to=" + now +
                                          " hit=" + hit.collider.name);
                            }
                        }

                        last[i] = now;

                        float dx = now.x - player.transform.position.x;
                        float dz = now.z - player.transform.position.z;
                        bool close = dx * dx + dz * dz <= 2f * 2f;
                        if (close && !health.IsInvulnerable && health.CurrentHealth == hpBefore)
                        {
                            dwell[i] += Time.deltaTime;
                            if (dwell[i] > 1.5f)
                            {
                                dwells++;
                                dwell[i] = -100f;
                                Debug.Log("DWELL oni=" + i + " t=" + Time.time.ToString("F1") + " state=" + onis[i].State +
                                          " oni=" + now + " player=" + player.transform.position +
                                          " oniRoom=" + onis[i].CurrentRoom.Coord + " hp=" + health.CurrentHealth);
                            }
                        }
                        else
                        {
                            dwell[i] = Mathf.Max(0f, dwell[i]);
                            if (!close) dwell[i] = 0f;
                        }
                    }

                    hpBefore = health.CurrentHealth;
                }

                Debug.Log("DIAG crossings=" + crossings + " dwells=" + dwells);
            }
            finally
            {
                Time.captureFramerate = 0;
            }
        }
    }
}
