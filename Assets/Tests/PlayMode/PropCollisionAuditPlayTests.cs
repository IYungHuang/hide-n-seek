using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests.PlayMode
{
    [TestFixture]
    public class PropCollisionAuditPlayTests
    {
        private static readonly string[] SolidFurniturePrefixes =
        {
            "MessHallTable_",
            "DormBunkBed_",
            "DormSinkUnit",
            "Chapel_AltarTable",
            "Chapel_Pew_",
            "Ward_Bed_",
            "Ward_Cart_",
            "Ward_AutopsyTable",
            "Ward_SpecimenTank",
            "Lavatory_SinkUnit_",
            "ObsTapeMainframe_",
            "ObsArchiveRack_",
            "HVTransformer_",
            "BoilerPipeManifold_",
            "BoilerConcreteDebris",
            "TunnelPipeManifold",
            "TunnelConcreteDebris",
            "InspectionConsole",
            "InspectionCabinet"
        };

        private static readonly string[] StructuralPillarPrefixes =
        {
            "Interior_",
            "NavePier_",
            "ZBafflePier_",
            "ZBaffleLower_",
            "ObsCorePost_",
            "CagePost_",
            "SubstationHVCore",
            "CatwalkSupportPier_",
            "CornerBulkheadCol_",
            "CoolingTower"
        };

        [UnityTest]
        public IEnumerator RealFloor_SolidPropsAreGrounded_NonTrigger_AndNeverClipStructuralPillars()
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

            SceneManager.LoadScene("Graybox");
            yield return null;
            yield return null;
            yield return null;

            Physics.SyncTransforms();

            Room[] rooms = Object.FindObjectsOfType<Room>();
            Assert.Greater(rooms.Length, 0, "Expected rooms to be spawned on floor 1.");

            int auditedFurnitureCount = 0;
            int auditedGenericPropCount = 0;
            var violations = new List<string>();

            for (int r = 0; r < rooms.Length; r++)
            {
                Room room = rooms[r];
                float floorY = room.Center.y;

                // (e) ArchitecturalTrim must always have strictly 0 colliders.
                Transform trim = room.transform.Find("ArchitecturalTrim");
                if (trim != null)
                {
                    Collider[] trimCols = trim.GetComponentsInChildren<Collider>(true);
                    if (trimCols.Length != 0)
                    {
                        violations.Add($"Room {room.Coord}: ArchitecturalTrim has {trimCols.Length} colliders (expected 0).");
                    }
                }

                // (d) Hero narrative rooms (SubterraneanChapel, QuarantineWard) must stay isolated from random props & cooling towers.
                bool isHeroRoom = room.TryGetComponent(out RoomArchetypeTag tag)
                    && (tag.Archetype == RoomArchetypeId.SubterraneanChapel || tag.Archetype == RoomArchetypeId.QuarantineWard);

                var roomFurnitureColliders = new List<Collider>();
                var roomPillarColliders = new List<Collider>();

                foreach (Transform t in room.GetComponentsInChildren<Transform>(false))
                {
                    if (!t.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    string name = t.name;

                    if (isHeroRoom && (name.StartsWith("Prop_") || name.StartsWith("CoolingTower")))
                    {
                        violations.Add($"Hero room {room.Coord} ({tag.Archetype}) must not contain '{name}'.");
                    }

                    // Collect structural pillars/bulkheads in this room.
                    if (MatchesPrefix(name, StructuralPillarPrefixes))
                    {
                        Collider pCol = t.GetComponent<Collider>();
                        if (pCol != null && pCol.enabled && !pCol.isTrigger)
                        {
                            roomPillarColliders.Add(pCol);
                        }
                    }

                    // (a) + (b) Audit solid hero furniture props.
                    if (MatchesPrefix(name, SolidFurniturePrefixes))
                    {
                        auditedFurnitureCount++;
                        Collider col = t.GetComponent<Collider>();
                        if (col == null || !col.enabled || col.isTrigger)
                        {
                            violations.Add($"Room {room.Coord}: solid furniture '{name}' is missing an enabled non-trigger Collider.");
                            continue;
                        }

                        float bottomDelta = col.bounds.min.y - floorY;
                        if (bottomDelta < -0.15f || bottomDelta > 0.15f)
                        {
                            violations.Add($"Room {room.Coord}: solid furniture '{name}' collider bottom is not grounded (min.y={col.bounds.min.y:0.000}, floor={floorY:0.000}).");
                        }

                        roomFurnitureColliders.Add(col);
                    }
                    // Audit anchored generic Prop_* objects parented under the room.
                    else if (name.StartsWith("Prop_") && t.parent == room.transform)
                    {
                        auditedGenericPropCount++;
                        Collider[] propCols = t.GetComponentsInChildren<Collider>(false);
                        bool hasSolid = false;
                        for (int c = 0; c < propCols.Length; c++)
                        {
                            if (propCols[c] != null && propCols[c].enabled && !propCols[c].isTrigger)
                            {
                                hasSolid = true;
                                roomFurnitureColliders.Add(propCols[c]);
                                float bottomDelta = propCols[c].bounds.min.y - floorY;
                                if (bottomDelta < -0.15f || bottomDelta > 0.20f)
                                {
                                    violations.Add($"Room {room.Coord}: generic prop '{name}' collider bottom is not grounded (min.y={propCols[c].bounds.min.y:0.000}).");
                                }
                            }
                        }

                        if (!hasSolid)
                        {
                            violations.Add($"Room {room.Coord}: generic prop '{name}' has no enabled non-trigger Collider.");
                        }
                    }
                }

                // (c) Verify NO structural pillar/bulkhead collider intersects any solid furniture/prop collider.
                for (int f = 0; f < roomFurnitureColliders.Count; f++)
                {
                    Collider furn = roomFurnitureColliders[f];
                    Bounds fb = ShrinkBounds(furn.bounds, 0.05f);
                    for (int p = 0; p < roomPillarColliders.Count; p++)
                    {
                        Collider pillar = roomPillarColliders[p];
                        if (pillar == furn || pillar.transform.IsChildOf(furn.transform) || furn.transform.IsChildOf(pillar.transform))
                        {
                            continue;
                        }

                        Bounds pb = ShrinkBounds(pillar.bounds, 0.05f);
                        if (fb.Intersects(pb))
                        {
                            // Confirm true oriented overlap via Physics.ComputePenetration (avoids AABB false positives on rotated props).
                            if (Physics.ComputePenetration(
                                furn, furn.transform.position, furn.transform.rotation,
                                pillar, pillar.transform.position, pillar.transform.rotation,
                                out _, out float dist) && dist > 0.04f)
                            {
                                violations.Add(
                                    $"Room {room.Coord}: pillar/structure '{pillar.gameObject.name}' clips through solid prop '{furn.gameObject.name}' (penetration {dist:0.000}m).");
                            }
                        }
                    }
                }
            }

            Assert.Greater(auditedFurnitureCount + auditedGenericPropCount, 0, "Expected to audit at least one solid prop on floor 1.");
            Assert.IsEmpty(violations, "Prop grounding / collider / pillar-clearance violations:\n - " + string.Join("\n - ", violations));
        }

        private static bool MatchesPrefix(string name, string[] prefixes)
        {
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (name.StartsWith(prefixes[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static Bounds ShrinkBounds(Bounds b, float margin)
        {
            Vector3 size = b.size - Vector3.one * (margin * 2f);
            size.x = Mathf.Max(0.01f, size.x);
            size.y = Mathf.Max(0.01f, size.y);
            size.z = Mathf.Max(0.01f, size.z);
            return new Bounds(b.center, size);
        }
    }
}
