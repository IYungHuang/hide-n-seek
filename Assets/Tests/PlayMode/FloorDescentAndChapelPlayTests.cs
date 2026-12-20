using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests.PlayMode
{
    [TestFixture]
    public class FloorDescentAndChapelPlayTests
    {
        [UnityTest]
        public IEnumerator Floor1_BootsWithIntactChapel_Ch1Preset_AndActiveDistantHorrorDirector()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.InteriorStructuresEnabled = true;
            GrayboxBootstrap.FloorSurfacesEnabled = true;
            GrayboxBootstrap.LightingZonesEnabled = true;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
            GrayboxBootstrap.VentsAndLaddersEnabled = true;
            GrayboxBootstrap.ArchitecturalTrimEnabled = true;
            GrayboxBootstrap.SeedOverride = 20261215UL;

            try
            {
                SceneManager.LoadScene("Graybox");
                yield return null;
                yield return null;
                yield return null;

                FloorDescentProfile f1Profile = FloorDescentProfile.ForFloor(1);
                Assert.AreEqual(0, f1Profile.VisualChapterIndex, "Floor 1 must map to VisualChapterIndex 0 (Ch1 1965).");
                Assert.AreEqual(ChapterThemeId.Chapter1_Archival1965, ChapterVisualPreset.ActiveChapter,
                    "Floor 1 must keep Ch1 1965 silver-halide visual preset.");

                DistantHorrorCueDirector director = Object.FindObjectOfType<DistantHorrorCueDirector>();
                Assert.IsNotNull(director, "Expected DistantHorrorCueDirector to be active on Floor 1.");
                Assert.AreEqual(1, director.CurrentProfile.Floor, "DistantHorrorCueDirector should hold Floor 1 profile.");
                Assert.Greater(director.NextCueDelay, 0f, "DistantHorrorCueDirector should schedule a positive cue delay.");

                ChapelStageMarker[] markers = Object.FindObjectsOfType<ChapelStageMarker>();
                Assert.Greater(markers.Length, 0, "Expected at least one SubterraneanChapel with ChapelStageMarker on Floor 1.");
                for (int i = 0; i < markers.Length; i++)
                {
                    Assert.AreEqual(ChapelMutationStage.Stage1_Intact, markers[i].Stage,
                        "Floor 1 SubterraneanChapel must be Stage1_Intact.");
                    Assert.IsFalse(markers[i].HasColdMist, "Floor 1 SubterraneanChapel must not have cold mist.");
                    Assert.IsFalse(markers[i].HasCollapsedRubble, "Floor 1 SubterraneanChapel must not have collapsed rubble.");
                }
            }
            finally
            {
                GrayboxBootstrap.SeedOverride = null;
                GrayboxBootstrap.StartFloor = 1;
            }
        }

        [UnityTest]
        public IEnumerator SubterraneanChapel_Floor5_SpawnsStage2DampTilted_WithGroundedTiltedPews()
        {
            var roomObj = new GameObject("TestChapelRoom_F5");
            try
            {
                Room room = roomObj.AddComponent<Room>();
                room.Coord = new Vector2Int(0, 0);
                room.Center = Vector3.zero;
                room.Size = 7.5f;

                var assignment = new RoomArchetypeAssignment(
                    new RoomId(0, 0),
                    RoomArchetypeId.SubterraneanChapel,
                    RoomStructurePreset.Empty,
                    null,
                    RoomLightMode.Normal,
                    "SEC-05",
                    0,
                    hasSeismograph: false,
                    flickerSeed: 5UL);

                GameObject setpiece = RoomHeroSetpieces.SpawnForRoom(
                    room,
                    assignment,
                    ceilingHeight: 8.5f,
                    megaRole: MegaChamberRole.None,
                    megaAxisYaw: 0f,
                    floor: 5);

                yield return null;
                Physics.SyncTransforms();

                Assert.IsNotNull(setpiece, "HeroSetpiece should be created for SubterraneanChapel on Floor 5.");
                ChapelStageMarker marker = setpiece.GetComponent<ChapelStageMarker>();
                Assert.IsNotNull(marker, "ChapelStageMarker missing on Floor 5 SubterraneanChapel.");
                Assert.AreEqual(ChapelMutationStage.Stage2_DampTilted, marker.Stage,
                    "Floor 5 SubterraneanChapel should be Stage2_DampTilted.");

                int pewCount = 0;
                int tiltedPewCount = 0;
                foreach (Transform child in setpiece.transform)
                {
                    if (!child.name.StartsWith("Chapel_Pew_"))
                    {
                        continue;
                    }

                    pewCount++;
                    BoxCollider col = child.GetComponent<BoxCollider>();
                    Assert.IsNotNull(col, $"Pew '{child.name}' is missing a BoxCollider.");
                    Assert.IsTrue(col.enabled && !col.isTrigger, $"Pew '{child.name}' collider must be enabled and non-trigger.");
                    Assert.That(col.bounds.min.y, Is.InRange(-0.15f, 0.15f),
                        $"Pew '{child.name}' collider bottom must stay grounded at y=0 (was {col.bounds.min.y:0.000}).");

                    Transform tiltPivot = child.Find("TiltPivot");
                    if (tiltPivot != null)
                    {
                        float roll = Mathf.Abs(Mathf.DeltaAngle(0f, tiltPivot.localEulerAngles.z));
                        if (roll >= 10f)
                        {
                            tiltedPewCount++;
                        }
                    }
                }

                Assert.Greater(pewCount, 0, "Expected pews to be spawned in Stage 2 SubterraneanChapel.");
                Assert.GreaterOrEqual(tiltedPewCount, 1, "Expected at least one tilted pew in Stage 2 SubterraneanChapel.");
            }
            finally
            {
                Object.Destroy(roomObj);
            }
        }

        [UnityTest]
        public IEnumerator SubterraneanChapel_Floor10_SpawnsStage3CollapsedAbyss_WithGroundedRubbleAndColdMist()
        {
            var roomObj = new GameObject("TestChapelRoom_F10");
            try
            {
                Room room = roomObj.AddComponent<Room>();
                room.Coord = new Vector2Int(1, 1);
                room.Center = Vector3.zero;
                room.Size = 7.5f;

                var assignment = new RoomArchetypeAssignment(
                    new RoomId(1, 1),
                    RoomArchetypeId.SubterraneanChapel,
                    RoomStructurePreset.Empty,
                    null,
                    RoomLightMode.Normal,
                    "SEC-10",
                    0,
                    hasSeismograph: false,
                    flickerSeed: 10UL);

                FloorDescentProfile f10Profile = FloorDescentProfile.ForFloor(10);
                GameObject setpiece = RoomHeroSetpieces.SpawnForRoom(
                    room,
                    assignment,
                    ceilingHeight: 8.5f,
                    megaRole: MegaChamberRole.None,
                    megaAxisYaw: 0f,
                    floor: 10);

                GameObject particles = RoomAtmosphereParticles.SpawnForRoom(
                    room,
                    RoomArchetypeId.SubterraneanChapel,
                    7.5f,
                    8.5f,
                    f10Profile);

                yield return null;
                Physics.SyncTransforms();

                Assert.IsNotNull(setpiece, "HeroSetpiece should be created for SubterraneanChapel on Floor 10.");
                ChapelStageMarker marker = setpiece.GetComponent<ChapelStageMarker>();
                Assert.IsNotNull(marker, "ChapelStageMarker missing on Floor 10 SubterraneanChapel.");
                Assert.AreEqual(ChapelMutationStage.Stage3_CollapsedAbyss, marker.Stage,
                    "Floor 10 SubterraneanChapel should be Stage3_CollapsedAbyss.");
                Assert.IsTrue(marker.HasColdMist, "Floor 10 SubterraneanChapel should enable cold mist.");
                Assert.IsTrue(f10Profile.ChapelHasColdMist, "FloorDescentProfile.ForFloor(10).ChapelHasColdMist must be true.");
                Assert.IsTrue(marker.HasCollapsedRubble, "Floor 10 SubterraneanChapel should enable collapsed rubble.");

                int rubbleCount = 0;
                BoxCollider[] colliders = setpiece.GetComponentsInChildren<BoxCollider>(false);
                Assert.Greater(colliders.Length, 0, "Expected grounded colliders under Floor 10 SubterraneanChapel.");
                for (int i = 0; i < colliders.Length; i++)
                {
                    BoxCollider col = colliders[i];
                    Assert.IsFalse(col.isTrigger, $"Collider on '{col.gameObject.name}' must be non-trigger.");
                    Assert.That(col.bounds.min.y, Is.InRange(-0.15f, 0.15f),
                        $"Prop '{col.gameObject.name}' must be grounded at y=0 (min.y={col.bounds.min.y:0.000}).");

                    if (col.gameObject.name.StartsWith("Chapel_CollapsedRubble_"))
                    {
                        rubbleCount++;
                        Assert.AreEqual(GrayboxLayers.TallWall, col.gameObject.layer,
                            $"Rubble '{col.gameObject.name}' must be on GrayboxLayers.TallWall.");
                    }
                }

                Assert.GreaterOrEqual(rubbleCount, 1, "Expected at least one grounded rubble chunk in Stage 3 Chapel.");

                Assert.IsNotNull(particles, "Expected AtmosphereParticles on Floor 10 SubterraneanChapel.");
                Transform coldMist = particles.transform.Find("ChapelColdMist");
                Assert.IsNotNull(coldMist, "Expected ChapelColdMist particle emitter on Floor 10 SubterraneanChapel.");
                ParticleSystem mistPs = coldMist.GetComponent<ParticleSystem>();
                Assert.IsNotNull(mistPs);
                Assert.IsFalse(mistPs.main.prewarm, "ChapelColdMist must use prewarm = false for zero startup hitch.");
            }
            finally
            {
                Object.Destroy(roomObj);
            }
        }
    }
}
