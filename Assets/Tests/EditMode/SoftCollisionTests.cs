using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SoftCollisionTests
    {
        [Test]
        public void SpringBox_PushOut_PushesOutsideAndInsidePointsClearOfWall()
        {
            var wall = new SpringBox(
                center: new SpringVec3(1.0f, 1.0f, 0f),
                axisX: new SpringVec3(1f, 0f, 0f),
                axisY: new SpringVec3(0f, 1f, 0f),
                axisZ: new SpringVec3(0f, 0f, 1f),
                halfExtents: new SpringVec3(0.2f, 1.5f, 3.0f));

            const float nodeRadius = 0.05f;

            // Point slightly overlapping the -X wall face (wall -X face is at x = 0.80)
            var nearOutside = new SpringVec3(0.77f, 1.0f, 0f);
            SpringVec3 pushedOutside = SpringBox.PushOut(nearOutside, nodeRadius, in wall);
            Assert.That(pushedOutside.X, Is.EqualTo(0.75f).Within(1e-4f));

            // Point deeply inside the wall near the -X face
            var inside = new SpringVec3(0.85f, 1.0f, 0.2f);
            SpringVec3 pushedInside = SpringBox.PushOut(inside, nodeRadius, in wall);
            Assert.That(pushedInside.X, Is.EqualTo(0.75f).Within(1e-4f));

            // Point well clear of the wall remains unchanged
            var farClear = new SpringVec3(0.20f, 1.0f, 0f);
            SpringVec3 unchanged = SpringBox.PushOut(farClear, nodeRadius, in wall);
            Assert.That(SpringVec3.Distance(unchanged, farClear), Is.LessThan(1e-6f));
        }

        [Test]
        public void ActiveSoftChainSolver_PushesTentacleClearOfWallBoxAndTorsoCapsule()
        {
            const int segCount = 8;
            var rest = new SpringVec3[segCount + 1];
            for (int i = 0; i <= segCount; i++)
            {
                rest[i] = new SpringVec3(0f, 1.4f, -i * 0.18f);
            }

            SpringBoneConfig cfg = SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip);
            var solver = new ActiveSoftChainSolver(rest, cfg);
            solver.SetSlither(true, amplitude: 0.22f, frequency: 2.5f, waveCount: 1.5f);

            var wall = new SpringBox(
                center: new SpringVec3(0f, 1.4f, -0.75f),
                axisX: new SpringVec3(1f, 0f, 0f),
                axisY: new SpringVec3(0f, 1f, 0f),
                axisZ: new SpringVec3(0f, 0f, 1f),
                halfExtents: new SpringVec3(2.0f, 2.0f, 0.20f)); // +Z face at z = -0.55

            var torso = new SpringCapsule(
                new SpringVec3(0f, 0.9f, 0.15f),
                new SpringVec3(0f, 1.6f, 0.15f),
                0.22f);

            var boxes = new[] { wall };
            var capsules = new[] { torso };
            var fwd = new SpringVec3(0f, 0f, 1f);
            var up = new SpringVec3(0f, 1f, 0f);

            // Blow wind straight toward the wall (-Z)
            var wind = new SpringVec3(0f, 0f, -25f);
            for (int step = 0; step < 60; step++)
            {
                solver.Step(1f / 60f, rest, fwd, up, capsules, 1, 0f, wind, boxes, 1);
            }

            float minAllowedZ = -0.55f + cfg.NodeRadius - 0.02f;
            for (int i = 1; i < solver.NodeCount; i++)
            {
                SpringVec3 p = solver.GetNode(i);
                Assert.That(p.Z, Is.GreaterThanOrEqualTo(minAllowedZ), $"Node {i} penetrated wall face.");
            }
        }

        [Test]
        public void SpringBoneSolver_PushesClothClearOfWallBox()
        {
            var rest = new[]
            {
                new[]
                {
                    new SpringVec3(0f, 1.5f, 0f),
                    new SpringVec3(0f, 1.3f, 0f),
                    new SpringVec3(0f, 1.1f, 0f),
                    new SpringVec3(0f, 0.9f, 0f)
                }
            };

            SpringBoneConfig cfg = SpringBoneConfig.FromMaterial(SoftMaterialKind.ThinCloth);
            var solver = new SpringBoneSolver(rest, null, cfg);

            var wall = new SpringBox(
                center: new SpringVec3(0.40f, 1.2f, 0f),
                axisX: new SpringVec3(1f, 0f, 0f),
                axisY: new SpringVec3(0f, 1f, 0f),
                axisZ: new SpringVec3(0f, 0f, 1f),
                halfExtents: new SpringVec3(0.15f, 1.5f, 2.0f)); // -X face at x = 0.25

            var boxes = new[] { wall };
            var wind = new SpringVec3(25f, 0f, 0f);

            for (int step = 0; step < 60; step++)
            {
                solver.Step(1f / 60f, rest, null, 0, 0f, wind, boxes, 1);
            }

            float maxAllowedX = 0.25f - cfg.NodeRadius + 0.02f;
            for (int i = 1; i < rest[0].Length; i++)
            {
                Assert.That(solver.GetNode(0, i).X, Is.LessThanOrEqualTo(maxAllowedX), $"Cloth node {i} penetrated wall.");
            }
        }
    }
}
