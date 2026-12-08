using System;

namespace HideNSeek.Core
{
    /// <summary>Pure-data wind field parameters (global when <see cref="Radius"/> &lt;= 0, local radial falloff otherwise).</summary>
    public struct SoftWindConfig
    {
        public SpringVec3 Direction;
        public float BaseStrength;
        public float GustStrength;
        public float GustFrequency;
        public float TurbulenceStrength;
        public float Radius;

        public SoftWindConfig(
            SpringVec3 direction,
            float baseStrength,
            float gustStrength = 0f,
            float gustFrequency = 0.65f,
            float turbulenceStrength = 0f,
            float radius = 0f)
        {
            Direction = direction;
            BaseStrength = baseStrength;
            GustStrength = gustStrength;
            GustFrequency = gustFrequency;
            TurbulenceStrength = turbulenceStrength;
            Radius = radius;
        }
    }

    /// <summary>
    /// Engine-free analytical wind evaluator combining steady flow, sinusoidal gusts,
    /// deterministic spatial turbulence, and smooth radial falloff.
    /// </summary>
    public static class SoftWindField
    {
        public static SpringVec3 Evaluate(
            in SoftWindConfig cfg,
            SpringVec3 zoneCenter,
            SpringVec3 samplePos,
            float time)
        {
            SpringVec3 dir = cfg.Direction.LengthSq > 1e-6f
                ? cfg.Direction.Normalized
                : new SpringVec3(1f, 0f, 0f);

            float attenuation = 1f;
            if (cfg.Radius > 1e-4f)
            {
                float dist = SpringVec3.Distance(zoneCenter, samplePos);
                if (dist >= cfg.Radius)
                {
                    return default;
                }

                float t = 1f - (dist / cfg.Radius);
                // Smoothstep falloff
                attenuation = t * t * (3f - 2f * t);
            }

            float gust = 0f;
            if (cfg.GustStrength != 0f && cfg.GustFrequency > 0f)
            {
                float phase = time * cfg.GustFrequency * 2f * (float)Math.PI;
                gust = (0.5f + 0.5f * (float)Math.Sin(phase)) * cfg.GustStrength;
            }

            SpringVec3 accel = dir * (cfg.BaseStrength + gust);

            if (cfg.TurbulenceStrength > 1e-4f)
            {
                SpringVec3 up = Math.Abs(dir.Y) < 0.9f ? new SpringVec3(0f, 1f, 0f) : new SpringVec3(1f, 0f, 0f);
                SpringVec3 side = SpringVec3.Cross(up, dir).Normalized;
                SpringVec3 orthoUp = SpringVec3.Cross(dir, side).Normalized;

                float sWave = (float)Math.Sin(time * 3.1f + samplePos.X * 1.7f + samplePos.Z * 1.3f);
                float uWave = (float)Math.Cos(time * 2.3f + samplePos.Y * 2.1f - samplePos.X * 0.9f);
                accel = accel + (side * sWave + orthoUp * (uWave * 0.6f)) * cfg.TurbulenceStrength;
            }

            return accel * attenuation;
        }
    }
}
