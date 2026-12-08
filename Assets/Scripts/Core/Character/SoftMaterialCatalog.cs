namespace HideNSeek.Core
{
    /// <summary>Physical material presets for secondary-motion soft objects (cloth, leather, whips, chains).</summary>
    public enum SoftMaterialKind
    {
        HeavyCanvas,
        ThinCloth,
        Leather,
        RubberWhip,
        MetalChain
    }

    /// <summary>Pure-data physical parameters defining how a soft-body bone chain moves, damps, bends, and slides on contact.</summary>
    public readonly struct SoftMaterialSpec
    {
        public readonly SoftMaterialKind Kind;
        public readonly float GravityScale;
        public readonly float AirDrag;
        public readonly float InternalDamping;
        public readonly float RootBendingStiffness;
        public readonly float CollisionBounce;
        public readonly float CollisionFriction;
        public readonly float MaxBendAngleDeg;
        public readonly float LateralMinRatio;
        public readonly float LateralMaxRatio;
        public readonly float RootInertiaFollow;

        public SoftMaterialSpec(
            SoftMaterialKind kind,
            float gravityScale,
            float airDrag,
            float internalDamping,
            float rootBendingStiffness,
            float collisionBounce,
            float collisionFriction,
            float maxBendAngleDeg,
            float lateralMinRatio,
            float lateralMaxRatio,
            float rootInertiaFollow = 1f)
        {
            Kind = kind;
            GravityScale = gravityScale;
            AirDrag = airDrag;
            InternalDamping = internalDamping;
            RootBendingStiffness = rootBendingStiffness;
            CollisionBounce = collisionBounce;
            CollisionFriction = collisionFriction;
            MaxBendAngleDeg = maxBendAngleDeg;
            LateralMinRatio = lateralMinRatio;
            LateralMaxRatio = lateralMaxRatio;
            RootInertiaFollow = rootInertiaFollow;
        }
    }

    /// <summary>Data-driven catalog mapping <see cref="SoftMaterialKind"/> to calibrated <see cref="SoftMaterialSpec"/> presets.</summary>
    public static class SoftMaterialCatalog
    {
        public static SoftMaterialSpec For(SoftMaterialKind kind)
        {
            switch (kind)
            {
                case SoftMaterialKind.HeavyCanvas:
                    return new SoftMaterialSpec(
                        kind,
                        gravityScale: 1.15f,
                        airDrag: 3.8f,
                        internalDamping: 6.5f,
                        rootBendingStiffness: 4.0f,
                        collisionBounce: 0f,
                        collisionFriction: 0.55f,
                        maxBendAngleDeg: 42f,
                        lateralMinRatio: 0.78f,
                        lateralMaxRatio: 1.04f,
                        rootInertiaFollow: 0.85f);

                case SoftMaterialKind.ThinCloth:
                    return new SoftMaterialSpec(
                        kind,
                        gravityScale: 0.75f,
                        airDrag: 5.5f,
                        internalDamping: 4.5f,
                        rootBendingStiffness: 0.5f,
                        collisionBounce: 0f,
                        collisionFriction: 0.35f,
                        maxBendAngleDeg: 60f,
                        lateralMinRatio: 0.62f,
                        lateralMaxRatio: 1.06f,
                        rootInertiaFollow: 0.95f);

                case SoftMaterialKind.Leather:
                    return new SoftMaterialSpec(
                        kind,
                        gravityScale: 1.25f,
                        airDrag: 2.8f,
                        internalDamping: 8.0f,
                        rootBendingStiffness: 12.0f,
                        collisionBounce: 0f,
                        collisionFriction: 0.65f,
                        maxBendAngleDeg: 28f,
                        lateralMinRatio: 0.85f,
                        lateralMaxRatio: 1.02f,
                        rootInertiaFollow: 0.70f);

                case SoftMaterialKind.RubberWhip:
                    return new SoftMaterialSpec(
                        kind,
                        gravityScale: 0.90f,
                        airDrag: 1.5f,
                        internalDamping: 1.2f,
                        rootBendingStiffness: 28.0f,
                        collisionBounce: 0.35f,
                        collisionFriction: 0.25f,
                        maxBendAngleDeg: 75f,
                        lateralMinRatio: 0.70f,
                        lateralMaxRatio: 1.12f,
                        rootInertiaFollow: 1.0f);

                case SoftMaterialKind.MetalChain:
                    return new SoftMaterialSpec(
                        kind,
                        gravityScale: 2.80f,
                        airDrag: 0.35f,
                        internalDamping: 2.8f,
                        rootBendingStiffness: 0f,
                        collisionBounce: 0.02f,
                        collisionFriction: 0.82f,
                        maxBendAngleDeg: 55f,
                        lateralMinRatio: 0.50f,
                        lateralMaxRatio: 1.10f,
                        rootInertiaFollow: 0.0f);

                default:
                    return For(SoftMaterialKind.HeavyCanvas);
            }
        }
    }
}
