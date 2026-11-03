using System.Collections;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Shared setup for tests with physical props: the maze without its own props, one player, every oni off, and helpers
    /// that spawn a prop in the spawn room and wait for it to come to rest.
    /// </summary>
    public abstract class PropArenaTests : GrabArenaTests
    {
        protected RoomMap map;

        protected IEnumerator PropArena(int players = 1, bool keepOni = false)
        {
            yield return Load(players);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            map = game.Map;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            // The test's oni stays (switched off unless kept); the others leave the maze, since a switched-off oni still has
            // a body (capsule and, for a heavy one, chest armour) that can stand in the way the test measures.
            foreach (OniController each in onis)
            {
                if (each != oni)
                {
                    each.gameObject.SetActive(false);
                }
                else if (!keepOni)
                {
                    each.enabled = false;
                }
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
        }

        /// <summary>A point in the spawn room, <paramref name="x"/> and <paramref name="z"/> metres from its centre, on the floor.</summary>
        protected Vector3 InSpawnRoom(float x, float z)
        {
            Vector3 centre = game.SpawnPosition;
            return new Vector3(centre.x + x, 0f, centre.z + z);
        }

        protected PhysicalProp SpawnProp(PropKind kind, Vector3 position, float yaw = 0f)
        {
            GameObject root = GrayboxProps.Spawn(kind, position, false, yaw, map, null, null, null);
            return root.GetComponent<PhysicalProp>();
        }

        /// <summary>Takes the floor friction off a prop so it slides on at the speed it was given (a hard sliding start would trip it).</summary>
        protected static void Frictionless(PhysicalProp prop)
        {
            foreach (Collider each in prop.GetComponentsInChildren<Collider>())
            {
                each.sharedMaterial.dynamicFriction = 0f;
                each.sharedMaterial.staticFriction = 0f;
            }
        }

        protected int BlocksInSpawnRoom() => map.PropsIn(RoomMap.ToId(map.Nearest(game.SpawnPosition))).Count;

        /// <summary>Waits until the prop is asleep and its settle time has passed (its blocks are registered), or the time is up.</summary>
        protected IEnumerator Settled(PhysicalProp prop, float seconds)
        {
            yield return Seconds(0.2f);
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                if (prop.Body.IsSleeping())
                {
                    yield return Seconds(PhysicalProp.SettleSeconds + 0.15f);
                    yield break;
                }

                yield return null;
            }
        }
    }
}
