using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Wall-mounted breaker switch (Plan C-6) that toggles a room between Normal and Blackout on a single tap (E).
    /// Mounted at 1.35 m height beside a doorway frame with zero floor footprint.
    /// </summary>
    public sealed class WallBreakerSwitch : MonoBehaviour
    {
        private static readonly List<WallBreakerSwitch> allSwitches = new List<WallBreakerSwitch>();

        private static Material housingMat;
        private static Material onLedMat;
        private static Material offLedMat;
        private static Material faultLedMat;

        public RoomLightingController Lighting { get; private set; }
        public Room Room { get; private set; }
        private Renderer ledRenderer;
        private Transform leverPivot;

        private void OnEnable()
        {
            if (!allSwitches.Contains(this))
            {
                allSwitches.Add(this);
            }
        }

        private void OnDisable()
        {
            allSwitches.Remove(this);
        }

        public static WallBreakerSwitch AttachTo(Room room, RoomLightingController lighting, Vector3 localPos, Quaternion localRot)
        {
            EnsureMaterials();

            var root = new GameObject("WallBreakerSwitch");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            Renderer foundLed = null;
            Transform foundLever = null;
            GameObject prefab = TerrainArtCatalog.LoadModel("WallBreakerSwitch");
            if (prefab != null)
            {
                GameObject model = Instantiate(prefab, root.transform, false);
                model.name = "WallBreakerModel";
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                {
                    DestroyImmediate(c);
                }

                TerrainArtCatalog.ApplyPropMaterials(model);

                Transform ledTr = FindChildRecursive(model.transform, "LedLens");
                if (ledTr != null) foundLed = ledTr.GetComponent<Renderer>();
                foundLever = FindChildRecursive(model.transform, "LeverPivot");
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "BreakerHousing";
                DestroyImmediate(box.GetComponent<Collider>());
                box.transform.SetParent(root.transform, false);
                box.transform.localScale = new Vector3(0.24f, 0.34f, 0.12f);
                Renderer boxRend = box.GetComponent<Renderer>();
                if (boxRend != null)
                {
                    boxRend.sharedMaterial = housingMat;
                }

                var led = GameObject.CreatePrimitive(PrimitiveType.Cube);
                led.name = "BreakerLed";
                DestroyImmediate(led.GetComponent<Collider>());
                led.transform.SetParent(root.transform, false);
                led.transform.localPosition = new Vector3(0f, 0.09f, 0.065f);
                led.transform.localScale = new Vector3(0.06f, 0.04f, 0.02f);
                foundLed = led.GetComponent<Renderer>();
            }

            WallBreakerSwitch sw = root.AddComponent<WallBreakerSwitch>();
            sw.Room = room;
            sw.Lighting = lighting;
            sw.ledRenderer = foundLed;
            sw.leverPivot = foundLever;
            sw.RefreshLed();
            return sw;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindChildRecursive(root.GetChild(i), targetName);
                if (hit != null) return hit;
            }
            return null;
        }

        public bool TryInteract(PlayerRig actor)
        {
            if (Lighting == null || Lighting.State == null)
            {
                return false;
            }

            if (!Lighting.State.TryToggleBreaker(Time.time, out float noiseLevel))
            {
                return false;
            }

            Lighting.ApplyVisuals(Time.time);
            RefreshLed();
            ShadowLightPool.Instance?.RefreshNow();

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayFlashlightClick();
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Map != null && Room != null)
            {
                RoomId id = RoomMap.ToId(Room);
                game.Map.NoiseLog.Add(id, id, noiseLevel, transform.position, actor != null ? actor.Controller : null);
            }

            return true;
        }

        public static bool TryInteractNearest(PlayerRig actor, float maxDistance = 1.8f, float maxAngleDegrees = 70f)
        {
            if (actor == null || actor.Controller == null)
            {
                return false;
            }

            Vector3 eye = actor.Controller.PhysicalPosition + Vector3.up * 1.35f;
            Vector3 forward = actor.Controller.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 1e-4f)
            {
                forward.Normalize();
            }

            WallBreakerSwitch best = null;
            float bestDistSq = maxDistance * maxDistance;

            for (int i = 0; i < allSwitches.Count; i++)
            {
                WallBreakerSwitch sw = allSwitches[i];
                if (sw == null || !sw.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 delta = sw.transform.position - eye;
                float distSq = delta.sqrMagnitude;
                if (distSq > bestDistSq)
                {
                    continue;
                }

                Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                if (flat.sqrMagnitude > 0.04f && Vector3.Angle(forward, flat.normalized) > maxAngleDegrees)
                {
                    continue;
                }

                bestDistSq = distSq;
                best = sw;
            }

            return best != null && best.TryInteract(actor);
        }

        public void RefreshLed()
        {
            if (Lighting == null || Lighting.State == null)
            {
                return;
            }

            if (leverPivot != null)
            {
                float leverAngle = Lighting.State.Mode == RoomLightMode.Blackout ? -35f : 35f;
                leverPivot.localRotation = Quaternion.Euler(leverAngle, 0f, 0f);
            }

            if (ledRenderer == null)
            {
                return;
            }

            if (!Lighting.State.HasBreakerSwitch)
            {
                ledRenderer.sharedMaterial = faultLedMat;
            }
            else if (Lighting.State.Mode == RoomLightMode.Blackout)
            {
                ledRenderer.sharedMaterial = offLedMat;
            }
            else
            {
                ledRenderer.sharedMaterial = onLedMat;
            }
        }

        private static void EnsureMaterials()
        {
            if (housingMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            housingMat = new Material(standard) { name = "BreakerHousing", color = new Color(0.22f, 0.24f, 0.26f, 1f) };
            housingMat.SetFloat("_Metallic", 0.55f);

            onLedMat = new Material(standard) { name = "BreakerLedOn", color = new Color(0.15f, 0.90f, 0.30f, 1f) };
            onLedMat.EnableKeyword("_EMISSION");
            onLedMat.SetColor("_EmissionColor", new Color(0.15f, 0.90f, 0.30f));

            offLedMat = new Material(standard) { name = "BreakerLedOff", color = new Color(0.95f, 0.15f, 0.12f, 1f) };
            offLedMat.EnableKeyword("_EMISSION");
            offLedMat.SetColor("_EmissionColor", new Color(0.95f, 0.15f, 0.12f));

            faultLedMat = new Material(standard) { name = "BreakerLedFault", color = new Color(0.95f, 0.55f, 0.10f, 1f) };
            faultLedMat.EnableKeyword("_EMISSION");
            faultLedMat.SetColor("_EmissionColor", new Color(0.95f, 0.55f, 0.10f));
        }
    }
}
