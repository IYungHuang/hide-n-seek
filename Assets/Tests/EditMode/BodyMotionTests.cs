using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class BodyMotionTests
    {
        private const float Dt = 0.02f;

        private static Planar Run(Planar velocity, Planar desired, float mass, float drive, float brake, float seconds)
        {
            int steps = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                velocity = BodyMotion.Step(velocity, desired, mass, drive, brake, Dt);
            }

            return velocity;
        }

        [Test]
        public void FromRestItTakesTimeToReachTopSpeed()
        {
            Planar desired = new Planar(0f, 4.6f);
            Planar v = Run(new Planar(0f, 0f), desired, 70f, 420f, 630f, 0.5f);
            Assert.AreEqual(3.0f, v.Length, 0.05f);

            v = Run(v, desired, 70f, 420f, 630f, 0.3f);
            Assert.AreEqual(4.6f, v.Length, 0.01f);

            v = Run(v, desired, 70f, 420f, 630f, 1f);
            Assert.LessOrEqual(v.Length, 4.6f + 1e-4f);
        }

        [Test]
        public void LettingGoSlidesToAStop()
        {
            Planar v = new Planar(0f, 4.6f);
            Planar none = new Planar(0f, 0f);
            float slid = 0f;
            for (int i = 0; i < 200; i++)
            {
                v = BodyMotion.Step(v, none, 70f, 420f, 630f, Dt);
                slid += v.Length * Dt;
                if (i == 11)
                {
                    Assert.Greater(v.Length, 2f, "still moving a quarter second later");
                }
            }

            Assert.That(slid, Is.InRange(1.0f, 1.4f));
            Assert.AreEqual(0f, v.X);
            Assert.AreEqual(0f, v.Z, "stops dead, never backwards");
        }

        [Test]
        public void HeavierBodiesSpeedUpSlower()
        {
            Planar desired = new Planar(0f, 4.6f);
            Planar light = Run(new Planar(0f, 0f), desired, 70f, 420f, 630f, 0.5f);
            Planar heavy = Run(new Planar(0f, 0f), desired, 150f, 525f, 750f, 0.5f);
            Assert.Less(heavy.Length, light.Length);
        }

        [Test]
        public void ATurnAtSpeedIsAnArc()
        {
            Planar right = new Planar(4.6f, 0f);
            Planar v = BodyMotion.Step(new Planar(0f, 4.6f), right, 70f, 420f, 630f, Dt);
            Assert.Greater(v.Z, 3f, "one frame is not enough to turn");

            v = Run(new Planar(0f, 4.6f), right, 70f, 420f, 630f, 0.2f);
            Assert.Greater(v.X, 0.5f);
            Assert.Greater(v.Z, 0.5f);

            v = Run(new Planar(0f, 4.6f), right, 70f, 420f, 630f, 0.92f);
            Assert.AreEqual(4.6f, v.X, 0.01f);
            Assert.AreEqual(0f, v.Z, 0.01f);

            Planar oni = Run(new Planar(0f, 4.6f), right, 150f, 525f, 750f, 1.2f);
            Assert.Greater(oni.Z, 0.05f, "a heavy body needs longer than 1.2 s");
        }

        [Test]
        public void ApproachSpeedSlowsForSharpCorners()
        {
            Assert.AreEqual(4.59f, BodyMotion.ApproachSpeed(4.59f, 0f, 0f, 5f), 1e-4f);
            Assert.AreEqual(2.295f, BodyMotion.ApproachSpeed(4.59f, 0f, 90f, 5f), 1e-3f);
            Assert.AreEqual(0f, BodyMotion.ApproachSpeed(4.59f, 0f, 180f, 5f), 1e-3f);
            Assert.AreEqual(4.59f, BodyMotion.ApproachSpeed(4.59f, 10f, 90f, 5f), 1e-4f);

            float last = 0f;
            for (float d = 0f; d <= 3f; d += 0.25f)
            {
                float s = BodyMotion.ApproachSpeed(4.59f, d, 90f, 5f);
                Assert.GreaterOrEqual(s, last);
                last = s;
            }
        }

        [Test]
        public void LegForceMatchesStep()
        {
            BodySpec body = BodySpec.Player();
            Planar current = new Planar(0.5f, 1f);
            Planar wanted = new Planar(0f, 4.6f);
            for (int i = 0; i < 40; i++)
            {
                Planar force = BodyMotion.LegForce(current, wanted, body, 1f, Dt);
                Planar viaForce = new Planar(current.X + force.X * Dt / body.Mass, current.Z + force.Z * Dt / body.Mass);
                Planar viaStep = BodyMotion.Step(current, wanted, body.Mass, body.DriveForce, body.BrakeForce, Dt);
                Assert.AreEqual(viaStep.X, viaForce.X, 1e-4f);
                Assert.AreEqual(viaStep.Z, viaForce.Z, 1e-4f);
                current = viaStep;
            }
        }

        [Test]
        public void LegForceNeverExceedsTraction()
        {
            BodySpec body = BodySpec.Player();
            body.DriveForce = 2000f;
            Planar force = BodyMotion.LegForce(new Planar(0f, 0f), new Planar(0f, 4.6f), body, 1f, Dt);
            Assert.LessOrEqual(force.Length, 0.8f * body.Mass * 9.81f + 1e-3f);
            Assert.AreEqual(0.8f * body.Mass * 9.81f, force.Length, 0.5f);

            body.BrakeForce = 2000f;
            force = BodyMotion.LegForce(new Planar(0f, 4.6f), new Planar(0f, 0f), body, 1f, Dt);
            Assert.LessOrEqual(force.Length, 0.8f * body.Mass * 9.81f + 1e-3f);
        }

        [Test]
        public void LegForceDoesNotOvershoot()
        {
            BodySpec body = BodySpec.Player();
            Planar current = new Planar(0f, 4.55f);
            Planar wanted = new Planar(0f, 4.6f);
            Planar force = BodyMotion.LegForce(current, wanted, body, 1f, Dt);
            float after = current.Z + force.Z * Dt / body.Mass;
            Assert.AreEqual(4.6f, after, 1e-4f);
            Assert.AreEqual(0f, BodyMotion.LegForce(wanted, wanted, body, 1f, Dt).Length);
        }

        [Test]
        public void AFasterBrakeThanTheSolesGripIsClipped()
        {
            // A player's brake is 630 N but the soles pass 549 N: a run stops in v^2 / (2 * 549 / 70) = 1.35 m, not 1.18 m.
            BodySpec body = BodySpec.Player();
            Planar force = BodyMotion.LegForce(new Planar(0f, 4.6f), new Planar(0f, 0f), body, 1f, Dt);
            Assert.AreEqual(-549f, force.Z, 0.5f);
        }
    }
}
