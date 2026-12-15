using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests.PlayMode
{
    [TestFixture]
    [Explicit]
    public class LivePlaytestQaTests
    {
        private const string OutDir =
            "/Users/appgongyong/.gemini/antigravity/brain/293f1dbc-b939-4b56-9d3d-65d5063e56e4/scratch/qa_playtest_shots";

        private sealed class ScriptedWalkInput : IPlayerInput
        {
            public float MoveX;
            public float MoveY;
            public float LookX;
            public bool Sprint;

            public PlayerInputFrame Read()
            {
                return new PlayerInputFrame
                {
                    MoveX = MoveX,
                    MoveY = MoveY,
                    LookX = LookX,
                    Sprint = Sprint
                };
            }
        }

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.SeedOverride = null;
        }

        [UnityTest]
        public IEnumerator LiveGpuFullPlaytestAndFourRoomScreenshots()
        {
            Directory.CreateDirectory(OutDir);

            List<string> errorLogs = new List<string>();
            List<string> stallLogs = new List<string>();

            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    errorLogs.Add($"[{type}] {condition}\n{stackTrace}");
                }
                if (condition != null && condition.IndexOf("ONISTALL", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    stallLogs.Add(condition);
                }
            }

            Application.logMessageReceived += OnLog;
            try
            {
                // 1. Full boot from Title Menu (ModeSelect -> MapPreview -> Playing)
                GrayboxBootstrap.SkipMenu = false;
                GrayboxBootstrap.PlayerCount = 1;
                GrayboxBootstrap.StartFloor = 1;
                GrayboxBootstrap.PropsEnabled = true;
                GrayboxBootstrap.InteriorStructuresEnabled = true;
                GrayboxBootstrap.FloorSurfacesEnabled = true;
                GrayboxBootstrap.LightingZonesEnabled = true;
                GrayboxBootstrap.RoomArchetypesEnabled = true;
                GrayboxBootstrap.VentsAndLaddersEnabled = true;
                GrayboxBootstrap.ArchitecturalTrimEnabled = true;
                GrayboxBootstrap.SeedOverride = 639329088551997630UL;

                SceneManager.LoadScene("Graybox");
                yield return null;
                yield return null;
                yield return new WaitForSeconds(0.25f);

                GrayboxGame game = GrayboxGame.Instance;
                Assert.IsNotNull(game, "GrayboxGame.Instance is null after scene load.");
                MatchController match = UnityEngine.Object.FindObjectOfType<MatchController>();
                Assert.IsNotNull(match, "MatchController missing on Title screen.");
                Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase, "Expected ModeSelect phase at boot.");

                // Select Singleplayer (index 0) -> MapPreview
                match.ActivateMenu(0);
                yield return null;
                Assert.AreEqual(MatchPhase.MapPreview, game.Flow.Phase, "Expected MapPreview after selecting Singleplayer.");
                Assert.AreEqual(1, game.Flow.PlayerCount);

                // Ready up -> Playing
                game.SetReady(0, true);
                yield return null;
                yield return null;
                Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase, "Expected Playing phase after SetReady.");
                Assert.IsTrue(game.IsSimulationRunning, "Simulation should be running in Playing phase.");

                PlayerRig rig = game.Players[0];
                Assert.IsNotNull(rig, "PlayerRig[0] missing.");
                Assert.IsNotNull(rig.Controller, "PlayerController missing.");

                // 2. 5-second live simulation: player movement from Spawn + Oni_1/Oni_2 patrol check
                OniController[] onis = UnityEngine.Object.FindObjectsOfType<OniController>();
                Debug.Log($"[QAPlaytest] Found {onis.Length} Oni(s) in scene.");

                Vector3[] oniStart = new Vector3[onis.Length];
                Vector3[] oniPrev = new Vector3[onis.Length];
                float[] oniPathLen = new float[onis.Length];
                for (int i = 0; i < onis.Length; i++)
                {
                    oniStart[i] = onis[i].transform.position;
                    oniPrev[i] = oniStart[i];
                }

                // Point player slightly toward an open doorway or forward in spawn room
                Vector3 playerStart = rig.Controller.transform.position;
                Vector3 playerPrev = playerStart;
                float playerPathLen = 0f;

                Room spawnRoom = game.Map != null ? game.Map.Nearest(playerStart) : null;
                if (spawnRoom != null)
                {
                    // Face toward the nearest open door in spawn room so walking tests doorway traversal too
                    Door[] doors = UnityEngine.Object.FindObjectsOfType<Door>();
                    Door nearestDoor = null;
                    float bestD = float.MaxValue;
                    foreach (Door d in doors)
                    {
                        if (d.FacesNothing) continue;
                        float dist = Vector3.Distance(playerStart, d.transform.position);
                        if (dist < bestD && dist < 8.5f)
                        {
                            bestD = dist;
                            nearestDoor = d;
                        }
                    }
                    if (nearestDoor != null)
                    {
                        Vector3 toDoor = nearestDoor.transform.position - playerStart;
                        toDoor.y = 0f;
                        if (toDoor.sqrMagnitude > 0.01f)
                        {
                            Quaternion faceDoor = Quaternion.LookRotation(toDoor.normalized, Vector3.up);
                            rig.Controller.transform.rotation = faceDoor;
                            if (rig.Controller.Rigid != null) rig.Controller.Rigid.rotation = faceDoor;
                        }
                    }
                }

                IPlayerInput originalInput = rig.Controller.InputSource;
                ScriptedWalkInput scripted = new ScriptedWalkInput { MoveY = 1.0f, MoveX = 0.0f, Sprint = false };
                rig.Controller.InputSource = scripted;

                float simElapsed = 0f;
                const float simDuration = 5.0f;
                while (simElapsed < simDuration)
                {
                    // Walk forward for 2.5s, then strafe right + forward slightly to test smooth navigation
                    if (simElapsed > 2.5f && simElapsed < 3.5f)
                    {
                        scripted.MoveX = 0.6f;
                        scripted.MoveY = 0.8f;
                    }
                    else if (simElapsed >= 3.5f)
                    {
                        scripted.MoveX = -0.4f;
                        scripted.MoveY = 0.8f;
                    }

                    yield return null;
                    simElapsed += Time.deltaTime;

                    Vector3 pNow = rig.Controller.transform.position;
                    playerPathLen += Vector3.Distance(playerPrev, pNow);
                    playerPrev = pNow;

                    for (int i = 0; i < onis.Length; i++)
                    {
                        if (onis[i] != null)
                        {
                            Vector3 oNow = onis[i].transform.position;
                            oniPathLen[i] += Vector3.Distance(oniPrev[i], oNow);
                            oniPrev[i] = oNow;
                        }
                    }
                }

                rig.Controller.InputSource = originalInput;
                Vector3 playerEnd = rig.Controller.transform.position;
                float playerNetDisp = Vector3.Distance(playerStart, playerEnd);
                Debug.Log($"[QAPlaytest] Player start={playerStart:F2} end={playerEnd:F2} netDisp={playerNetDisp:F2}m pathLen={playerPathLen:F2}m phase={game.Flow.Phase}");

                for (int i = 0; i < onis.Length; i++)
                {
                    Vector3 oEnd = onis[i].transform.position;
                    float netDisp = Vector3.Distance(oniStart[i], oEnd);
                    Debug.Log($"[QAPlaytest] Oni[{i}] name={onis[i].gameObject.name} start={oniStart[i]:F2} end={oEnd:F2} netDisp={netDisp:F2}m pathLen={oniPathLen[i]:F2}m");
                }

                // 3. Freeze Oni for clean first-person inspection screenshots
                for (int i = 0; i < onis.Length; i++)
                {
                    if (onis[i] != null) onis[i].gameObject.SetActive(false);
                }

                // Locate the 4 required room types
                Room centralCoreRoom = null;
                Room zBaffleRoom = null;
                Room splitCatwalkRoom = null;

                foreach (Room r in UnityEngine.Object.FindObjectsOfType<Room>())
                {
                    RoomArchetypeTag tag = r.GetComponent<RoomArchetypeTag>();
                    RoomArchetypeId arch = tag != null ? tag.Archetype : RoomArchetypeId.Utility;
                    bool isSpawn = spawnRoom != null && r == spawnRoom;
                    bool hasShell = r.transform.Find("InteriorShell") != null;
                    Debug.Log($"[QAPlaytest] Room {r.gameObject.name} arch={arch} isSpawn={isSpawn} hasShell={hasShell} center={r.Center:F1}");

                    if (isSpawn || !hasShell) continue;

                    if (centralCoreRoom == null &&
                        (arch == RoomArchetypeId.Observatory ||
                         arch == RoomArchetypeId.QuarantineWard ||
                         arch == RoomArchetypeId.BlackoutSubstation))
                    {
                        centralCoreRoom = r;
                    }
                    else if (zBaffleRoom == null &&
                             (arch == RoomArchetypeId.Utility || arch == RoomArchetypeId.CagedInspection))
                    {
                        zBaffleRoom = r;
                    }
                    else if (splitCatwalkRoom == null &&
                             (arch == RoomArchetypeId.FloodedPump || arch == RoomArchetypeId.DrillingTunnel))
                    {
                        splitCatwalkRoom = r;
                    }
                }

                // Shot 1: Spawn 1965 Freight Elevator Vestibule
                if (spawnRoom != null)
                {
                    Transform shell = spawnRoom.transform.Find("InteriorShell");
                    Quaternion rot = shell != null ? shell.rotation : spawnRoom.transform.rotation;
                    Vector3 pos = spawnRoom.Center + rot * new Vector3(0.0f, 0.05f, 2.35f);
                    Vector3 lookAt = spawnRoom.Center + rot * new Vector3(0.0f, 1.60f, -2.85f);
                    yield return CaptureView(rig, pos, lookAt, "01_spawn_elevator.png");
                }

                // Shot 2: CentralCore (Observatory / QuarantineWard / BlackoutSubstation)
                if (centralCoreRoom != null)
                {
                    Transform shell = centralCoreRoom.transform.Find("InteriorShell");
                    Quaternion rot = shell != null ? shell.rotation : centralCoreRoom.transform.rotation;
                    Vector3 pos = centralCoreRoom.Center + rot * new Vector3(0.4f, 0.05f, -3.85f);
                    Vector3 lookAt = centralCoreRoom.Center + rot * new Vector3(0.0f, 1.50f, 0.6f);
                    yield return CaptureView(rig, pos, lookAt, "02_central_core.png");
                }

                // Shot 3: Z-Baffle (Utility / CagedInspection)
                if (zBaffleRoom != null)
                {
                    Transform shell = zBaffleRoom.transform.Find("InteriorShell");
                    Quaternion rot = shell != null ? shell.rotation : zBaffleRoom.transform.rotation;
                    Vector3 pos = zBaffleRoom.Center + rot * new Vector3(0.95f, 0.05f, -3.85f);
                    Vector3 lookAt = zBaffleRoom.Center + rot * new Vector3(-0.35f, 1.55f, 1.8f);
                    yield return CaptureView(rig, pos, lookAt, "03_z_baffle.png");
                }

                // Shot 4: SplitLevelCatwalk (FloodedPump / DrillingTunnel)
                if (splitCatwalkRoom != null)
                {
                    Transform shell = splitCatwalkRoom.transform.Find("InteriorShell");
                    Quaternion rot = shell != null ? shell.rotation : splitCatwalkRoom.transform.rotation;
                    Vector3 pos = splitCatwalkRoom.Center + rot * new Vector3(0.0f, 0.05f, -3.85f);
                    Vector3 lookAt = splitCatwalkRoom.Center + rot * new Vector3(0.45f, 1.45f, 1.4f);
                    yield return CaptureView(rig, pos, lookAt, "04_split_level_catwalk.png");
                }

                // Assertions
                Assert.AreEqual(0, errorLogs.Count, "Errors/Exceptions occurred during playtest:\n" + string.Join("\n---\n", errorLogs));
                Assert.AreEqual(0, stallLogs.Count, "ONISTALL detected:\n" + string.Join("\n", stallLogs));
                Assert.Greater(playerPathLen, 1.5f, $"Player barely moved from Spawn (pathLen={playerPathLen:F2}m, netDisp={playerNetDisp:F2}m).");
                Assert.GreaterOrEqual(onis.Length, 2, "Expected at least 2 Onis (Oni_1, Oni_2).");
                for (int i = 0; i < onis.Length; i++)
                {
                    Assert.Greater(oniPathLen[i], 0.5f, $"Oni[{i}] ({onis[i].gameObject.name}) stalled (pathLen={oniPathLen[i]:F2}m).");
                }
                Assert.IsNotNull(spawnRoom, "Spawn room not found.");
                Assert.IsNotNull(centralCoreRoom, "CentralCore room not found.");
                Assert.IsNotNull(zBaffleRoom, "ZBaffle room not found.");
                Assert.IsNotNull(splitCatwalkRoom, "SplitLevelCatwalk room not found.");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }
        }

        private static IEnumerator CaptureView(PlayerRig rig, Vector3 standPos, Vector3 lookTarget, string fileName)
        {
            rig.Controller.Teleport(standPos);
            Vector3 dir = lookTarget - (standPos + Vector3.up * 1.6f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float horiz = Mathf.Sqrt(dir.x * dir.x + dir.z * dir.z);
            float pitch = -Mathf.Atan2(dir.y, Mathf.Max(0.01f, horiz)) * Mathf.Rad2Deg;
            Quaternion bodyRot = Quaternion.Euler(0f, yaw, 0f);
            rig.Controller.transform.rotation = bodyRot;
            if (rig.Controller.Rigid != null)
            {
                rig.Controller.Rigid.rotation = bodyRot;
            }
            if (rig.Controller.Cam != null)
            {
                rig.Controller.Cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            Physics.SyncTransforms();

            ShadowLightPool pool = UnityEngine.Object.FindObjectOfType<ShadowLightPool>();
            if (pool != null) pool.RefreshNow();

            yield return null;
            yield return null;

            Camera cam = rig.Controller.Cam;
            Assert.IsNotNull(cam, "Player camera missing.");

            const int w = 1280;
            const int h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                string path = Path.Combine(OutDir, fileName);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log($"[QAPlaytest] Saved screenshot: {path}");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
