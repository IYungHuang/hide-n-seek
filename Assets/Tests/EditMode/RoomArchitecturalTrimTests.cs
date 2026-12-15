using NUnit.Framework;
using UnityEngine;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class RoomArchitecturalTrimTests
    {
        private GameObject roomObj;
        private Room room;

        [SetUp]
        public void SetUp()
        {
            roomObj = new GameObject("TestHexRoom");
            room = roomObj.AddComponent<Room>();
            room.Size = 7.5f;
        }

        [TearDown]
        public void TearDown()
        {
            if (roomObj != null)
            {
                Object.DestroyImmediate(roomObj);
            }
        }

        [Test]
        public void BuildFor_HasZeroColliders_BatchesIntoFourMeshes_AndAssignsCeilingLayer()
        {
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, RoomTrimStyle.Industrial, seed: 42);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            Assert.IsNotNull(trim);
            Assert.IsNotNull(trim.TrimRoot);
            Assert.IsTrue(trim.TrimRoot.transform.IsChildOf(room.transform), "Trim must be parented under Room for B-029 moves/rotations.");

            Collider[] colliders = trim.TrimRoot.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(0, colliders.Length, "Architectural trim must be purely visual with zero colliders.");

            MeshFilter[] filters = trim.TrimRoot.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(5, filters.Length, "Expected 5 batched meshes (steel, baseboards, ceiling beams, cables, restrained architectural emissives).");

            Transform beams = trim.TrimRoot.transform.Find("Trim_CeilingBeams");
            Transform cables = trim.TrimRoot.transform.Find("Trim_CatenaryCables");
            Transform steel = trim.TrimRoot.transform.Find("Trim_StructuralSteel");
            Transform baseboards = trim.TrimRoot.transform.Find("Trim_Baseboards");
            Transform strips = trim.TrimRoot.transform.Find("Trim_EmissiveStrips");
            Transform stripWash = trim.TrimRoot.transform.Find("Trim_StripWash");

            Assert.IsNotNull(beams);
            Assert.IsNotNull(cables);
            Assert.IsNotNull(steel);
            Assert.IsNotNull(baseboards);
            Assert.IsNotNull(strips);
            Assert.IsNull(stripWash, "Trim_StripWash neon hex outline must be removed.");

            Assert.AreEqual(GrayboxLayers.Ceiling, beams.gameObject.layer, "Ceiling beams must use Ceiling layer.");
            Assert.AreEqual(GrayboxLayers.Ceiling, cables.gameObject.layer, "Hanging cables must use Ceiling layer.");
            Assert.AreEqual(roomObj.layer, steel.gameObject.layer);
            Assert.AreEqual(roomObj.layer, baseboards.gameObject.layer);
        }

        [Test]
        public void BaseboardsAndWallConduits_NeverIntrudeIntoDoorwayOpenings()
        {
            float[] gaps = { 1.15f, 1.80f, 1.15f, 1.40f, 1.15f, 1.15f };
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, RoomTrimStyle.Industrial, seed: 101, wallHeight: 4.0f, wallThickness: 0.5f, edgeHalfGaps: gaps);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            var checkedParts = new[] { "Trim_Baseboards", "Trim_StructuralSteel" };
            float apothem = spec.HexRadius * Mathf.Sqrt(3f) * 0.5f;
            float wallFaceDist = apothem - spec.WallThickness * 0.5f;

            foreach (string partName in checkedParts)
            {
                MeshFilter mf = trim.TrimRoot.transform.Find(partName).GetComponent<MeshFilter>();
                Vector3[] verts = mf.sharedMesh.vertices;
                Assert.Greater(verts.Length, 0);

                for (int e = 0; e < 6; e++)
                {
                    float aRad = Mathf.Deg2Rad * (30f + e * 60f);
                    float bRad = Mathf.Deg2Rad * (30f + (e + 1) * 60f);
                    Vector3 a = new Vector3(Mathf.Cos(aRad), 0f, Mathf.Sin(aRad)) * spec.HexRadius;
                    Vector3 b = new Vector3(Mathf.Cos(bRad), 0f, Mathf.Sin(bRad)) * spec.HexRadius;
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 outward = mid.normalized;
                    Vector3 along = (b - a).normalized;

                    foreach (Vector3 v in verts)
                    {
                        float projOut = Vector3.Dot(new Vector3(v.x, 0f, v.z), outward);
                        if (projOut < wallFaceDist - 0.35f)
                        {
                            continue;
                        }

                        float projAlong = Mathf.Abs(Vector3.Dot(new Vector3(v.x, 0f, v.z) - mid, along));
                        Assert.GreaterOrEqual(
                            projAlong,
                            gaps[e] - 0.001f,
                            $"{partName} vertex {v} intruded into doorway opening on edge {e} (halfGap={gaps[e]}).");
                    }
                }
            }
        }

        [Test]
        public void CatenaryCables_RespectHeadroomClearance_AndCeilingBeamsStayNearTop()
        {
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, RoomTrimStyle.Industrial, seed: 777, wallHeight: 4.0f);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            Mesh cableMesh = trim.TrimRoot.transform.Find("Trim_CatenaryCables").GetComponent<MeshFilter>().sharedMesh;
            float minCableY = float.MaxValue;
            foreach (Vector3 v in cableMesh.vertices)
            {
                minCableY = Mathf.Min(minCableY, v.y);
            }

            Assert.GreaterOrEqual(
                minCableY,
                RoomArchitecturalTrim.MinCableClearanceY - 0.05f,
                $"Cable sagged too low ({minCableY:F3} m); must stay above headroom clearance.");

            Mesh beamMesh = trim.TrimRoot.transform.Find("Trim_CeilingBeams").GetComponent<MeshFilter>().sharedMesh;
            float minBeamY = float.MaxValue;
            float maxBeamY = float.MinValue;
            foreach (Vector3 v in beamMesh.vertices)
            {
                minBeamY = Mathf.Min(minBeamY, v.y);
                maxBeamY = Mathf.Max(maxBeamY, v.y);
            }

            Assert.GreaterOrEqual(minBeamY, spec.WallHeight - RoomArchitecturalTrim.CeilingBeamDepth - 0.05f);
            Assert.LessOrEqual(maxBeamY, spec.WallHeight + 0.01f);
        }

        [Test]
        public void BuildFor_AdaptsToCustomRoomRadiusAndHeight_AndAllStyles()
        {
            var styles = new[] { RoomTrimStyle.Industrial, RoomTrimStyle.Clinical, RoomTrimStyle.Chapel };
            float[] radii = { 5.0f, 7.5f, 11.0f };
            float[] heights = { 3.2f, 4.0f, 5.5f };

            for (int i = 0; i < styles.Length; i++)
            {
                room.Size = radii[i];
                RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, styles[i], seed: 10 + i, wallHeight: heights[i]);
                RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

                Mesh steelMesh = trim.TrimRoot.transform.Find("Trim_StructuralSteel").GetComponent<MeshFilter>().sharedMesh;
                Bounds bounds = steelMesh.bounds;

                Assert.Greater(bounds.max.y, heights[i] - 0.05f, $"Columns should reach wall height {heights[i]} for {styles[i]}.");
                Assert.LessOrEqual(bounds.max.y, heights[i] + 0.05f);
                Assert.Greater(bounds.extents.x, radii[i] * 0.70f, $"Trim should scale outward with custom radius {radii[i]}.");
                Assert.LessOrEqual(bounds.extents.x, radii[i] + 0.1f);
            }
        }

        [Test]
        public void BuildFor_HigherCeilingAddsUpperVaultBandOnCeilingLayer()
        {
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, RoomTrimStyle.Chapel, seed: 99, wallHeight: 4.0f, wallThickness: 0.5f, edgeHalfGaps: null, ceilingHeight: 5.4f);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            Mesh steelMesh = trim.TrimRoot.transform.Find("Trim_StructuralSteel").GetComponent<MeshFilter>().sharedMesh;
            Mesh ceilingMesh = trim.TrimRoot.transform.Find("Trim_CeilingBeams").GetComponent<MeshFilter>().sharedMesh;

            Assert.Greater(steelMesh.bounds.max.y, 5.35f, "Corner columns must extend to the vaulted ceiling height.");
            Assert.LessOrEqual(ceilingMesh.bounds.min.y, 4.0f, "Upper vault band must seamlessly meet the 4m lower walls.");
            Assert.Greater(ceilingMesh.bounds.max.y, 5.35f, "Upper vault and beams must reach 5.4m.");
        }

        [Test]
        public void BuildFor_MergedOpenEdgeSkipsWallTrimAndSupports8_5mCathedralVault()
        {
            const int openEdge = 2;
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(
                room, RoomTrimStyle.Chapel, seed: 7,
                wallHeight: 4.0f, wallThickness: 0.5f, edgeHalfGaps: null,
                ceilingHeight: 8.5f, openEdgeMask: 1 << openEdge);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            Mesh steelMesh = trim.TrimRoot.transform.Find("Trim_StructuralSteel").GetComponent<MeshFilter>().sharedMesh;
            Mesh ceilingMesh = trim.TrimRoot.transform.Find("Trim_CeilingBeams").GetComponent<MeshFilter>().sharedMesh;

            Assert.Greater(steelMesh.bounds.max.y, 8.45f, "Cathedral columns must reach 8.5m.");
            Assert.Greater(ceilingMesh.bounds.max.y, 8.45f, "Cathedral vault beams must reach 8.5m.");
            Assert.AreEqual(0, trim.TrimRoot.GetComponentsInChildren<Collider>(true).Length);
        }

        [Test]
        public void BuildFor_RemovesHexPerimeterBaseboardNeonAndStripWash()
        {
            RoomTrimSpec spec = RoomTrimSpec.DefaultFor(room, RoomTrimStyle.Industrial, seed: 19, wallHeight: 4.0f);
            RoomArchitecturalTrim trim = RoomArchitecturalTrim.BuildFor(room, spec);

            Assert.IsNull(trim.TrimRoot.transform.Find("Trim_StripWash"), "Hex perimeter strip wash must not be generated.");

            Mesh emissiveMesh = trim.TrimRoot.transform.Find("Trim_EmissiveStrips").GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(emissiveMesh.vertexCount, 0, "Ceiling fixtures and 2 restrained column indicators should remain.");
            foreach (Vector3 v in emissiveMesh.vertices)
            {
                Assert.Greater(v.y, 1.5f, $"Found low baseboard-height emissive vertex at y={v.y:F3}; hex perimeter baseboard neon must be removed.");
            }
        }
    }
}
