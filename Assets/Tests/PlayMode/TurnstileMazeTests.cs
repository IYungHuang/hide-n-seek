using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Playtest 2026-10-29: a turnstile next to the spawn could not be passed. Over several generated mazes (props on, as in
    /// the real game), every turnstile must face from its entry room into its exit room and let a player walk through.
    /// </summary>
    public class TurnstileMazeTests : GrabArenaTests
    {
        private const int Mazes = 8;

        [UnityTest]
        public IEnumerator EveryTurnstileCanBeWalkedThroughFromItsEntryRoom()
        {
            bool props = GrayboxBootstrap.PropsEnabled;
            GrayboxBootstrap.PropsEnabled = true;
            var failures = new List<string>();
            int checkedCount = 0;
            try
            {
                for (int maze = 0; maze < Mazes; maze++)
                {
                    yield return Load(1);
                    GrayboxGame g = GrayboxGame.Instance;
                    foreach (OniController o in Object.FindObjectsOfType<OniController>())
                    {
                        o.enabled = false;
                    }

                    PlayerController player = g.Players[0].Controller;
                    var scripted = new ScriptedPlayerInput();
                    player.InputSource = scripted;
                    foreach (Door door in g.Map.Doors)
                    {
                        if (door == null || door.Kind != DoorKind.TurnstileGate)
                        {
                            continue;
                        }

                        checkedCount++;
                        Room from = g.Map.Get(door.RoomA);
                        Room to = g.Map.Get(door.RoomB);
                        string name = door.name + " seed " + g.Run.MasterSeed;
                        if (Vector3.Dot(from.Center - door.Midpoint, door.Normal) >= 0f || Vector3.Dot(to.Center - door.Midpoint, door.Normal) <= 0f)
                        {
                            failures.Add(name + ": faces the wrong way");
                            continue;
                        }

                        Vector3 start = door.Midpoint - door.Normal * 1.6f;
                        Teleport(player, new Vector3(start.x, from.Center.y + 0.1f, start.z));
                        player.transform.rotation = Quaternion.LookRotation(door.Normal);
                        Physics.SyncTransforms();
                        yield return null;

                        scripted.Current = new PlayerInputFrame { MoveY = 1f };
                        float until = Time.time + 5f;
                        while (Time.time < until && Vector3.Dot(player.transform.position - door.Midpoint, door.Normal) < 1f)
                        {
                            yield return null;
                        }

                        scripted.Current = default;
                        float through = Vector3.Dot(player.transform.position - door.Midpoint, door.Normal);
                        if (through < 1f)
                        {
                            failures.Add(name + ": stuck " + through.ToString("0.00") + " m past the gate");
                            continue;
                        }

                        // One way: from the far side, pressing back into the gate must not get through.
                        Vector3 back = door.Midpoint + door.Normal * 1.6f;
                        Teleport(player, new Vector3(back.x, to.Center.y + 0.1f, back.z));
                        player.transform.rotation = Quaternion.LookRotation(-door.Normal);
                        Physics.SyncTransforms();
                        yield return null;
                        scripted.Current = new PlayerInputFrame { MoveY = 1f };
                        yield return Seconds(2f);
                        scripted.Current = default;
                        if (Vector3.Dot(player.transform.position - door.Midpoint, door.Normal) < 0f)
                        {
                            failures.Add(name + ": walked back through from the exit side");
                        }
                    }
                }
            }
            finally
            {
                GrayboxBootstrap.PropsEnabled = props;
            }

            Assert.Greater(checkedCount, 0, "the mazes had turnstiles to check");
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }
    }
}
