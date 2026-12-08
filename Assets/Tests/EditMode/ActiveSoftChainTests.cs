using System;
using HideNSeek.Core;
using HideNSeek.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class ActiveSoftChainTests
    {
        private static SpringVec3[] BuildLinearChain(int segCount = 10, float segLen = 0.18f)
        {
            var nodes = new SpringVec3[segCount + 1];
            for (int i = 0; i <= segCount; i++)
            {
                nodes[i] = new SpringVec3(0f, 1.5f, i * segLen);
            }

            return nodes;
        }

        [Test]
        public void WhipCrackPropagatesWaveAndAcceleratesTip()
        {
            SpringVec3[] rest = BuildLinearChain(10, 0.18f);
            var solver = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip));

            solver.TriggerWhipCrack(
                new SpringVec3(0f, 0f, 1f),
                new SpringVec3(0f, 1f, 0f),
                new SpringVec3(1f, 0f, 0f),
                duration: 0.65f,
                amplitude: 0.45f);

            float dt = 1f / 60f;
            for (int step = 0; step < 50; step++)
            {
                solver.Step(dt, rest, new SpringVec3(0f, 0f, 1f), new SpringVec3(0f, 1f, 0f), null, 0, 0f);
                for (int i = 1; i < solver.NodeCount; i++)
                {
                    float len = SpringVec3.Distance(solver.GetNode(i), solver.GetNode(i - 1));
                    Assert.AreEqual(solver.GetSegmentLength(i), len, 1e-3f, $"step {step} seg {i}");
                }
            }

            Assert.Greater(solver.PeakTipSpeed, 8f, $"whip tip should accelerate sharply (peak={solver.PeakTipSpeed:F2} m/s)");
            Assert.AreEqual(ActiveSoftMode.Passive, solver.Mode, "whip returns to passive after follow-through");
        }

        [Test]
        public void TentacleSlitherGeneratesTravelingWaveAndPreservesLengths()
        {
            SpringVec3[] rest = BuildLinearChain(10, 0.16f);
            var solver = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.Leather));
            solver.SetSlither(true, amplitude: 0.22f, frequency: 3.0f, waveCount: 1.6f);

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float dt = 1f / 60f;

            for (int step = 0; step < 45; step++)
            {
                solver.Step(dt, rest, new SpringVec3(0f, 0f, 1f), new SpringVec3(0f, 1f, 0f), null, 0, 0f);
                SpringVec3 tip = solver.GetNode(solver.NodeCount - 1);
                minX = Mathf.Min(minX, tip.X);
                maxX = Mathf.Max(maxX, tip.X);

                for (int i = 1; i < solver.NodeCount; i++)
                {
                    float len = SpringVec3.Distance(solver.GetNode(i), solver.GetNode(i - 1));
                    Assert.AreEqual(solver.GetSegmentLength(i), len, 1e-3f);
                }
            }

            Assert.Greater(maxX - minX, 0.20f, "tentacle slither produces organic lateral sweep");
        }

        [Test]
        public void TentacleReachPullsTipTowardTargetWhileRespectingFloorAndLengths()
        {
            SpringVec3[] rest = BuildLinearChain(10, 0.16f);
            var solver = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.Leather));
            var target = new SpringVec3(0.55f, 1.85f, 1.15f);
            solver.SetReachTarget(target, strength: 0.90f);

            float dt = 1f / 60f;
            for (int step = 0; step < 60; step++)
            {
                solver.Step(dt, rest, new SpringVec3(0f, 0f, 1f), new SpringVec3(0f, 1f, 0f), null, 0, 0.2f);
            }

            float distToTarget = SpringVec3.Distance(solver.GetNode(solver.NodeCount - 1), target);
            Assert.Less(distToTarget, 0.12f, $"tentacle tip reached target (dist={distToTarget:F3}m)");
            for (int i = 1; i < solver.NodeCount; i++)
            {
                Assert.GreaterOrEqual(solver.GetNode(i).Y, 0.2f + solver.Config.NodeRadius - 1e-3f);
                float len = SpringVec3.Distance(solver.GetNode(i), solver.GetNode(i - 1));
                Assert.AreEqual(solver.GetSegmentLength(i), len, 1e-3f);
            }
        }

        [Test]
        public void SoftObjectAssetsImportAsGenericWithElevenBones()
        {
            foreach (var pair in new[]
            {
                (SoftObjectImport.WhipResource, SoftObjectImport.WhipMatResource, "Assets/Resources/SoftObjects/Whip.fbx"),
                (SoftObjectImport.TentacleResource, SoftObjectImport.TentacleMatResource, "Assets/Resources/SoftObjects/Tentacle.fbx"),
                (SoftObjectImport.MetalChainResource, SoftObjectImport.MetalChainMatResource, "Assets/Resources/SoftObjects/MetalChain.fbx")
            })
            {
                ModelImporter importer = AssetImporter.GetAtPath(pair.Item3) as ModelImporter;
                Assert.NotNull(importer, pair.Item3);
                Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);

                GameObject prefab = Resources.Load<GameObject>(pair.Item1);
                Assert.NotNull(prefab, pair.Item1);

                Material mat = Resources.Load<Material>(pair.Item2);
                Assert.NotNull(mat, pair.Item2);

                int bones = 0;
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Soft_"))
                    {
                        bones++;
                    }
                }

                Assert.AreEqual(11, bones, $"{pair.Item1} has Soft_0..Soft_10");
            }
        }

        [Test]
        public void OniClothAttachmentsImportAsGenericWithThirteenBones()
        {
            foreach (var pair in new[]
            {
                (SoftObjectImport.TatteredCloakResource, SoftObjectImport.TatteredCloakMatResource, "Assets/Resources/SoftObjects/TatteredCloak.fbx"),
                (SoftObjectImport.ArmourWaistclothResource, SoftObjectImport.ArmourWaistclothMatResource, "Assets/Resources/SoftObjects/ArmourWaistcloth.fbx")
            })
            {
                ModelImporter importer = AssetImporter.GetAtPath(pair.Item3) as ModelImporter;
                Assert.NotNull(importer, pair.Item3);
                Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);

                GameObject prefab = Resources.Load<GameObject>(pair.Item1);
                Assert.NotNull(prefab, pair.Item1);

                Material mat = Resources.Load<Material>(pair.Item2);
                Assert.NotNull(mat, pair.Item2);

                int bones = 0;
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Cape_"))
                    {
                        bones++;
                    }
                }

                Assert.AreEqual(13, bones, $"{pair.Item1} has Cape_Root + Cape_{{L,C,R}}_{{1..4}}");
            }
        }

        [Test]
        public void TentacleSlither_DifferentPhaseOffsets_ProduceDistinctTipPositions()
        {
            SpringVec3[] rest = BuildLinearChain(10, 0.16f);
            var solverA = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip));
            var solverB = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip));

            solverA.SetSlither(true, amplitude: 0.18f, frequency: 2.5f, waveCount: 1.6f, phaseOffset: 0f);
            solverB.SetSlither(true, amplitude: 0.18f, frequency: 2.5f, waveCount: 1.6f, phaseOffset: (float)(Math.PI * 0.5));

            float dt = 1f / 60f;
            var fwd = new SpringVec3(0f, 0f, 1f);
            var up = new SpringVec3(0f, 1f, 0f);
            for (int step = 0; step < 30; step++)
            {
                solverA.Step(dt, rest, fwd, up, null, 0, 0f);
                solverB.Step(dt, rest, fwd, up, null, 0, 0f);
            }

            SpringVec3 tipA = solverA.GetNode(solverA.NodeCount - 1);
            SpringVec3 tipB = solverB.GetNode(solverB.NodeCount - 1);
            float separation = SpringVec3.Distance(tipA, tipB);
            Assert.Greater(separation, 0.05f, "Out-of-phase slither should produce distinct tip trajectories.");
        }

        [Test]
        public void TentacleReach_WithWrapRadius_CoilsDistalNodesAroundTargetSurface()
        {
            SpringVec3[] rest = BuildLinearChain(10, 0.18f);
            var solver = new ActiveSoftChainSolver(rest, SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip));

            var target = new SpringVec3(0.25f, 1.45f, 0.80f);
            const float wrapRadius = 0.18f;
            solver.SetReachTarget(target, strength: 0.95f, wrapRadius: wrapRadius, wrapDirection: 1f);

            float dt = 1f / 60f;
            var fwd = new SpringVec3(0f, 0f, 1f);
            var up = new SpringVec3(0f, 1f, 0f);
            for (int step = 0; step < 90; step++)
            {
                solver.Step(dt, rest, fwd, up, null, 0, 0f);
            }

            int n = solver.NodeCount;
            for (int i = n - 3; i < n; i++)
            {
                float d = SpringVec3.Distance(solver.GetNode(i), target);
                Assert.GreaterOrEqual(d, wrapRadius * 0.85f, $"Distal node {i} pierced target core.");
                Assert.LessOrEqual(d, wrapRadius + 0.25f, $"Distal node {i} did not hug target surface.");
            }

            // Compute total angular sweep across the distal half around target
            float totalSweepRad = 0f;
            int halfStart = n / 2;
            for (int i = halfStart; i < n - 1; i++)
            {
                SpringVec3 v0 = (solver.GetNode(i) - target).Normalized;
                SpringVec3 v1 = (solver.GetNode(i + 1) - target).Normalized;
                float dot = Math.Max(-1f, Math.Min(1f, SpringVec3.Dot(v0, v1)));
                totalSweepRad += (float)Math.Acos(dot);
            }

            Assert.Greater(totalSweepRad, 1.57f, "Distal half should curl > 90 deg around the target.");
        }
    }
}
