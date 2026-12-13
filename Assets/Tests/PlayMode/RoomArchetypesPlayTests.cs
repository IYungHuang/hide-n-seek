using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class RoomArchetypesPlayTests
    {
        private GrayboxGame game;
        private PlayerRig rig;
        private PlayerController player;
        private OniController oni;
        private RoomMap map;

        private IEnumerator Setup()
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            game = Object.FindObjectOfType<GrayboxGame>();
            map = game.Map;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            oni = onis[0];
            for (int i = 1; i < onis.Length; i++)
            {
                onis[i].gameObject.SetActive(false);
            }

            rig = game.Players[0];
            player = rig.Controller;
            rig.Health.MaxHealth = 999;
            rig.Health.ResetHealth();
            rig.Pressure.SetSafeSeconds(100000f);
            player.InputSource = new ScriptedPlayerInput();
            Time.captureFramerate = 60;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.InteriorStructuresEnabled = false;
            GrayboxBootstrap.FloorSurfacesEnabled = false;
            GrayboxBootstrap.LightingZonesEnabled = false;
            GrayboxBootstrap.RoomArchetypesEnabled = false;
            GrayboxBootstrap.VentsAndLaddersEnabled = false;
        }

        [UnityTest]
        public IEnumerator ArchetypeFloorSpawnsUnifiedRoomsAndRetiresStandaloneLowPassage()
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = 52UL;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.FloorSurfacesEnabled = true;
            GrayboxBootstrap.LightingZonesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            yield return Setup();

            RoomArchetypeTag[] tags = Object.FindObjectsOfType<RoomArchetypeTag>();
            Assert.GreaterOrEqual(tags.Length, 12, "All rooms on Floor 3 must receive a RoomArchetypeTag.");

            var stencils = new HashSet<string>();
            Room movingRoom = null;
            for (int i = 0; i < tags.Length; i++)
            {
                Assert.IsTrue(stencils.Add(tags[i].StencilCode), $"Duplicate stencil '{tags[i].StencilCode}' found.");
                Room r = tags[i].GetComponent<Room>();
                if (movingRoom == null && r != null && r.Platform != null && tags[i].transform.Find($"Stencil_{tags[i].StencilCode}") != null)
                {
                    movingRoom = r;
                }
            }

            // Standalone LowPassage must be retired when RoomArchetypesEnabled is active
            foreach (GameObject go in Object.FindObjectsOfType<GameObject>())
            {
                Assert.IsFalse(go.name.Contains("LowPassage"),
                    $"Standalone LowPassage '{go.name}' should be retired in Plan D rooms.");
            }

            ShadowLightPool pool = ShadowLightPool.Instance;
            Assert.IsNotNull(pool);
            pool.RefreshNow();
            Assert.LessOrEqual(pool.ActiveShadowLightCount, pool.MaxShadowLights,
                "ShadowLightPool must stay within its spotlight shadow budget.");

            // B-029 moving-room check: stencil landmark travels cleanly with RoomPlatform
            Assert.IsNotNull(movingRoom);
            RoomArchetypeTag movingTag = movingRoom.GetComponent<RoomArchetypeTag>();
            Transform sign = movingTag.transform.Find($"Stencil_{movingTag.StencilCode}");
            Vector3 initialLocal = sign.localPosition;
            Quaternion initialRot = sign.localRotation;

            ReconfigDirector.Settle(movingRoom, movingRoom.Cell, movingRoom.Turn + 2);
            movingRoom.Platform.MoveTo(movingRoom.Platform.transform.position + new Vector3(1.5f, 0f, -1.0f));
            Physics.SyncTransforms();

            Assert.Less(Vector3.Distance(sign.localPosition, initialLocal), 1e-4f);
            Assert.Less(Quaternion.Angle(sign.localRotation, initialRot), 0.05f);
        }

        [UnityTest]
        public IEnumerator ObservatorySeismographAlertsOnNearbyHeavyOniMotion()
        {
            yield return Setup();

            Room room = map.Get(new RoomId(1, 1));
            SeismographMonitor monitor = SeismographMonitor.AttachTo(room, Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(monitor);

            // Place Standard Oni nearby and give it forward velocity >= 1.6 m/s
            oni.ResetOni();
            oni.HoldOff(10f);
            oni.transform.position = room.Center + Vector3.back * 6f + Vector3.up;
            oni.Rigid.linearVelocity = Vector3.forward * 2.5f;
            Physics.SyncTransforms();

            monitor.EvaluateNow();
            Assert.IsTrue(monitor.IsAlertActive, "Seismograph must alert when HeavyOni moves fast nearby.");
            Assert.Greater(monitor.NeedleAmplitude, 0.4f);

            // Move Oni far away and stop
            oni.Rigid.linearVelocity = Vector3.zero;
            oni.transform.position = room.Center + Vector3.back * 32f + Vector3.up;
            Physics.SyncTransforms();

            monitor.EvaluateNow();
            Assert.IsFalse(monitor.IsAlertActive, "Seismograph must return to idle when no HeavyOni is nearby.");
        }
    }
}
