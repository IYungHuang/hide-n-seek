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

            Room spawnRoom = null;
            Room chapelNaveRoom = null;
            Room chapelAltarRoom = null;
            Room wardRoom = null;

            foreach (Room r in Object.FindObjectsOfType<Room>())
            {
                if (spawnRoom == null && Vector3.Distance(r.Center, rig.Controller.PhysicalPosition) < 8f)
                {
                    spawnRoom = r;
                }
                if (r.TryGetComponent(out RoomArchetypeTag tag))
                {
                    if (tag.Archetype == RoomArchetypeId.SubterraneanChapel)
                    {
                        bool hasAltar = r.transform.Find("HeroSetpiece/Chapel_AltarTable") != null;
                        if (hasAltar && chapelAltarRoom == null) chapelAltarRoom = r;
                        else if (!hasAltar && chapelNaveRoom == null) chapelNaveRoom = r;
                    }
                    if (wardRoom == null && tag.Archetype == RoomArchetypeId.QuarantineWard)
                    {
                        wardRoom = r;
                    }
                }
            }

            // Shot 1: 26m Merged MegaChapel Nave looking all the way down into the 8.5m vaulted Sanctuary Altar!
            Room chapelStart = chapelNaveRoom ?? chapelAltarRoom;
            if (chapelStart != null)
            {
                Transform setpiece = chapelStart.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : chapelStart.transform.rotation;
                Vector3 pos = chapelStart.Center + rot * new Vector3(0.0f, 0.05f, -4.8f);
                Vector3 lookAt = (chapelAltarRoom != null ? chapelAltarRoom.Center : chapelStart.Center) + rot * new Vector3(0.0f, 2.2f, 2.2f);
                yield return CaptureView(rig, pos, lookAt, "01_spawn_industrial.png");
            }

            // Shot 2: Looking UP in the 8.5m Vaulted Cathedral toward the suspended bronze censer & high vault beams
            if (chapelAltarRoom != null)
            {
                Transform setpiece = chapelAltarRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : chapelAltarRoom.transform.rotation;
                Vector3 pos = chapelAltarRoom.Center + rot * new Vector3(0.0f, 0.05f, -4.2f);
                Vector3 lookAt = chapelAltarRoom.Center + rot * new Vector3(0.0f, 3.6f, 2.2f);
                yield return CaptureView(rig, pos, lookAt, "02_d6_chapel.png");
            }

            // Shot 3: 26m Low-Ceiling (3.58m oppressive) Quarantine Ward looking down the merged hall
            if (wardRoom != null)
            {
                Transform setpiece = wardRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : wardRoom.transform.rotation;
                Vector3 pos = wardRoom.Center + rot * new Vector3(0.3f, 0.05f, -4.8f);
                Vector3 lookAt = wardRoom.Center + rot * new Vector3(-0.2f, 1.55f, 4.5f);
                yield return CaptureView(rig, pos, lookAt, "03_d7_ward.png");
            }

            // Shot 4: Standard 5.2m Industrial Spawn Room for scale comparison
            if (spawnRoom != null)
            {
                yield return CaptureView(rig, spawnRoom.Center + new Vector3(-3.6f, 0.05f, -3.6f), spawnRoom.Center + new Vector3(1.5f, 2.1f, 2.5f), "04_ladder_prompt.png");
            }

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
