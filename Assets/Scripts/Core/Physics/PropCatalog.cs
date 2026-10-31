using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// The physical data of every prop kind (spec 6). Sizes come from <see cref="PropShapes"/>, so a footprint is written
    /// once. Bolted-down props carry a mass only so the contact maths has a number; they never move.
    /// </summary>
    public static class PropCatalog
    {
        private static readonly PhysicalPropSpec Crate = new PhysicalPropSpec
        {
            Kind = PropKind.Crate,
            HalfX = PropShapes.CrateSize * 0.5f, HalfZ = PropShapes.CrateSize * 0.5f, Height = PropShapes.CrateSize,
            Mass = 100f, CenterOfMassHeight = PropShapes.CrateSize * 0.5f, Friction = 0.5f, Restitution = 0.3f, Anchored = true
        };

        private static readonly PhysicalPropSpec Pillar = new PhysicalPropSpec
        {
            Kind = PropKind.Pillar,
            HalfX = PropShapes.PillarSize * 0.5f, HalfZ = PropShapes.PillarSize * 0.5f, Height = PropShapes.PillarHeight,
            Mass = 3000f, CenterOfMassHeight = PropShapes.PillarHeight * 0.5f, Friction = 0.5f, Restitution = 0.3f, Anchored = true
        };

        private static readonly PhysicalPropSpec LowPassage = new PhysicalPropSpec
        {
            Kind = PropKind.LowPassage,
            HalfX = PropShapes.PassageLength * 0.5f, HalfZ = PropShapes.PassageInnerWidth * 0.5f + PropShapes.PassageWallThickness,
            Height = PropShapes.PassageRoofTop,
            Mass = 1500f, CenterOfMassHeight = PropShapes.PassageRoofTop * 0.5f, Friction = 0.5f, Restitution = 0.3f, Anchored = true
        };

        private static readonly PhysicalPropSpec GasCylinder = new PhysicalPropSpec
        {
            Kind = PropKind.GasCylinder,
            HalfX = PropShapes.GasCylinderHalfX, HalfZ = PropShapes.GasCylinderHalfZ, Height = PropShapes.GasCylinderHeight,
            Mass = 200f, CenterOfMassHeight = 0.95f, Friction = 0.45f, Restitution = 0.3f, Anchored = false
        };

        private static readonly PhysicalPropSpec RoboticArm = new PhysicalPropSpec
        {
            Kind = PropKind.RoboticArm,
            HalfX = PropShapes.RoboticArmHalfX, HalfZ = PropShapes.RoboticArmHalfZ, Height = PropShapes.RoboticArmHeight,
            Mass = 600f, CenterOfMassHeight = 0.8f, Friction = 0.5f, Restitution = 0.4f, Anchored = true
        };

        private static readonly PhysicalPropSpec SingleCylinder = new PhysicalPropSpec
        {
            Kind = PropKind.SingleCylinder,
            HalfX = PropShapes.SingleCylinderRadius, HalfZ = PropShapes.SingleCylinderRadius, Height = PropShapes.SingleCylinderHeight,
            Mass = 70f, CenterOfMassHeight = 0.70f, Friction = 0.45f, Restitution = 0.3f, RollingResistance = 0.02f, Anchored = false
        };

        private static readonly PhysicalPropSpec SmallCrate = new PhysicalPropSpec
        {
            Kind = PropKind.SmallCrate,
            HalfX = PropShapes.SmallCrateHalfX, HalfZ = PropShapes.SmallCrateHalfZ, Height = PropShapes.SmallCrateHeight,
            Mass = 15f, CenterOfMassHeight = 0.20f, Friction = 0.5f, Restitution = 0.2f, Anchored = false
        };

        /// <summary>The cooling tower (D-045) has no <see cref="PropKind"/> of its own; it is a bolted-down column, listed under Pillar.</summary>
        public static readonly PhysicalPropSpec CoolingTower = new PhysicalPropSpec
        {
            Kind = PropKind.Pillar,
            HalfX = PropShapes.CoolingTowerHalfX, HalfZ = PropShapes.CoolingTowerHalfZ, Height = PropShapes.CoolingTowerHeight,
            Mass = 20000f, CenterOfMassHeight = PropShapes.CoolingTowerHeight * 0.5f, Friction = 0.5f, Restitution = 0.3f, Anchored = true
        };

        public static PhysicalPropSpec For(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Crate: return Crate;
                case PropKind.Pillar: return Pillar;
                case PropKind.LowPassage: return LowPassage;
                case PropKind.GasCylinder: return GasCylinder;
                case PropKind.RoboticArm: return RoboticArm;
                case PropKind.SingleCylinder: return SingleCylinder;
                case PropKind.SmallCrate: return SmallCrate;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "No physical data for this prop kind");
            }
        }
    }
}
