using System.Collections;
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
    public class VisualAuditCaptureTests
    {
        private const string OutDir = "/Users/appgongyong/.gemini/antigravity/brain/293f1dbc-b939-4b56-9d3d-65d5063e56e4/scratch/live_shots";

        [UnityTest]
        public IEnumerator CaptureFourFirstPersonViews()
        {
            Directory.CreateDirectory(OutDir);

            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.FloorSurfacesEnabled = true;
            GrayboxBootstrap.LightingZonesEnabled = true;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
            GrayboxBootstrap.VentsAndLaddersEnabled = true;
            GrayboxBootstrap.ArchitecturalTrimEnabled = true;
            GrayboxBootstrap.SeedOverride = 20261215UL;

            SceneManager.LoadScene("Graybox");
            yield return null;
            yield return null;
            yield return new WaitForSeconds(0.35f);

            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game, "GrayboxGame not initialized.");
            PlayerRig rig = game.Players[0];
            Assert.IsNotNull(rig);

            // Freeze Oni so they don't interrupt our visual inspection shots
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.gameObject.SetActive(false);
            }

            Room chapelNaveRoom = null;
            Room chapelAltarRoom = null;
            Room lavatoryStallRoom = null;
            Room lavatoryShowerRoom = null;
            Room atriumRoom = null;
            Room quarantineWardRoom = null;
            Room observatoryRoom = null;
            Room floodedPumpRoom = null;
            Room utilityRoom = null;
            Room anyOtherRoom = null;

            foreach (Room r in Object.FindObjectsOfType<Room>())
            {
                if (r.TryGetComponent(out RoomArchetypeTag tag))
                {
                    if (tag.Archetype == RoomArchetypeId.SubterraneanChapel)
                    {
                        bool hasAltar = r.transform.Find("HeroSetpiece/Chapel_AltarTable") != null;
                        if (hasAltar && chapelAltarRoom == null) chapelAltarRoom = r;
                        else if (!hasAltar && chapelNaveRoom == null) chapelNaveRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.SubterraneanLavatory)
                    {
                        bool hasStalls = r.transform.Find("HeroSetpiece/Lavatory_StallBackTileWall") != null;
                        if (hasStalls && lavatoryStallRoom == null) lavatoryStallRoom = r;
                        else if (!hasStalls && lavatoryShowerRoom == null) lavatoryShowerRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.VentilationAtrium && atriumRoom == null)
                    {
                        atriumRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.QuarantineWard && quarantineWardRoom == null)
                    {
                        quarantineWardRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.Observatory && observatoryRoom == null)
                    {
                        observatoryRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.FloodedPump && floodedPumpRoom == null)
                    {
                        floodedPumpRoom = r;
                    }
                    else if (tag.Archetype == RoomArchetypeId.Utility && utilityRoom == null)
                    {
                        utilityRoom = r;
                    }
                    else if (anyOtherRoom == null)
                    {
                        anyOtherRoom = r;
                    }
                }
                else if (anyOtherRoom == null)
                {
                    anyOtherRoom = r;
                }
            }

            // Shot 1: Polished 26m Mega-Cathedral (Red runner + 8.5m vault uplights + altar tapestry & giant iron cross)
            Room chapelStart = chapelNaveRoom ?? chapelAltarRoom ?? anyOtherRoom;
            if (chapelStart != null)
            {
                Transform setpiece = chapelStart.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : chapelStart.transform.rotation;
                Vector3 pos = chapelStart.Center + rot * new Vector3(0.0f, 0.05f, -4.4f);
                Vector3 lookAt = (chapelAltarRoom != null ? chapelAltarRoom.Center : chapelStart.Center) + rot * new Vector3(0.0f, 2.55f, 2.4f);
                yield return CaptureView(rig, pos, lookAt, "01_spawn_industrial.png");
            }

            // Shot 2: #7 3-Hex 12.5m Central Ventilation Atrium looking up at the 11m rotating exhaust fan & sweeping light beams
            GameObject atriumCenter = GameObject.Find("VentilationAtriumCenterpiece");
            if (atriumCenter != null && atriumRoom != null)
            {
                Vector3 c = atriumCenter.transform.position;
                Vector3 dir = (atriumRoom.Center - c);
                dir.y = 0f;
                Vector3 pos = c + dir.normalized * 7.8f;
                pos.y = 0.05f;
                Vector3 lookAt = c + Vector3.up * 6.2f;
                yield return CaptureView(rig, pos, lookAt, "02_d6_chapel.png");
            }
            else if (chapelAltarRoom != null)
            {
                Transform setpiece = chapelAltarRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : chapelAltarRoom.transform.rotation;
                Vector3 pos = chapelAltarRoom.Center + rot * new Vector3(0.0f, 0.05f, -3.6f);
                Vector3 lookAt = chapelAltarRoom.Center + rot * new Vector3(0.0f, 2.2f, 2.2f);
                yield return CaptureView(rig, pos, lookAt, "02_d6_chapel.png");
            }

            // Shot 3: #2 26m Low-Ceiling (3.25m) Subterranean Lavatory (or fallback QuarantineWard / Observatory / Utility)
            Room shot3Room = lavatoryStallRoom ?? quarantineWardRoom ?? observatoryRoom ?? utilityRoom ?? anyOtherRoom;
            if (shot3Room != null)
            {
                Transform setpiece = shot3Room.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : shot3Room.transform.rotation;
                Vector3 pos = shot3Room.Center + rot * new Vector3(0.25f, 0.05f, -4.2f);
                Vector3 lookAt = shot3Room.Center + rot * new Vector3(-0.25f, 1.35f, 2.4f);
                yield return CaptureView(rig, pos, lookAt, "03_d7_ward.png");
            }

            // Shot 4: #2 Decontamination Showers (or fallback LadderVolume / FloodedPump / Utility / Observatory)
            if (lavatoryShowerRoom != null)
            {
                Transform setpiece = lavatoryShowerRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : lavatoryShowerRoom.transform.rotation;
                Vector3 pos = lavatoryShowerRoom.Center + rot * new Vector3(0.15f, 0.05f, -4.2f);
                Vector3 lookAt = lavatoryShowerRoom.Center + rot * new Vector3(0.0f, 1.35f, 2.2f);
                yield return CaptureView(rig, pos, lookAt, "04_ladder_prompt.png");
            }
            else
            {
                LadderVolume ladder = Object.FindObjectOfType<LadderVolume>();
                if (ladder != null)
                {
                    Room ladderRoom = ladder.GetComponentInParent<Room>();
                    Vector3 ladderPos = ladder.transform.position;
                    Vector3 toCenter = ladderRoom != null ? (ladderRoom.Center - ladderPos) : Vector3.forward;
                    toCenter.y = 0f;
                    if (toCenter.sqrMagnitude < 0.01f) toCenter = Vector3.forward;
                    Vector3 pos = ladderPos + toCenter.normalized * 2.8f;
                    pos.y = (ladderRoom != null ? ladderRoom.Center.y : 0f) + 0.05f;
                    Vector3 lookAt = new Vector3(ladderPos.x, pos.y + 1.55f, ladderPos.z);
                    yield return CaptureView(rig, pos, lookAt, "04_ladder_prompt.png");
                }
                else
                {
                    Room shot4Room = floodedPumpRoom ?? utilityRoom ?? observatoryRoom ?? quarantineWardRoom ?? anyOtherRoom;
                    if (shot4Room != null)
                    {
                        Transform setpiece = shot4Room.transform.Find("HeroSetpiece");
                        Quaternion rot = setpiece != null ? setpiece.rotation : shot4Room.transform.rotation;
                        Vector3 pos = shot4Room.Center + rot * new Vector3(0.15f, 0.05f, -4.0f);
                        Vector3 lookAt = shot4Room.Center + rot * new Vector3(0.0f, 1.45f, 2.2f);
                        yield return CaptureView(rig, pos, lookAt, "04_ladder_prompt.png");
                    }
                }
            }

            Assert.IsTrue(File.Exists(Path.Combine(OutDir, "01_spawn_industrial.png")), "01_spawn_industrial.png was not written.");
            Assert.IsTrue(File.Exists(Path.Combine(OutDir, "02_d6_chapel.png")), "02_d6_chapel.png was not written.");
            Assert.IsTrue(File.Exists(Path.Combine(OutDir, "03_d7_ward.png")), "03_d7_ward.png was not written.");
            Assert.IsTrue(File.Exists(Path.Combine(OutDir, "04_ladder_prompt.png")), "04_ladder_prompt.png was not written.");

            GrayboxBootstrap.SeedOverride = null;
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

            // Refresh reflection probe and let shadow pool pick up the current room
            ShadowLightPool pool = Object.FindObjectOfType<ShadowLightPool>();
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
                Debug.Log($"[VisualAuditCapture] Saved {path}");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
