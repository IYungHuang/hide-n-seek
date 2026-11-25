using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Diagnostic (by name): where the cooling tower of each room stands against the room's doors, and the Breaker's nav grid in front of each
    /// door (seed 15, floor 3: a Breaker stood between door (0,2)-(1,1) and the tower, 2026-11-22).
    /// </summary>
    public class TowerByDoorDiagTests : GrabArenaTests
    {
        [TearDown]
        public void TowerTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.StartFloor = 1;
        }

        [UnityTest, Explicit]
        public IEnumerator DiagTowersInFrontOfDoors([Values(15UL, 639298394083414540UL, 639305935692942430UL)] ulong seed)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = seed;
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(1);
            game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            BodySpec breaker = DoorwayClearance.WidestOni();
            var log = new StringBuilder($"TOWERDOOR seed {seed} widest clearance {breaker.ClearanceRadius(0f, float.MaxValue):F2}:");
            foreach (Collider tower in Object.FindObjectsOfType<Collider>())
            {
                if (tower.name != "Prop_CoolingTower" || !(tower is BoxCollider box))
                {
                    continue;
                }

                Room room = map.Nearest(tower.bounds.center);
                WallBlock block = NavBlocks.Block(box);
                RoomNavGrid grid = NavBlocks.Grid(map, room, breaker, 1f);
                foreach (Door door in map.Doors)
                {
                    if (!door.RoomA.Equals(RoomMap.ToId(room)) && !door.RoomB.Equals(RoomMap.ToId(room)))
                    {
                        continue;
                    }

                    Vector3 inward = room.Center - door.Midpoint; inward.y = 0f; inward.Normalize();
                    Vector3 aside = Vector3.Cross(Vector3.up, inward);
                    // How near the tower's box comes to the door's axis, and how far in that is.
                    float nearest = float.MaxValue, at = 0f;
                    for (float d = 0f; d <= 4.5f; d += 0.05f)
                    {
                        Vector3 p = door.Midpoint + inward * d;
                        float dist = block.DistanceTo(p.x, p.z);
                        if (dist < nearest) { nearest = dist; at = d; }
                    }

                    if (nearest > 1.5f)
                    {
                        continue;
                    }

                    log.Append($"\n room {RoomMap.ToId(room)} door {door.name} tower box {box.transform.TransformPoint(box.center)} size {Vector3.Scale(box.size, box.transform.lossyScale)} yaw {box.transform.eulerAngles.y:F0}: nearest to the axis {nearest:F2} m at {at:F2} m in");
                    var sb = new StringBuilder("\n  grid (Breaker), rows = metres in from the door 0..4.5, columns = aside -2.5..2.5, # blocked . free T tower box:");
                    for (float d = 0f; d <= 4.5f; d += 0.25f)
                    {
                        sb.Append($"\n  {d,4:F2} ");
                        for (float s = -2.5f; s <= 2.5f; s += 0.25f)
                        {
                            Vector3 p = door.Midpoint + inward * d + aside * s;
                            bool inTower = block.DistanceTo(p.x, p.z) <= 0f;
                            char c = grid == null ? '?' : grid.IsBlocked(p.x, p.z, true) ? '#' : '.';
                            sb.Append(inTower ? (c == '.' ? 'T' : 't') : c);
                        }
                    }

                    log.Append(sb);
                }
            }

            Debug.Log(log.ToString());
        }
    }
}
