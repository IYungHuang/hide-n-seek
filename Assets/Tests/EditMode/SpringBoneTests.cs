using System;
using System.Collections.Generic;
using HideNSeek.Core;
using HideNSeek.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.Tests
{
    public class SpringBoneTests
    {
        private static SpringVec3[][] BuildThreeChainCape(float rootX, float rootZ, float topY = 1.4f, float segLen = 0.175f)
        {
            float[] xOffsets = { -0.15f, 0f, 0.15f };
            var chains = new SpringVec3[3][];
            for (int c = 0; c < 3; c++)
            {
                chains[c] = new SpringVec3[5];
                for (int i = 0; i < 5; i++)
                {
                    chains[c][i] = new SpringVec3(rootX + xOffsets[c], topY - segLen * i, rootZ);
                }
            }

            return chains;
        }

        private static SpringLink[] BuildLateralLinks(SpringVec3[][] rest)
        {
            var links = new List<SpringLink>();
            for (int c = 0; c < rest.Length - 1; c++)
            {
                for (int i = 1; i < rest[c].Length; i++)
                {
                    float d = SpringVec3.Distance(rest[c][i], rest[c + 1][i]);
                    links.Add(new SpringLink(c, i, c + 1, i, d, 0.68f, 1.08f));
                }
            }

            return links.ToArray();
        }

        private static SpringVec3[][] OffsetChainsZ(SpringVec3[][] basePose, float deltaZ)
        {
            var pose = new SpringVec3[basePose.Length][];
            for (int c = 0; c < basePose.Length; c++)
            {
                pose[c] = new SpringVec3[basePose[c].Length];
                for (int i = 0; i < basePose[c].Length; i++)
                {
                    SpringVec3 p = basePose[c][i];
                    pose[c][i] = new SpringVec3(p.X, p.Y, p.Z + deltaZ);
                }
            }

            return pose;
        }

        [Test]
        public void SegmentLengthsStayExactUnderAccelerationAndHardBraking()
        {
            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            var solver = new SpringBoneSolver(rest, BuildLateralLinks(rest), SpringBoneConfig.DefaultCape);

            float dt = 1f / 60f;
            float z = 0f;
            float v = 0f;

            // Accelerate at 6 m/s^2 for 0.6s, then brake at 9 m/s^2 for 0.4s
            for (int step = 0; step < 60; step++)
            {
                float accel = step < 36 ? 6f : -9f;
                v = Mathf.Max(0f, v + accel * dt);
                z += v * dt;

                SpringVec3[][] pose = OffsetChainsZ(rest, z);
                solver.Step(dt, pose, null, 0, 0f);

                for (int c = 0; c < solver.ChainCount; c++)
                {
                    for (int i = 1; i < solver.NodeCount(c); i++)
                    {
                        float actual = SpringVec3.Distance(solver.GetNode(c, i), solver.GetNode(c, i - 1));
                        Assert.AreEqual(solver.GetSegmentLength(c, i), actual, 1e-3f, $"chain {c} seg {i} step {step}");
                    }
                }
            }
        }

        [Test]
        public void InertiaTrailsBehindDuringSprintAndOvershootsForwardOnSuddenStop()
        {
            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            SpringBoneConfig cfg = SpringBoneConfig.DefaultCape;
            var solver = new SpringBoneSolver(rest, BuildLateralLinks(rest), cfg);

            float dt = 1f / 60f;
            float z = 0f;
            float v = 0f;

            // Ramp up smoothly at 8 m/s^2 to 5.5 m/s over 0.6s: hem must trail behind (-Z relative to root)
            for (int step = 0; step < 36; step++)
            {
                v = Mathf.Min(5.5f, v + 8f * dt);
                z += v * dt;
                solver.Step(dt, OffsetChainsZ(rest, z), null, 0, 0f);
            }

            float hemTrail = solver.GetNode(1, 4).Z - z;
            Assert.Less(hemTrail, -0.15f, "cape hem trails behind during sprint");

            // Sudden stop: root stays at z, hem should swing forward past vertical (+Z)
            float maxForwardSwing = float.MinValue;
            for (int step = 0; step < 30; step++)
            {
                solver.Step(dt, OffsetChainsZ(rest, z), null, 0, 0f);
                maxForwardSwing = Mathf.Max(maxForwardSwing, solver.GetNode(1, 4).Z - z);
            }

            Assert.Greater(maxForwardSwing, 0.01f, "cape hem swings forward slightly on sudden brake");

            // Settle for 2.0s: returns near vertical rest
            for (int step = 0; step < 120; step++)
            {
                solver.Step(dt, OffsetChainsZ(rest, z), null, 0, 0f);
            }

            Assert.Less(Mathf.Abs(solver.GetNode(1, 4).Z - z), 0.03f, "cape hem settles back to vertical under gravity");
        }

        [Test]
        public void SoftMaterialCatalogDifferentiatesHeavyCanvasFromRubberWhip()
        {
            SoftMaterialSpec canvas = SoftMaterialCatalog.For(SoftMaterialKind.HeavyCanvas);
            SoftMaterialSpec whip = SoftMaterialCatalog.For(SoftMaterialKind.RubberWhip);

            Assert.AreEqual(0f, canvas.CollisionBounce, "cloth does not bounce off bodies");
            Assert.Greater(whip.CollisionBounce, 0.1f, "rubber whip retains bounce");
            Assert.Greater(canvas.InternalDamping, whip.InternalDamping, "cloth damps internal vibration faster");
            Assert.Greater(whip.RootBendingStiffness, canvas.RootBendingStiffness * 3f, "whip is much springier");

            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            var canvasSolver = new SpringBoneSolver(rest, BuildLateralLinks(rest), SpringBoneConfig.FromMaterial(SoftMaterialKind.HeavyCanvas));
            var whipSolver = new SpringBoneSolver(rest, BuildLateralLinks(rest), SpringBoneConfig.FromMaterial(SoftMaterialKind.RubberWhip));

            float dt = 1f / 60f;
            float z = 0f;
            float v = 0f;
            for (int step = 0; step < 36; step++)
            {
                v = Mathf.Min(5.5f, v + 8f * dt);
                z += v * dt;
                SpringVec3[][] pose = OffsetChainsZ(rest, z);
                canvasSolver.Step(dt, pose, null, 0, 0f);
                whipSolver.Step(dt, pose, null, 0, 0f);
            }

            float canvasSwing = 0f;
            float whipSwing = 0f;
            for (int step = 0; step < 45; step++)
            {
                SpringVec3[][] pose = OffsetChainsZ(rest, z);
                canvasSolver.Step(dt, pose, null, 0, 0f);
                whipSolver.Step(dt, pose, null, 0, 0f);
                canvasSwing = Mathf.Max(canvasSwing, canvasSolver.GetNode(1, 4).Z - z);
                whipSwing = Mathf.Max(whipSwing, whipSolver.GetNode(1, 4).Z - z);
            }

            Assert.Less(canvasSwing, whipSwing, "heavy canvas overshoots/rebounds less than rubber whip on sudden brake");
        }

        [Test]
        public void SurvivorLocomotionMixesBackwardAndStrafeGaits()
        {
            SurvivorLocomotion.Weights idle = SurvivorLocomotion.Mix(0f, 0f);
            Assert.AreEqual(1f, idle.Idle, 1e-5f);

            SurvivorLocomotion.Weights walkBack = SurvivorLocomotion.Mix(-1.28f, 0f);
            Assert.AreEqual(1f, walkBack.WalkBack, 1e-4f);
            Assert.AreEqual(0f, walkBack.Walk, 1e-4f);

            SurvivorLocomotion.Weights strafeLeft = SurvivorLocomotion.Mix(0f, -SurvivorLocomotion.SideStepSpeed);
            Assert.AreEqual(1f, strafeLeft.SideLeft, 1e-4f);
            Assert.AreEqual(0f, strafeLeft.SideRight, 1e-4f);
        }

        [Test]
        public void AnalyticalCapsulesPreventLegAndTorsoPenetration()
        {
            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            SpringBoneConfig cfg = SpringBoneConfig.DefaultCape;
            var solver = new SpringBoneSolver(rest, BuildLateralLinks(rest), cfg);

            // Sweep a thigh capsule straight backward into the hanging chains
            var thigh = new SpringCapsule(new SpringVec3(0f, 0.90f, 0.12f), new SpringVec3(0f, 0.50f, 0.18f), 0.12f);
            var colliders = new[] { thigh };

            for (int step = 0; step < 20; step++)
            {
                solver.Step(1f / 60f, rest, colliders, 1, 0f);
            }

            float minRequired = thigh.Radius + cfg.NodeRadius - 1e-3f;
            for (int c = 0; c < solver.ChainCount; c++)
            {
                for (int i = 1; i < solver.NodeCount(c); i++)
                {
                    SpringVec3 p = solver.GetNode(c, i);
                    SpringVec3 ab = thigh.B - thigh.A;
                    float t = Mathf.Clamp01(SpringVec3.Dot(p - thigh.A, ab) / ab.LengthSq);
                    SpringVec3 q = thigh.A + ab * t;
                    float dist = SpringVec3.Distance(p, q);
                    Assert.GreaterOrEqual(dist, minRequired, $"node ({c},{i}) penetrated thigh capsule");
                }
            }
        }

        [Test]
        public void LateralLinksKeepFabricCohesiveAndTeleportSnapsWithoutVelocitySpike()
        {
            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            SpringBoneConfig cfg = SpringBoneConfig.DefaultCape;
            cfg.TeleportDistance = 0.75f;
            SpringLink[] links = BuildLateralLinks(rest);
            var solver = new SpringBoneSolver(rest, links, cfg);

            // Pull left chain's rest pose sideways by 0.6m while center/right stay put
            var pulledPose = OffsetChainsZ(rest, 0f);
            for (int i = 1; i < 5; i++)
            {
                pulledPose[0][i] = new SpringVec3(pulledPose[0][i].X - 0.6f, pulledPose[0][i].Y, pulledPose[0][i].Z);
            }

            for (int step = 0; step < 30; step++)
            {
                solver.Step(1f / 60f, pulledPose, null, 0, 0f);
            }

            float linkDist = SpringVec3.Distance(solver.GetNode(0, 4), solver.GetNode(1, 4));
            Assert.LessOrEqual(linkDist, links[3].RestDistance * links[3].MaxRatio + 0.02f, "lateral link keeps fabric strips cohesive");

            // Teleport root 5m in one frame: must snap cleanly with zero velocity spike
            SpringVec3[][] teleported = OffsetChainsZ(rest, 5.0f);
            solver.Step(1f / 60f, teleported, null, 0, 0f);
            Assert.AreEqual(5.0f, solver.GetNode(1, 4).Z, 1e-4f, "teleport snaps hem immediately");
            solver.Step(1f / 60f, teleported, null, 0, 0f);
            Assert.AreEqual(5.0f, solver.GetNode(1, 4).Z, 1e-3f, "no residual velocity after teleport snap");
        }

        [Test]
        public void FrameRateIndependenceBetween30HzAnd120Hz()
        {
            SpringVec3[][] rest = BuildThreeChainCape(0f, 0f);
            var solver30 = new SpringBoneSolver(rest, BuildLateralLinks(rest), SpringBoneConfig.DefaultCape);
            var solver120 = new SpringBoneSolver(rest, BuildLateralLinks(rest), SpringBoneConfig.DefaultCape);

            for (int i = 1; i <= 15; i++)
            {
                float z = (i / 30f) * 3.0f;
                solver30.Step(1f / 30f, OffsetChainsZ(rest, z), null, 0, 0f);
            }

            for (int i = 1; i <= 60; i++)
            {
                float z = (i / 120f) * 3.0f;
                solver120.Step(1f / 120f, OffsetChainsZ(rest, z), null, 0, 0f);
            }

            float diff = SpringVec3.Distance(solver30.GetNode(1, 4), solver120.GetNode(1, 4));
            Assert.Less(diff, 0.04f, $"30Hz vs 120Hz hem divergence {diff:F4}m");
        }

        [Test]
        public void SurvivorCapeAssetImportsAsGenericAndFitsSurvivorBackWithoutPenetration()
        {
            ModelImporter importer = AssetImporter.GetAtPath(SurvivorCapeImport.ModelPath) as ModelImporter;
            Assert.NotNull(importer, "SurvivorCape.fbx importer exists");
            Assert.AreEqual(ModelImporterAnimationType.Generic, importer.animationType);

            GameObject capePrefab = Resources.Load<GameObject>(SurvivorCapeImport.ResourceModelPath);
            Assert.NotNull(capePrefab, "SurvivorCape loads from Resources");

            Material capeMat = Resources.Load<Material>(SurvivorCapeImport.ResourceMaterialPath);
            Assert.NotNull(capeMat, "Mat_SurvivorCape loads from Resources");
            Assert.AreEqual("HideNSeek/SurvivorBody", capeMat.shader.name);

            int boneCount = 0;
            foreach (Transform t in capePrefab.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Cape_"))
                {
                    boneCount++;
                }
            }

            Assert.AreEqual(13, boneCount, "Cape_Root + 12 spring bones");

            SkinnedMeshRenderer smr = capePrefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.NotNull(smr);
            Mesh capeMesh = smr.sharedMesh;
            Assert.NotNull(capeMesh);
            Assert.IsTrue(capeMesh.isReadable);

            float minY = float.MaxValue;
            float maxY = float.MinValue;
            foreach (Vector3 v in capeMesh.vertices)
            {
                Vector3 w = smr.transform.TransformPoint(v);
                minY = Mathf.Min(minY, w.y);
                maxY = Mathf.Max(maxY, w.y);
            }

            Assert.Less(maxY, 1.48f, "cape collar stays below Survivor neck/eyes");
            Assert.GreaterOrEqual(minY, 0.65f, "cape hem stays above knee");
            Assert.LessOrEqual(minY, 0.78f, "cape hem reaches mid-thigh");

            // Verify cape sits behind Survivor's back mesh in Unity coordinates (Survivor faces -Z or +Z depending on import, check Z sign)
            GameObject survivorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorImport.ModelPath);
            Assert.NotNull(survivorPrefab);
            SkinnedMeshRenderer bodySmr = null;
            foreach (SkinnedMeshRenderer r in survivorPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "Body")
                {
                    bodySmr = r;
                    break;
                }
            }

            Assert.NotNull(bodySmr);
            Vector3[] bodyVerts = bodySmr.sharedMesh.vertices;
            int penetrating = 0;
            foreach (Vector3 v in capeMesh.vertices)
            {
                Vector3 wp = smr.transform.TransformPoint(v);
                // Check nearest Body vertex in (X,Y) within 2.5 cm: cape Z must stay behind (more negative) than body Z
                float minDist = float.MaxValue;
                Vector3 nearestBody = Vector3.zero;
                for (int i = 0; i < bodyVerts.Length; i++)
                {
                    Vector3 bw = bodySmr.transform.TransformPoint(bodyVerts[i]);
                    float d = (bw - wp).sqrMagnitude;
                    if (d < minDist)
                    {
                        minDist = d;
                        nearestBody = bw;
                    }
                }

                if (Mathf.Abs(wp.x - nearestBody.x) < 0.025f && Mathf.Abs(wp.y - nearestBody.y) < 0.025f && wp.z > nearestBody.z + 0.001f)
                {
                    penetrating++;
                }
            }

            Assert.AreEqual(0, penetrating, "no cape vertex penetrates Survivor back mesh");
        }
    }
}
