using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Inspector-editable physics material asset defining weight, drag, damping, inertia follow,
    /// bend limits, and collision response for standalone cloth and soft-body chains.
    /// </summary>
    [CreateAssetMenu(menuName = "Hide-N-Seek/Soft Physics Material", fileName = "SoftPhysicsMaterial")]
    public sealed class SoftPhysicsMaterial : ScriptableObject
    {
        public SoftMaterialKind BaseKind = SoftMaterialKind.HeavyCanvas;

        [Header("Mass & Inertia")]
        [Min(0.05f)]
        public float GravityScale = 1.15f;

        [Range(0f, 1f)]
        [Tooltip("0 = heavy world-space inertia (e.g. MetalChain); 1 = light attached follow (e.g. ThinCloth).")]
        public float RootInertiaFollow = 0.85f;

        [Min(0f)]
        public float AirDrag = 3.8f;

        [Min(0f)]
        public float InternalDamping = 6.5f;

        [Header("Stiffness & Bend Limits")]
        [Min(0f)]
        public float RootBendingStiffness = 4.0f;

        [Range(0f, 179f)]
        public float MaxBendAngleDeg = 42f;

        [Header("Collision Response")]
        [Range(0f, 0.9f)]
        public float CollisionBounce = 0f;

        [Range(0f, 1f)]
        public float CollisionFriction = 0.55f;

        [Header("Cloth Lateral Cohesion")]
        [Range(0.2f, 1f)]
        public float LateralMinRatio = 0.78f;

        [Range(1f, 1.5f)]
        public float LateralMaxRatio = 1.04f;

        [Header("Acoustics (Foley Physics)")]
        public SoftAcousticKind AcousticKind = SoftAcousticKind.ClothFlutter;

        [Min(0.1f)]
        public float SoundSpeedThreshold = 3.2f;

        [Min(0.1f)]
        public float SoundImpactThreshold = 99f;

        [Range(0f, 1f)]
        public float SoundBaseVolume = 0.35f;

        [Range(0.5f, 1.5f)]
        public float SoundBasePitch = 0.85f;

        [Min(0.05f)]
        public float SoundCooldown = 0.28f;

        [Min(1f)]
        public float AudibleRangeMeters = 6f;

        public SoftMaterialSpec ToSpec()
        {
            return new SoftMaterialSpec(
                BaseKind,
                GravityScale,
                AirDrag,
                InternalDamping,
                RootBendingStiffness,
                CollisionBounce,
                CollisionFriction,
                MaxBendAngleDeg,
                LateralMinRatio,
                LateralMaxRatio,
                RootInertiaFollow);
        }

        public void CopyFrom(SoftMaterialSpec spec)
        {
            BaseKind = spec.Kind;
            GravityScale = spec.GravityScale;
            AirDrag = spec.AirDrag;
            InternalDamping = spec.InternalDamping;
            RootInertiaFollow = spec.RootInertiaFollow;
            RootBendingStiffness = spec.RootBendingStiffness;
            CollisionBounce = spec.CollisionBounce;
            CollisionFriction = spec.CollisionFriction;
            MaxBendAngleDeg = spec.MaxBendAngleDeg;
            LateralMinRatio = spec.LateralMinRatio;
            LateralMaxRatio = spec.LateralMaxRatio;
        }

        public SoftAcousticSpec ToAcousticSpec()
        {
            return new SoftAcousticSpec(
                AcousticKind,
                SoundSpeedThreshold,
                SoundImpactThreshold,
                SoundBaseVolume,
                SoundBasePitch,
                SoundCooldown,
                AudibleRangeMeters);
        }

        public void CopyAcousticsFrom(SoftAcousticSpec spec)
        {
            AcousticKind = spec.Kind;
            SoundSpeedThreshold = spec.SpeedThreshold;
            SoundImpactThreshold = spec.ImpactThreshold;
            SoundBaseVolume = spec.BaseVolume;
            SoundBasePitch = spec.BasePitch;
            SoundCooldown = spec.CooldownSeconds;
            AudibleRangeMeters = spec.AudibleRangeMeters;
        }

        public static SoftPhysicsMaterial LoadDefault(SoftMaterialKind kind)
        {
            return Resources.Load<SoftPhysicsMaterial>($"SoftObjects/Materials/Phys_{kind}");
        }
    }
}
