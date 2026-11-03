using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand (D-067): a Stalker drags and throws the player; the player's own view and an outside view are shot through the fall,
    /// the lie, the rise and the unsteady stand (needs a graphics device; folder in HIDENSEEK_SHOTS).
    /// </summary>
    /// <summary>Runs one queued action at the end of LateUpdate (after the body view's), then clears it.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class LateShooter : MonoBehaviour
    {
        public System.Action Next;

        private void LateUpdate()
        {
            System.Action act = Next;
            Next = null;
            act?.Invoke();
        }
    }

    [Explicit("writes screenshots; run by name")]
    public class FlingShotsTests : GrabArenaTests
    {
        private string folder;

        private void Render(Camera camera, string file)
        {
            RenderTexture target = new RenderTexture(720, 540, 24);
            RenderTexture before = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(720, 540, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 720, 540), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = before;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
        }

        [UnityTest]
        public IEnumerator ThrowFallRiseShots()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.BodiesEnabled = true;
            yield return Arena();
            oni.ApplyArchetype(OniArchetype.Stalker);
            Stand(rig, 1f, 0f);
            Room here = game.Map.Nearest(oni.transform.position);
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(here.Neighbors[0]) };
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            yield return Until(() => rig.Grab.LastFlung, 4f);
            float thrownAt = Time.time;
            Camera outside = new GameObject("OutsideCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 50f;
            outside.cullingMask = ~0;
            var log = new System.Text.StringBuilder("[FlingShots]");
            LateShooter shooter = new GameObject("LateShooter").AddComponent<LateShooter>();
            foreach (float at in new[] { 0.3f, 0.8f, 1.3f, 2.2f, 3.2f, 4.2f, 5.2f })
            {
                while (Time.time - thrownAt < at)
                {
                    yield return null;
                }


                PlayerBodyView body = rig.GetComponentInChildren<PlayerBodyView>();
                Animator anim = body != null ? body.GetComponentInChildren<Animator>() : null;
                Transform headBone = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 cf = rig.Camera.transform.forward;
                float floorY = rig.Controller.PhysicalPosition.y - rig.Controller.CurrentHeight * 0.5f;
                log.Append($"\n  t {at:F1}: down {rig.Grab.IsKnockedDown} rising {rig.Grab.IsRising} unsteady {rig.Grab.IsUnsteady} head camera {(body != null ? body.HeadCameraWeight : -1f):F2} " +
                           $"eye above floor {rig.Camera.transform.position.y - floorY:F2} head above floor {(headBone != null ? headBone.position.y - floorY : -1f):F2} look down {Mathf.Asin(-cf.y) * Mathf.Rad2Deg:F0} deg " +
                           $"state {(anim != null ? (anim.GetCurrentAnimatorStateInfo(0).IsName("Fall") ? "Fall" : anim.GetCurrentAnimatorStateInfo(0).IsName("Rise") ? "Rise" : anim.GetCurrentAnimatorStateInfo(0).IsName("Unsteady") ? "Unsteady" : "other") : "-")}");
                // Shot after every LateUpdate (where the body view puts the eyes on the head); a coroutine resumes before it, and
                // batchmode never yields WaitForEndOfFrame.
                string own = Path.Combine(folder, $"fling_{at * 10:00}_own.png");
                string outsideFile = Path.Combine(folder, $"fling_{at * 10:00}_outside.png");
                bool shot = false;
                shooter.Next = () =>
                {
                    Render(rig.Camera, own);
                    Vector3 p = rig.Controller.PhysicalPosition;
                    outside.transform.position = p + new Vector3(0.6f, 4.5f, 0.6f);
                    outside.transform.LookAt(p + Vector3.down * 0.3f);
                    Render(outside, outsideFile);
                    shot = true;
                };
                while (!shot)
                {
                    yield return null;
                }
            }

            Debug.Log(log.ToString());
            Object.Destroy(outside.gameObject);
        }
    }
}
