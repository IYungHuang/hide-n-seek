using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>A prop that hits a cracked wall adds its momentum; a player running into it does nothing (D-082).</summary>
    public class CrackImpactPlayTests : GrabArenaTests
    {
        private RoomMap map;
        private PlayerRig player;
        private ScriptedPlayerInput scripted;

        [TearDown]
        public void ImpactTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            Time.timeScale = 1f;
        }

        private ArrangedLayout Layout => (ArrangedLayout)map.Layout;

        private IEnumerator LoadFloor(ulong seed)
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            game = GrayboxGame.Instance;
            map = game.Map;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            player = game.Players[0];
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            player.Pressure.SetSafeSeconds(100000f);
        }

        private CrackedWall CrackAWall(out Room room)
        {
            foreach (Room each in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(each);
                for (int e = 0; e < 6; e++)
                {
                    ResolvedEdge edge = Layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && each.Edges[e]?.Panels != null)
                    {
                        map.RoomDoors.SetCracked(id, e, true);
                        game.Reconfig.SyncCracks();
                        CrackedWall crack = map.Cracks.Single(c => c.Room == each && c.LocalEdge == e);
                        crack.Dock();
                        room = each;
                        return crack;
                    }
                }
            }

            Assert.Fail("no wall to crack");
            room = null;
            return null;
        }

        private static void Frictionless(PhysicalProp prop)
        {
            foreach (Collider each in prop.GetComponentsInChildren<Collider>())
            {
                each.sharedMaterial.dynamicFriction = 0f;
                each.sharedMaterial.staticFriction = 0f;
            }
        }

        [UnityTest]
        public IEnumerator APropHittingTheWallAddsItsMomentum()
        {
            yield return LoadFloor(31UL);
            CrackedWall crack = CrackAWall(out Room room);
            Vector3 outward = crack.Normal;
            outward.y = 0f;
            outward.Normalize();
            Vector3 start = crack.Midpoint - outward * 3.5f;
            start.y = room.Center.y;
            GameObject root = GrayboxProps.Spawn(PropKind.SingleCylinder, start, false, 0f, map, null, null, null);
            PhysicalProp prop = root.GetComponent<PhysicalProp>();
            Frictionless(prop);
            yield return Seconds(0.3f);
            const float speed = 3f;
            prop.Body.linearVelocity = outward * speed;
            int noiseBefore = map.NoiseLog.TotalAdded;
            float begun = Time.time;
            while (Time.time - begun < 5f && crack.Damage <= 0f)
            {
                yield return null;
            }

            float expected = CrackRules.Damage(prop.Spec.Mass * speed);
            Assert.Greater(crack.Damage, 0f, "the prop hit the wall");
            Assert.AreEqual(expected, crack.Damage, expected * 0.15f, "mass times the speed it closed on the wall with, less the floor of a blow");
            Assert.IsFalse(crack.IsBroken);
            Assert.Greater(map.NoiseLog.TotalAdded, noiseBefore, "the hit is a noise (the prop's own)");
        }

        [UnityTest]
        public IEnumerator AFeatherLightPropDoesNothingToTheWall()
        {
            yield return LoadFloor(32UL);
            CrackedWall crack = CrackAWall(out Room room);
            Vector3 outward = crack.Normal;
            outward.y = 0f;
            outward.Normalize();
            Vector3 start = crack.Midpoint - outward * 2.5f;
            start.y = room.Center.y;
            PhysicalProp prop = GrayboxProps.Spawn(PropKind.SmallCrate, start, false, 0f, map, null, null, null).GetComponent<PhysicalProp>();
            Frictionless(prop);
            yield return Seconds(0.3f);
            prop.Body.linearVelocity = outward * 1.5f;
            yield return Seconds(2f);
            Assert.AreEqual(0f, crack.Damage, "15 kg at 1.5 m/s is under the floor of a blow");
        }

        [UnityTest]
        public IEnumerator APlayerRunningIntoItDoesNothing()
        {
            yield return LoadFloor(33UL);
            CrackedWall crack = CrackAWall(out Room room);
            Vector3 outward = crack.Normal;
            outward.y = 0f;
            outward.Normalize();
            Vector3 start = crack.Midpoint - outward * 5f;
            Teleport(player.Controller, new Vector3(start.x, 0.1f, start.z));
            player.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Sprint = true };
            yield return Seconds(3f);
            scripted.Current = default;
            Assert.Greater(Vector3.Dot(player.Controller.PhysicalPosition - crack.Midpoint, -outward), -0.1f);
            Assert.Less(Vector3.Dot(player.Controller.PhysicalPosition - crack.Midpoint, outward), 0.1f, "it ran into the wall and stopped");
            Assert.AreEqual(0f, crack.Damage);
            Assert.IsFalse(crack.IsBroken);
        }
    }
}
