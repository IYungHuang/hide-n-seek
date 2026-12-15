using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Global shadow-casting spotlight budget manager (Plan C2 / B-022).
    /// Keeps at most <see cref="MaxShadowLights"/> (default 2) spotlights casting soft shadows near the player
    /// to preserve Built-in RP performance while projecting long doorway/corridor silhouettes.
    /// </summary>
    public sealed class ShadowLightPool : MonoBehaviour
    {
        public static ShadowLightPool Instance { get; private set; }

        /// <summary>Configurable shadow spotlight budget (Deferred RP handles 4 nearby soft-shadow spotlights smoothly).</summary>
        public int MaxShadowLights = 4;
        public float RefreshInterval = 0.25f;
        public float MaxActiveDistance = 28f;

        private readonly List<RoomLightingController> rooms = new List<RoomLightingController>();
        private float nextRefreshAt;

        public int ActiveShadowLightCount { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Register(RoomLightingController controller)
        {
            if (controller != null && !rooms.Contains(controller))
            {
                rooms.Add(controller);
            }
        }

        public void RefreshNow()
        {
            Vector3 focus = FocusPoint();
            var candidates = new List<(RoomLightingController Ctrl, float DistSq)>(rooms.Count);

            for (int i = rooms.Count - 1; i >= 0; i--)
            {
                RoomLightingController ctrl = rooms[i];
                if (ctrl == null)
                {
                    rooms.RemoveAt(i);
                    continue;
                }

                Light spot = ctrl.ShadowSpotLight;
                if (spot == null)
                {
                    continue;
                }

                float dSq = (ctrl.transform.position - focus).sqrMagnitude;
                if (!spot.enabled || ctrl.CurrentLightLevel <= 0.15f || dSq > MaxActiveDistance * MaxActiveDistance)
                {
                    spot.shadows = LightShadows.None;
                    continue;
                }

                candidates.Add((ctrl, dSq));
            }

            candidates.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));

            int budget = Mathf.Max(0, MaxShadowLights);
            int active = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                Light spot = candidates[i].Ctrl.ShadowSpotLight;
                bool enableShadow = i < budget;
                spot.shadows = enableShadow ? LightShadows.Soft : LightShadows.None;
                if (enableShadow)
                {
                    active++;
                }
            }

            ActiveShadowLightCount = active;
        }

        private void Update()
        {
            if (Time.time >= nextRefreshAt)
            {
                nextRefreshAt = Time.time + RefreshInterval;
                RefreshNow();
            }
        }

        private static Vector3 FocusPoint()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game != null && game.Players != null && game.Players.Count > 0 && game.Players[0] != null)
            {
                return game.Players[0].Controller.PhysicalPosition;
            }

            return Vector3.zero;
        }
    }
}
