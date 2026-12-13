using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Cold-war drum seismograph mounted in D-3 Observatory rooms (Plan D §2 / §7.1).
    /// Passively vibrates and flashes an alert LED when a HeavyOni (Standard/Breaker) moves nearby
    /// or when an external pulse (such as B-029 reconfig warning or future boss tremor) is triggered.
    /// </summary>
    public sealed class SeismographMonitor : MonoBehaviour
    {
        public float DetectionRange = 16f;
        public float HeavySpeedThreshold = 1.6f;

        public bool IsAlertActive { get; private set; }
        public float NeedleAmplitude { get; private set; }

        private Transform needleTransform;
        private Transform paperDrumTransform;
        private Renderer alertLedRenderer;
        private float externalPulseUntil;
        private float externalPulseIntensity;

        private static Material bodyMat;
        private static Material ledIdleMat;
        private static Material ledAlertMat;

        public static SeismographMonitor AttachTo(Room room, Vector3 localPos, Quaternion localRot)
        {
            EnsureMaterials();

            var root = new GameObject("SeismographMonitor");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            Transform foundNeedle = null;
            Transform foundDrum = null;
            Renderer foundLed = null;
            GameObject prefab = TerrainArtCatalog.LoadModel("SeismographConsole");
            if (prefab != null)
            {
                GameObject model = Instantiate(prefab, root.transform, false);
                model.name = "SeismographModel";
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                {
                    DestroyImmediate(c);
                }

                TerrainArtCatalog.ApplyPropMaterials(model);

                foundNeedle = FindChildRecursive(model.transform, "StylusPivot");
                foundDrum = FindChildRecursive(model.transform, "PaperDrum");
                Transform ledTr = FindChildRecursive(model.transform, "AlertLamp");
                if (ledTr != null) foundLed = ledTr.GetComponent<Renderer>();
            }
            else
            {
                var console = GameObject.CreatePrimitive(PrimitiveType.Cube);
                console.name = "SeismographDrum";
                DestroyImmediate(console.GetComponent<Collider>());
                console.transform.SetParent(root.transform, false);
                console.transform.localScale = new Vector3(0.45f, 0.28f, 0.26f);
                Renderer r = console.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = bodyMat;
                }

                var needle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                needle.name = "SeismographNeedle";
                DestroyImmediate(needle.GetComponent<Collider>());
                needle.transform.SetParent(root.transform, false);
                needle.transform.localPosition = new Vector3(0f, 0.16f, 0.08f);
                needle.transform.localScale = new Vector3(0.02f, 0.14f, 0.02f);
                foundNeedle = needle.transform;

                var led = GameObject.CreatePrimitive(PrimitiveType.Cube);
                led.name = "SeismographLed";
                DestroyImmediate(led.GetComponent<Collider>());
                led.transform.SetParent(root.transform, false);
                led.transform.localPosition = new Vector3(0.16f, 0.10f, 0.14f);
                led.transform.localScale = new Vector3(0.05f, 0.05f, 0.02f);
                foundLed = led.GetComponent<Renderer>();
            }

            SeismographMonitor monitor = root.AddComponent<SeismographMonitor>();
            monitor.needleTransform = foundNeedle;
            monitor.paperDrumTransform = foundDrum;
            monitor.alertLedRenderer = foundLed;
            monitor.RefreshVisuals(0f, false);
            return monitor;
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

        public void TriggerExternalPulse(float durationSeconds, float intensity = 1f)
        {
            externalPulseUntil = Mathf.Max(externalPulseUntil, Time.time + durationSeconds);
            externalPulseIntensity = Mathf.Clamp01(Mathf.Max(externalPulseIntensity, intensity));
        }

        private void Update()
        {
            EvaluateNow();
        }

        public void EvaluateNow()
        {
            float amp = 0f;
            if (Time.time <= externalPulseUntil)
            {
                amp = Mathf.Max(amp, externalPulseIntensity);
            }
            else
            {
                externalPulseIntensity = 0f;
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Onis != null)
            {
                float rangeSq = DetectionRange * DetectionRange;
                Vector3 pos = transform.position;
                for (int i = 0; i < game.Onis.Count; i++)
                {
                    OniController oni = game.Onis[i];
                    if (oni == null || !oni.isActiveAndEnabled)
                    {
                        continue;
                    }

                    if (oni.Archetype == OniArchetype.Stalker)
                    {
                        continue;
                    }

                    float distSq = (oni.PhysicalPosition - pos).sqrMagnitude;
                    if (distSq > rangeSq)
                    {
                        continue;
                    }

                    float speed = oni.PlanarVelocity.magnitude;
                    if (oni.Rigid != null)
                    {
                        Vector3 rv = oni.Rigid.linearVelocity;
                        speed = Mathf.Max(speed, new Vector2(rv.x, rv.z).magnitude);
                    }

                    if (speed >= HeavySpeedThreshold)
                    {
                        float proximity = 1f - Mathf.Clamp01(Mathf.Sqrt(distSq) / DetectionRange);
                        amp = Mathf.Max(amp, Mathf.Clamp01(0.45f + proximity * 0.55f));
                    }
                }
            }

            NeedleAmplitude = amp;
            IsAlertActive = amp > 0.25f;
            RefreshVisuals(amp, IsAlertActive);
        }

        private void RefreshVisuals(float amp, bool alert)
        {
            if (needleTransform != null)
            {
                float angle = Mathf.Sin(Time.time * 28f) * 35f * amp;
                needleTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            }

            if (paperDrumTransform != null)
            {
                float spinRate = alert ? 45f : 8f;
                paperDrumTransform.Rotate(spinRate * Time.deltaTime, 0f, 0f, Space.Self);
            }

            if (alertLedRenderer != null)
            {
                alertLedRenderer.sharedMaterial = alert ? ledAlertMat : ledIdleMat;
            }
        }

        private static void EnsureMaterials()
        {
            if (bodyMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            bodyMat = new Material(standard) { name = "SeismographBody", color = new Color(0.24f, 0.28f, 0.25f, 1f) };
            ledIdleMat = new Material(standard) { name = "SeismographIdle", color = new Color(0.15f, 0.45f, 0.22f, 1f) };
            ledAlertMat = new Material(standard) { name = "SeismographAlert", color = new Color(0.95f, 0.18f, 0.12f, 1f) };
            ledAlertMat.EnableKeyword("_EMISSION");
            ledAlertMat.SetColor("_EmissionColor", new Color(0.95f, 0.18f, 0.12f));
        }
    }
}
