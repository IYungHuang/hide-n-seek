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
            Room chapelRoom = null;
            Room wardRoom = null;
            LadderVolume anyLadder = null;

            foreach (Room r in Object.FindObjectsOfType<Room>())
            {
                if (spawnRoom == null && Vector3.Distance(r.Center, rig.Controller.PhysicalPosition) < 8f)
                {
                    spawnRoom = r;
                }
                if (r.TryGetComponent(out RoomArchetypeTag tag))
                {
                    if (chapelRoom == null && tag.Archetype == RoomArchetypeId.SubterraneanChapel) chapelRoom = r;
                    if (wardRoom == null && tag.Archetype == RoomArchetypeId.QuarantineWard) wardRoom = r;
                }
            }

            if (LadderVolume.All.Count > 0)
            {
                anyLadder = LadderVolume.All[0];
            }

            // Shot 1: Spawn Industrial Room (look toward center + doorway + ceiling beams)
            if (spawnRoom != null)
            {
                yield return CaptureView(rig, spawnRoom.Center + new Vector3(-3.6f, 0.05f, -3.6f), spawnRoom.Center + new Vector3(1.5f, 1.9f, 2.5f), "01_spawn_industrial.png");
            }

            // Shot 2: D-6 Subterranean Chapel (standing at entrance aisle looking toward altar, chalice, pews & hanging censer)
            if (chapelRoom != null)
            {
                Transform setpiece = chapelRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : chapelRoom.transform.rotation;
                Vector3 pos = chapelRoom.Center + rot * new Vector3(0.0f, 0.05f, -4.4f);
                Vector3 lookAt = chapelRoom.Center + rot * new Vector3(0.0f, 1.65f, 1.85f);
                yield return CaptureView(rig, pos, lookAt, "02_d6_chapel.png");
            }

            // Shot 3: D-7 Quarantine Ward (looking across staggered hospital beds, medical carts & curtains)
            if (wardRoom != null)
            {
                Transform setpiece = wardRoom.transform.Find("HeroSetpiece");
                Quaternion rot = setpiece != null ? setpiece.rotation : wardRoom.transform.rotation;
                Vector3 pos = wardRoom.Center + rot * new Vector3(0.4f, 0.05f, -4.4f);
                Vector3 lookAt = wardRoom.Center + rot * new Vector3(-0.4f, 1.35f, 1.2f);
                yield return CaptureView(rig, pos, lookAt, "03_d7_ward.png");
            }

            // Shot 4: Standing right in front of a vertical ladder (verifies HUD prompt + ladder visibility)
            if (anyLadder != null)
            {
                Vector3 ladderPos = anyLadder.BottomWorld;
                Vector3 toCenter = (anyLadder.Room.Center - ladderPos);
                toCenter.y = 0f;
                Vector3 standPos = ladderPos + toCenter.normalized * 1.05f;
                standPos.y = 0.05f;
                Vector3 lookAt = ladderPos + Vector3.up * 1.75f;
                yield return CaptureView(rig, standPos, lookAt, "04_ladder_prompt.png");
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
