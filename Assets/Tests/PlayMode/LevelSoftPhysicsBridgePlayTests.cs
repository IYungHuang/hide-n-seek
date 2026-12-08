using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class LevelSoftPhysicsBridgePlayTests : GrabArenaTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private ScriptedPlayerInput input;

        [TearDown]
        public void BridgeTearDown()
        {
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
        }

        private IEnumerator OnFloorOne()
        {
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 41UL;
            yield return Load(1);
            GrayboxBootstrap.PropsEnabled = false;
            game = GrayboxGame.Instance;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
        }

        private IEnumerator StandBefore(Door door, float distance)
        {
            Room room = door.GetComponentInParent<Room>();
            Vector3 outward = door.Midpoint - room.Center;
            outward.y = 0f;
            outward.Normalize();
            Vector3 at = door.Midpoint - outward * distance;
            rig.Controller.MoveTo(new Vector3(at.x, 0.1f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
        }

        [UnityTest]
        public IEnumerator FloorWalls_AutoRegisterAsSoftObstacleColliders_AndRepelNearbyTentacle()
        {
            yield return OnFloorOne();

            Assert.That(SoftObstacleCollider.ActiveObstacles.Count, Is.GreaterThan(10), "Maze walls should auto-register.");

            SoftObstacleCollider wallObs = SoftObstacleCollider.ActiveObstacles
                .FirstOrDefault(o => o != null && o.isActiveAndEnabled && o.gameObject.layer == GrayboxLayers.TallWall && o.Shape == SoftObstacleShape.Box);
            Assert.That(wallObs, Is.Not.Null, "Expected a TallWall SoftObstacleCollider.");

            SpringBox box = wallObs.ToSpringBox();
            var wallCenter = new Vector3(box.Center.X, box.Center.Y, box.Center.Z);
            var wallNormal = new Vector3(box.AxisZ.X, box.AxisZ.Y, box.AxisZ.Z);
            float halfThick = box.HalfExtents.Z;

            Vector3 spawnPos = wallCenter + wallNormal * (halfThick + 0.35f);
            spawnPos.y = 1.45f;

            var anchor = new GameObject("WallTestTentacleAnchor");
            anchor.transform.position = spawnPos;
            ActiveSoftChain tentacle = ActiveSoftChain.Spawn(
                "SoftObjects/Tentacle",
                "SoftObjects/Mat_Tentacle",
                anchor.transform,
                SoftMaterialKind.RubberWhip);
            Assert.That(tentacle, Is.Not.Null);
            tentacle.SetExternalWind(-wallNormal * 18f);

            for (int i = 0; i < 25; i++)
            {
                yield return null;
            }

            for (int i = 1; i < tentacle.NodeCount; i++)
            {
                Vector3 p = tentacle.GetNodeWorldPosition(i);
                float signedDist = Vector3.Dot(p - wallCenter, wallNormal);
                Assert.That(signedDist, Is.GreaterThanOrEqualTo(halfThick - 0.02f), $"Tentacle node {i} penetrated maze wall.");
            }

            Object.Destroy(anchor);
        }

        [UnityTest]
        public IEnumerator AbyssDraft_DrivesLocalSoftWindZone_StrongerWhenDoorPeeks()
        {
            yield return OnFloorOne();

            Door abyssDoor = game.Map.Doors.First(d => d.FacesNothing && d.Kind == DoorKind.StandardSwing);
            AbyssDraft draft = abyssDoor.GetComponent<AbyssDraft>();
            yield return StandBefore(abyssDoor, 1f);

            Assert.That(draft.WindZone, Is.Not.Null);
            Assert.That(draft.WindZone.enabled, Is.True);
            Vector3 samplePos = abyssDoor.Midpoint + Vector3.up * 1.3f;
            float shutWind = SoftWindZone.SampleTotalWind(samplePos, Time.time).magnitude;
            Assert.That(shutWind, Is.GreaterThan(0.1f));

            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(1.2f);

            Assert.That(draft.WindZone.BaseStrength, Is.GreaterThan(10f));
            float openWind = SoftWindZone.SampleTotalWind(samplePos, Time.time).magnitude;
            Assert.That(openWind, Is.GreaterThan(shutWind));

            // Interior door onto another room should not drive wind
            Door interiorDoor = game.Map.Doors.First(d => !d.FacesNothing && d.Kind == DoorKind.StandardSwing);
            AbyssDraft interiorDraft = interiorDoor.GetComponent<AbyssDraft>();
            yield return StandBefore(interiorDoor, 1f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(1.2f);
            Assert.That(interiorDraft.WindZone.enabled, Is.False);
        }
    }
}
