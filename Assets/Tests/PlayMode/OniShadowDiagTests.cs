using System.Collections;
using System.IO;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Why no shadow shows under an oni: the lights and quality as the game sets them, and the oni's own shadow alone. Explicit, graphics, HIDENSEEK_SHOTS.</summary>
    public class OniShadowDiagTests : PropArenaTests
    {
        [TearDown]
        public void DiagTearDown() => GrayboxBootstrap.ArchetypesEnabled = false;

        [UnityTest, Explicit]
        public IEnumerator Report()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return PropArena(1, true);
            rig.Pressure.SetSafeSeconds(1000000f);
            oni.enabled = false;
            Room room = map.Nearest(game.SpawnPosition);
            oni.MoveTo(room.Center + Vector3.up * (oni.CurrentHeight * 0.5f + 0.05f));
            Teleport(rig.Controller, room.Center + new Vector3(3f, 0.05f, -3f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            var b = new StringBuilder("SHADOWDIAG\n");
            b.AppendLine($"quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} shadows {QualitySettings.shadows} distance {QualitySettings.shadowDistance} cascades {QualitySettings.shadowCascades} resolution {QualitySettings.shadowResolution} ambient {RenderSettings.ambientLight} mode {RenderSettings.ambientMode} fog {RenderSettings.fog} {RenderSettings.fogDensity}");
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type != LightType.Point || light.transform.parent == room.transform)
                {
                    b.AppendLine($"light {light.name} {light.type} enabled {light.enabled} intensity {light.intensity} shadows {light.shadows} strength {light.shadowStrength} euler {light.transform.eulerAngles} cullmask {light.cullingMask} render {light.renderMode} range {light.range}");
                }
            }

            foreach (Renderer r in oni.GetComponentsInChildren<Renderer>())
            {
                b.AppendLine($"oni renderer {r.name} {r.GetType().Name} enabled {r.enabled} cast {r.shadowCastingMode} receive {r.receiveShadows} layer {r.gameObject.layer} shader {r.sharedMaterial?.shader.name}");
            }

            foreach (Renderer r in rig.GetComponentsInChildren<Renderer>())
            {
                if (r is SkinnedMeshRenderer)
                {
                    b.AppendLine($"player renderer {r.name} enabled {r.enabled} cast {r.shadowCastingMode} layer {r.gameObject.layer}");
                }
            }

            // What lies straight toward the sun from the room's floor: a roof would put the whole floor in shadow.
            Light sun = null;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) sun = light;
            }

            foreach (Vector3 offset in new[] { Vector3.zero, new Vector3(3f, 0f, 3f), new Vector3(-3f, 0f, -3f) })
            {
                Vector3 from = room.Center + offset + Vector3.up * 0.1f;
                bool blocked = Physics.Raycast(from, -sun.transform.forward, out RaycastHit hit, 100f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
                b.AppendLine($"toward the sun from floor {offset}: {(blocked ? hit.collider.name + " at " + hit.distance.ToString("F1") : "open")}");
            }

            Debug.Log(b.ToString());
            File.WriteAllText(Path.Combine(folder, "shadow.txt"), b.ToString());

            Vector3 at = room.Center;
            Vector3 camAt = at + new Vector3(0f, 3.2f, -5.5f);
            Shoot(folder, "a_game_lights", camAt, at);
            Renderer[] renderers = oni.GetComponentsInChildren<Renderer>();
            ShadowCastingMode[] modes = new ShadowCastingMode[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                modes[i] = renderers[i].shadowCastingMode;
                renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

            Shoot(folder, "b_shadow_only", camAt, at);
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Point) light.enabled = false;
            }

            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0f;
            Shoot(folder, "c_shadow_only_sun_alone", camAt, at);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = modes[i];
            }

            Shoot(folder, "d_oni_sun_alone", camAt, at);
            float was = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = 150f;
            yield return null;
            Shoot(folder, "e_oni_sun_alone_far", camAt, at);
            QualitySettings.shadowDistance = was;
        }

        [UnityTest, Explicit]
        public IEnumerator FromTheFarSide([Values(OniArchetype.Breaker, OniArchetype.Stalker)] OniArchetype kind)
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return PropArena(1, true);
            rig.Pressure.SetSafeSeconds(1000000f);
            oni.gameObject.SetActive(false);
            OniController chosen = null;
            foreach (OniController each in Object.FindObjectsByType<OniController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (each.Archetype == kind && chosen == null) chosen = each;
            }

            chosen.gameObject.SetActive(true);
            chosen.enabled = false;
            Room room = map.Nearest(game.SpawnPosition);
            chosen.MoveTo(room.Center + Vector3.up * (chosen.CurrentHeight * 0.5f + 0.05f));
            Teleport(rig.Controller, room.Center + new Vector3(5f, 0.05f, -4f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.4f);
            Vector3 at = room.Center;
            // The game's lights as they are; the sun goes toward -x, +z, so the shadow falls on the side away from a camera at -z.
            Shoot(folder, kind + "_near_side", at + new Vector3(0f, 3f, -5.5f), at + Vector3.up);
            Shoot(folder, kind + "_far_side", at + new Vector3(-3.5f, 3f, 5f), at + Vector3.up * 0.5f);
            Shoot(folder, kind + "_above", at + new Vector3(-1.5f, 7.5f, 1.5f), at);
        }

        [UnityTest, Explicit]
        public IEnumerator PlayersOwnShadow()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            yield return PropArena(1);
            rig.Pressure.SetSafeSeconds(1000000f);
            oni.gameObject.SetActive(false);
            Room room = map.Nearest(game.SpawnPosition);
            Teleport(rig.Controller, room.Center + new Vector3(0f, 0.05f, -1f));
            // The sun goes toward -x, +z: the shadow lies ahead of a player facing that way.
            rig.Controller.FaceToward(new Vector3(-0.57f, 0f, 0.82f));
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.4f);
            int mask = rig.Camera.cullingMask;
            foreach (float pitch in new[] { 20f, 45f, 65f })
            {
                rig.Camera.transform.localEulerAngles = new Vector3(pitch, 0f, 0f);
                yield return new WaitForSeconds(0.1f);
                ShootMain(folder, "own_view_" + pitch);
            }

            Vector3 feet = rig.Controller.PhysicalPosition;
            Shoot(folder, "from_the_side", feet + new Vector3(-4f, 2.6f, -1f), feet + new Vector3(-0.3f, 0.5f, 0.5f), mask);
            input.Current.MoveY = 1f;
            yield return new WaitForSeconds(0.7f);
            Shoot(folder, "walking_from_the_side", rig.Controller.PhysicalPosition + new Vector3(-4f, 2.6f, -1f), rig.Controller.PhysicalPosition + new Vector3(-0.3f, 0.5f, 0.5f), mask);
        }

        private void ShootMain(string folder, string name)
        {
            Camera camera = rig.Camera;
            RenderTexture target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            Texture2D image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(90));
            Object.Destroy(target);
            Object.Destroy(image);
        }

        private static void Shoot(string folder, string name, Vector3 from, Vector3 to, int mask = 0)
        {
            GameObject go = new GameObject("DiagCam");
            Camera camera = go.AddComponent<Camera>();
            go.transform.position = from;
            go.transform.rotation = Quaternion.LookRotation(to - from);
            camera.fieldOfView = 60f;
            camera.cullingMask = mask != 0 ? mask : ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));
            RenderTexture target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(90));
            Object.Destroy(go);
            Object.Destroy(target);
            Object.Destroy(image);
        }
    }
}
