using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Headless chases in the real graybox (real maze, doors, both onis' AI, real controllers) with <see cref="EscapeBot"/>
    /// playing. It only reports; nothing here feeds back into any number (no win-rate tuning). Run by name:
    /// -testFilter ChaseSimulation. The report goes to Logs/chase-simulation.md.
    /// </summary>
    [Explicit("Long headless simulation; run by name")]
    public class ChaseSimulation
    {
        /// <summary>
        /// Median distance at which an oni first spotted a wandering (running) player, from DiscoveryDistances.
        /// Measured 2026-10-24 over 20 runs: median 6.9 m, quartiles 2.1–10.4 m (three runs were spotted on arrival).
        /// </summary>
        private const float StartDistance = 6.9f;

        private const int Trials = 40;
        private const float TrialSeconds = 60f;
        private const float ShakenSeconds = 10f;

        private GrayboxGame game;
        private PlayerController player;
        private List<OniController> onis;

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
        }

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            game = GrayboxGame.Instance;
            player = game.Player;
            onis = game.Onis;
            game.Health.MaxHealth = 999;
            game.Health.ResetHealth();
            Time.captureFramerate = 60;
        }

        private bool AnyChasing() => onis.Any(o => o.State == OniState.Chase);

        private bool AnySees() => onis.Any(o => o.CanSeePlayer);

        private float NearestOni() => onis.Min(o => Flat(o.transform.position, player.transform.position));

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private Room RandomRoom(SeededRandom random)
        {
            Room[] rooms = Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x * 100 + r.Coord.y).ToArray();
            return rooms[random.NextInt(rooms.Length)];
        }

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator DiscoveryDistances()
        {
            yield return Setup();
            List<float> distances = new List<float>();
            for (int run = 1; run <= 20; run++)
            {
                game.ResetRound();
                yield return null;
                EscapeBot bot = new EscapeBot(player, onis, game.Map, (ulong)run) { Evade = false };
                player.InputSource = bot;
                player.Teleport(RandomRoom(new SeededRandom((ulong)run * 31)).Center + Vector3.up * 0.1f);
                yield return null;

                float start = Time.time;
                while (!AnySees() && Time.time - start < 90f)
                {
                    yield return null;
                }

                if (AnySees())
                {
                    distances.Add(onis.Where(o => o.CanSeePlayer).Min(o => Flat(o.transform.position, player.transform.position)));
                }
            }

            distances.Sort();
            string line = distances.Count == 0
                ? "no sightings"
                : "first-sighting distance over " + distances.Count + " runs: median " + Median(distances).ToString("F1") +
                  " m, quartiles " + distances[distances.Count / 4].ToString("F1") + "–" +
                  distances[distances.Count * 3 / 4].ToString("F1") + " m";
            Debug.Log("CHASE-SIM " + line);
            Write("chase-discovery.md", "# Discovery distances\n\n" + line + "\n\n" +
                                        string.Join(", ", distances.Select(d => d.ToString("F1"))) + "\n");
            Assert.Greater(distances.Count, 0);
        }

        private struct Result
        {
            public string Outcome;
            public float Seconds;
            public float EndDistance;
            public float Walk;
            public float Run;
            public float Sprint;
            public int Doors;
            public int Spikes;
        }

        [UnityTest]
        [Timeout(7200000)]
        public IEnumerator Report()
        {
            yield return Setup();
            List<Result> results = new List<Result>();
            for (int trial = 1; trial <= Trials; trial++)
            {
                SeededRandom random = new SeededRandom((ulong)trial * 7919);
                game.ResetRound();
                yield return null;

                EscapeBot bot = new EscapeBot(player, onis, game.Map, (ulong)trial);
                player.InputSource = bot;
                Room room = RandomRoom(random);
                player.Teleport(room.Center + Vector3.up * 0.1f);
                OniController hunter = onis[0];
                PlaceInSight(hunter, room, random);
                yield return null;

                yield return RunTrial(bot, hunter, r => results.Add(r));
            }

            string report = BuildReport(results);
            Debug.Log("CHASE-SIM\n" + report);
            Write("chase-simulation.md", report);
            Assert.AreEqual(Trials, results.Count, "every trial ran to an end");
        }

        /// <summary>The hunter starts StartDistance away (or as far as a clear line allows), facing the bot.</summary>
        private void PlaceInSight(OniController hunter, Room room, SeededRandom random)
        {
            Vector3 me = player.transform.position + Vector3.up * player.Body.CameraHeight;
            Vector3 bestSpot = room.Center;
            float bestDistance = -1f;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float angle = random.NextFloat() * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                for (float d = StartDistance; d >= 3f; d -= 0.5f)
                {
                    Vector3 spot = player.transform.position + dir * d;
                    spot.y = 1f;
                    Vector3 eye = spot + Vector3.up * hunter.Body.EyeHeight;
                    bool clear = !Physics.Linecast(eye, me, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) ||
                                 hit.collider.GetComponentInParent<PlayerController>() != null;
                    if (!clear)
                    {
                        continue;
                    }

                    if (Physics.CheckSphere(spot, hunter.Body.Radius, ~0, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    if (d > bestDistance)
                    {
                        bestDistance = d;
                        bestSpot = spot;
                    }

                    break;
                }

                if (bestDistance >= StartDistance)
                {
                    break;
                }
            }

            hunter.ResetOni();
            hunter.transform.position = bestSpot;
            Vector3 face = player.transform.position - bestSpot;
            face.y = 0f;
            hunter.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
            Physics.SyncTransforms();
        }

        private IEnumerator RunTrial(EscapeBot bot, OniController hunter, System.Action<Result> done)
        {
            Result result = default;
            int health = game.Health.CurrentHealth;
            float start = Time.time;
            float calmSince = Time.time;
            int noiseSeen = game.Map.NoiseLog.TotalAdded;
            HashSet<long> counted = new HashSet<long>();

            while (true)
            {
                yield return null;
                float dt = Time.deltaTime;
                switch (bot.LastGait)
                {
                    case Gait.Walk: result.Walk += dt; break;
                    case Gait.Sprint: result.Sprint += dt; break;
                    default: result.Run += dt; break;
                }

                foreach (DoorNoiseLog.Entry entry in game.Map.NoiseLog.Entries)
                {
                    if (ReferenceEquals(entry.Source, player) && counted.Add(entry.Id))
                    {
                        result.Doors++;
                    }
                }

                if (game.Health.CurrentHealth < health)
                {
                    health = game.Health.CurrentHealth;
                    if (NearestOni() <= 2.2f)
                    {
                        result.Outcome = "caught";
                        break;
                    }

                    result.Spikes++;
                }

                if (AnyChasing() || AnySees())
                {
                    calmSince = Time.time;
                }
                else if (Time.time - calmSince >= ShakenSeconds)
                {
                    result.Outcome = "shaken";
                    break;
                }

                if (Time.time - start >= TrialSeconds)
                {
                    result.Outcome = "undecided";
                    break;
                }
            }

            result.Seconds = Time.time - start;
            result.EndDistance = NearestOni();
            done(result);
        }

        private static string BuildReport(List<Result> results)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Chase simulation");
            sb.AppendLine();
            sb.AppendLine("Report only: none of these numbers feed back into tuning.");
            sb.AppendLine();
            sb.AppendLine("Before (math model, straight line, no doors, 6 m start, old instant-speed rules): running " +
                          "the whole way was caught up to 4.1 m by 8 s then out-walked by the tired oni after 20 s; " +
                          "sprinting to empty was caught at 15 s; sprint 3 s then run was caught at 20 s.");
            sb.AppendLine();
            sb.AppendLine("Setup: one player bot (EscapeBot), two onis; one oni starts " + StartDistance +
                          " m away (or the farthest clear line) facing the bot, the other runs its normal AI. Caught = first oni hit; " +
                          "shaken = " + ShakenSeconds + " s with no oni chasing or seeing the bot; undecided = " + TrialSeconds + " s.");
            sb.AppendLine();
            int n = results.Count;
            foreach (string outcome in new[] { "shaken", "caught", "undecided" })
            {
                List<Result> group = results.Where(r => r.Outcome == outcome).ToList();
                sb.AppendLine("- " + outcome + ": " + group.Count + "/" + n + " (" + (100f * group.Count / Mathf.Max(1, n)).ToString("F0") + "%)" +
                              (group.Count > 0 ? ", median " + Median(group.Select(r => r.Seconds).ToList()).ToString("F1") + " s" : ""));
            }

            sb.AppendLine();
            sb.AppendLine("Medians over all trials: distance to nearest oni at the end " +
                          Median(results.Select(r => r.EndDistance).ToList()).ToString("F1") + " m; walk " +
                          Median(results.Select(r => r.Walk).ToList()).ToString("F1") + " s, run " +
                          Median(results.Select(r => r.Run).ToList()).ToString("F1") + " s, sprint " +
                          Median(results.Select(r => r.Sprint).ToList()).ToString("F1") + " s; doors pushed " +
                          Median(results.Select(r => (float)r.Doors).ToList()).ToString("F0") + "; spike hits (not counted as caught) " +
                          results.Sum(r => r.Spikes) + " total.");
            sb.AppendLine();
            sb.AppendLine("| # | outcome | s | end m | walk | run | sprint | doors |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            for (int i = 0; i < n; i++)
            {
                Result r = results[i];
                sb.AppendLine("| " + (i + 1) + " | " + r.Outcome + " | " + r.Seconds.ToString("F1") + " | " + r.EndDistance.ToString("F1") +
                              " | " + r.Walk.ToString("F1") + " | " + r.Run.ToString("F1") + " | " + r.Sprint.ToString("F1") + " | " + r.Doors + " |");
            }

            return sb.ToString();
        }

        private static float Median(List<float> values)
        {
            if (values.Count == 0)
            {
                return 0f;
            }

            List<float> sorted = values.OrderBy(v => v).ToList();
            return sorted[sorted.Count / 2];
        }

        private static void Write(string file, string text)
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", file), text);
        }
    }
}
