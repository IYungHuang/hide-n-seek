using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Scene wind zone that feeds steady airflow, gusts, and turbulence to all nearby
    /// <see cref="SpringBoneGroup"/> and <see cref="ActiveSoftChain"/> components.
    /// </summary>
    public sealed class SoftWindZone : MonoBehaviour
    {
        private static readonly List<SoftWindZone> activeZones = new List<SoftWindZone>();

        [Tooltip("World-space wind direction (normalized automatically).")]
        public Vector3 Direction = new Vector3(1f, 0f, 0f);

        [Min(0f)]
        public float BaseStrength = 6f;

        [Min(0f)]
        public float GustStrength = 4f;

        [Min(0f)]
        public float GustFrequency = 0.65f;

        [Min(0f)]
        public float TurbulenceStrength = 1.8f;

        [Min(0f)]
        [Tooltip("0 = global wind affecting the entire scene; >0 = smooth radial falloff.")]
        public float Radius = 0f;

        public static IReadOnlyList<SoftWindZone> ActiveZones => activeZones;

        private void OnEnable()
        {
            if (!activeZones.Contains(this))
            {
                activeZones.Add(this);
            }
        }

        private void OnDisable()
        {
            activeZones.Remove(this);
        }

        public Vector3 EvaluateAt(Vector3 worldPos, float time)
        {
            var cfg = new SoftWindConfig(
                new SpringVec3(Direction.x, Direction.y, Direction.z),
                BaseStrength,
                GustStrength,
                GustFrequency,
                TurbulenceStrength,
                Radius);

            Vector3 c = transform.position;
            SpringVec3 accel = SoftWindField.Evaluate(
                in cfg,
                new SpringVec3(c.x, c.y, c.z),
                new SpringVec3(worldPos.x, worldPos.y, worldPos.z),
                time);

            return new Vector3(accel.X, accel.Y, accel.Z);
        }

        public static Vector3 SampleTotalWind(Vector3 worldPos, float time)
        {
            Vector3 total = Vector3.zero;
            for (int i = 0; i < activeZones.Count; i++)
            {
                SoftWindZone zone = activeZones[i];
                if (zone != null && zone.isActiveAndEnabled)
                {
                    total += zone.EvaluateAt(worldPos, time);
                }
            }

            return total;
        }
    }
}
