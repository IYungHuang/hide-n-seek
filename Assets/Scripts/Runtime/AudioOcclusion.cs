using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Real-time 3D wall occlusion filter for monsters (Onis) and 3D threat emitters.
    /// Forces <see cref="AudioSource.spatialBlend"/> to 1.0, attaches an <see cref="AudioLowPassFilter"/>,
    /// and linecasts every 0.12s against <see cref="GrayboxLayers.TallWall"/> to muffle sound behind solid walls
    /// (520 Hz) and snap open to full clarity (22000 Hz) upon direct line-of-sight.
    /// </summary>
    public sealed class AudioOcclusion : MonoBehaviour
    {
        public float CheckInterval = 0.12f;
        public float OccludedCutoffHz = 520f;
        public float ClearCutoffHz = 22000f;
        public float SmoothSpeed = 10f;
        public float SourceHeightOffset = 1.2f;

        /// <summary>True when a solid <see cref="GrayboxLayers.TallWall"/> currently blocks line-of-sight to the nearest player camera.</summary>
        public bool IsOccluded { get; private set; }

        /// <summary>Current smoothed low-pass filter cutoff frequency in Hz.</summary>
        public float CurrentCutoffHz { get; private set; }

        private AudioLowPassFilter lowPassFilter;
        private float nextCheckTime;
        private static readonly int WallMask = 1 << GrayboxLayers.TallWall;

        /// <summary>
        /// Attaches (or reuses) <see cref="AudioOcclusion"/> on <paramref name="target"/>,
        /// configuring its 3D <see cref="AudioSource"/>(s) and <see cref="AudioLowPassFilter"/>.
        /// </summary>
        public static AudioOcclusion AttachTo(GameObject target)
        {
            if (target == null)
            {
                return null;
            }

            AudioOcclusion occlusion = target.GetComponent<AudioOcclusion>();
            if (occlusion == null)
            {
                occlusion = target.AddComponent<AudioOcclusion>();
            }

            occlusion.EnsureAudioSetup();
            return occlusion;
        }

        private void Awake()
        {
            EnsureAudioSetup();
        }

        private void Start()
        {
            // Re-enforce spatialBlend = 1.0f in case sibling components (e.g. OniFootsteps/OniBreath)
            // added AudioSources during Awake() after AttachTo() was invoked.
            EnsureAudioSetup();
        }

        private void EnsureAudioSetup()
        {
            AudioSource primary = GetComponent<AudioSource>();
            AudioSource[] allSources = GetComponentsInChildren<AudioSource>(true);
            if (allSources != null)
            {
                for (int i = 0; i < allSources.Length; i++)
                {
                    if (allSources[i] != null)
                    {
                        allSources[i].spatialBlend = 1.0f;
                        if (primary == null)
                        {
                            primary = allSources[i];
                        }
                    }
                }
            }

            if (primary == null)
            {
                // Do not attach AudioLowPassFilter without an AudioSource (Unity rejects it and returns null).
                return;
            }

            if (lowPassFilter == null)
            {
                lowPassFilter = primary.GetComponent<AudioLowPassFilter>();
                if (lowPassFilter == null)
                {
                    lowPassFilter = primary.gameObject.AddComponent<AudioLowPassFilter>();
                }
            }

            if (lowPassFilter == null)
            {
                return;
            }

            if (CurrentCutoffHz <= 0f)
            {
                CurrentCutoffHz = ClearCutoffHz;
            }

            lowPassFilter.cutoffFrequency = CurrentCutoffHz;
            lowPassFilter.lowpassResonanceQ = 1.0f;
        }

        private void Update()
        {
            if (lowPassFilter == null)
            {
                EnsureAudioSetup();
                if (lowPassFilter == null)
                {
                    return;
                }
            }

            if (Time.time >= nextCheckTime)
            {
                nextCheckTime = Time.time + Mathf.Max(0.02f, CheckInterval);
                EvaluateOcclusion();
            }

            float targetHz = IsOccluded ? OccludedCutoffHz : ClearCutoffHz;
            float blend = 1f - Mathf.Exp(-Mathf.Max(1f, SmoothSpeed) * Time.deltaTime);
            CurrentCutoffHz = Mathf.Lerp(CurrentCutoffHz, targetHz, blend);
            lowPassFilter.cutoffFrequency = CurrentCutoffHz;
        }

        private void EvaluateOcclusion()
        {
            Vector3 sourcePos = transform.position + Vector3.up * SourceHeightOffset;
            if (!TryGetNearestPlayerCameraPosition(sourcePos, out Vector3 listenerPos))
            {
                IsOccluded = false;
                return;
            }

            IsOccluded = Physics.Linecast(sourcePos, listenerPos, WallMask, QueryTriggerInteraction.Ignore);
        }

        private static bool TryGetNearestPlayerCameraPosition(Vector3 fromPosition, out Vector3 nearestPos)
        {
            nearestPos = Vector3.zero;
            bool found = false;
            float bestDistSq = float.MaxValue;

            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                if (cam == null || !cam.isActiveAndEnabled)
                {
                    continue;
                }

                // Prefer cameras that represent a player view (MainCamera tag, AudioListener, or perspective non-map camera).
                if (cam.orthographic)
                {
                    continue;
                }

                bool isListenerOrMain = cam.CompareTag("MainCamera") || cam.GetComponent<AudioListener>() != null;
                if (!isListenerOrMain)
                {
                    continue;
                }

                Vector3 pos = cam.transform.position;
                float distSq = (pos - fromPosition).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    nearestPos = pos;
                    found = true;
                }
            }

            if (found)
            {
                return true;
            }

            Camera main = Camera.main;
            if (main != null && main.isActiveAndEnabled)
            {
                nearestPos = main.transform.position;
                return true;
            }

            return false;
        }
    }
}
