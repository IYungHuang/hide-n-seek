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
    }
}
