using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

namespace HideNSeek.Tests
{
    /// <summary>Measures how often bodies or the camera end up inside walls, posts or door leaves. Prints counts; does not assert.</summary>
    public class ClippingDiagnosticsTests
    {
        private static string Kind(Collider c)
        {
            string n = c.name;
            if (n.StartsWith("Leaf")) return "Leaf";
            if (n.StartsWith("DoorPost")) return "DoorPost";
            if (n.StartsWith("DoorBeam")) return "DoorBeam";
            if (n.StartsWith("Wall")) return "Wall";
            return null;
        }

        [UnityTest]
        [Explicit("Diagnostic: a ~2 minute simulation that prints counts, run by hand with -testFilter MeasureClipping")]
        [Timeout(900000)]
        public IEnumerator MeasureClipping()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            PlayerController player = Object.FindObjectOfType<PlayerController>();
            PlayerHealth health = Object.FindObjectOfType<PlayerHealth>();
            health.MaxHealth = 9999;
            health.ResetHealth();
            ScriptedPlayerInput input = new ScriptedPlayerInput();
            player.InputSource = input;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            Room[] rooms = Object.FindObjectsOfType<Room>();
            Camera cam = player.Cam;
            System.Random rng = new System.Random(99);
            Time.captureFramerate = 60;

            Dictionary<string, int> counts = new Dictionary<string, int>();
            Dictionary<string, string> first = new Dictionary<string, string>();
            Vector3[] last = new Vector3[onis.Length];
            for (int i = 0; i < onis.Length; i++) last[i] = onis[i].transform.position;
            Collider[] buffer = new Collider[32];

            void Note(string key, string detail)
            {
                counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
                if (!first.ContainsKey(key)) first[key] = detail;
            }

            float nextTurn = 0f;
            float nextTeleport = 0f;
            int frames = 60 * 240;
            for (int f = 0; f < frames; f++)
            {
                if (Time.time >= nextTeleport)
                {
                    nextTeleport = Time.time + 25f;
                    Room room = rooms[rng.Next(rooms.Length)];
                    player.Teleport(room.Center + Vector3.up * 0.1f);
                }

                if (Time.time >= nextTurn)
                {
                    nextTurn = Time.time + 0.8f + (float)rng.NextDouble();
                    player.transform.rotation = Quaternion.Euler(0f, rng.Next(360), 0f);
                    input.Current = new PlayerInputFrame { MoveY = 1f, Sprint = rng.NextDouble() < 0.5, Walk = rng.NextDouble() < 0.2 };
                }

                if (health.CurrentHealth < 5000) health.ResetHealth();
                yield return null;

                // Camera inside geometry.
                int n = Physics.OverlapSphereNonAlloc(cam.transform.position, 0.12f, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    string kind = Kind(buffer[k]);
                    if (kind != null) Note("camera in " + kind, "t=" + Time.time.ToString("F1") + " cam=" + cam.transform.position + " " + buffer[k].name);
                }

                // Player body overlapping door leaves or posts.
                Vector3 p = player.transform.position;
                n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.3f, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    string kind = Kind(buffer[k]);
                    if (kind != null) Note("player body in " + kind, "t=" + Time.time.ToString("F1") + " pos=" + p + " " + buffer[k].name);
                }

                for (int i = 0; i < onis.Length; i++)
                {
                    Vector3 now = onis[i].transform.position;
                    Vector3 prev = last[i];
                    last[i] = now;
                    if (Vector3.Distance(now, prev) > 2f) continue; // reset teleport

                    // Oni body inside geometry.
                    n = Physics.OverlapCapsuleNonAlloc(now + Vector3.up * -0.4f, now + Vector3.up * 0.9f, 0.4f, buffer, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                    {
                        string kind = Kind(buffer[k]);
                        if (kind != null && kind != "Leaf")
                            Note("oni " + i + " body in " + kind, "t=" + Time.time.ToString("F1") + " pos=" + now + " state=" + onis[i].State + " " + buffer[k].name);
                        else if (kind == "Leaf")
                            Note("oni " + i + " body in Leaf", "t=" + Time.time.ToString("F1") + " pos=" + now + " state=" + onis[i].State);
                    }

                    // Oni step crossing a wall or post between frames.
                    foreach (float h in new[] { 0.3f, 1.5f })
                    {
                        Vector3 a = new Vector3(prev.x, h, prev.z);
                        Vector3 b = new Vector3(now.x, h, now.z);
                        if ((b - a).sqrMagnitude < 1e-6f) continue;
                        if (Physics.Linecast(a, b, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
                        {
                            string kind = Kind(hit.collider);
                            if (kind != null && kind != "Leaf")
                                Note("oni " + i + " step crossed " + kind, "t=" + Time.time.ToString("F1") + " from=" + prev + " to=" + now + " state=" + onis[i].State);
                        }
                    }
                }
            }

            Time.captureFramerate = 0;
            Debug.Log("CLIPDIAG frames=" + frames + " seconds=" + Time.time.ToString("F0"));
            foreach (KeyValuePair<string, int> pair in counts)
            {
                Debug.Log("CLIPDIAG " + pair.Key + " = " + pair.Value + "   first: " + first[pair.Key]);
            }

            if (counts.Count == 0) Debug.Log("CLIPDIAG nothing detected");
        }
    }
}
