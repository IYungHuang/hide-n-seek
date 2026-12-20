using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Builds graybox props (crates, pillars, low passages, gas cylinders) as colliders and registers their blocks with the room.</summary>
    public static class GrayboxProps
    {
        private const float MapWallHeight = 0.4f;

        /// <summary>
        /// Builds one prop standing on the floor at <paramref name="position"/> and registers its blocks with the room
        /// nearest to it. The blocks are named <c>Prop_&lt;Kind&gt;</c> and are as solid as walls.
        /// </summary>
        public static GameObject Spawn(PropKind kind, Vector3 position, bool alongX, RoomMap map, Material material)
            => Spawn(kind, position, alongX, map, material, null, null);

        public static GameObject Spawn(PropKind kind, Vector3 position, bool alongX, RoomMap map, Material material,
            GameObject gasCylinderModel)
            => Spawn(kind, position, alongX, map, material, gasCylinderModel, null);

        public static GameObject Spawn(PropKind kind, Vector3 position, bool alongX, RoomMap map, Material material,
            GameObject gasCylinderModel, GameObject roboticArmModel)
            => Spawn(kind, position, alongX, 0f, map, material, gasCylinderModel, roboticArmModel);

        /// <summary>
        /// As above, turned <paramref name="yaw"/> degrees about the vertical. A movable prop (<see cref="PhysicalPropSpec.Movable"/>)
        /// gets a rigidbody and registers its blocks from its colliders; an anchored one keeps the fixed blocks.
        /// </summary>
        public static GameObject Spawn(PropKind kind, Vector3 position, bool alongX, float yaw, RoomMap map, Material material,
            GameObject gasCylinderModel, GameObject roboticArmModel)
        {
            GameObject root = new GameObject("Prop_" + kind);
            root.layer = GrayboxLayers.TallWall;
            PhysicalPropSpec spec = PropCatalog.For(kind);
            Room nearestRoom = map != null ? map.Nearest(position) : null;
            RoomId room = nearestRoom != null ? RoomMap.ToId(nearestRoom) : default;

            // Avoid clipping through existing InteriorShell, Interior_* pillars/partitions, HeroSetpiece furniture,
            // or CoolingTowers while leaving isolated unit/PlayMode prop arenas untouched.
            if (nearestRoom != null)
            {
                Physics.SyncTransforms();
                if (!TryFindClearPosition(kind, ref position, alongX, yaw, nearestRoom))
                {
                    root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                    root.SetActive(false);
                    return root;
                }
            }

            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (kind == PropKind.LowPassage && map != null)
            {
                map.AddPassage(new PassageInfo(position.x, position.z, alongX), root.transform);
            }

            GameObject modelPrefab = null;
            bool applyCatalogPbr = false;
            Vector3 modelScale = Vector3.one;
            if (kind == PropKind.GasCylinder)
            {
                modelPrefab = gasCylinderModel;
            }
            else if (kind == PropKind.RoboticArm)
            {
                modelPrefab = roboticArmModel;
            }
            else if (kind == PropKind.SmallCrate)
            {
                modelPrefab = TerrainArtCatalog.LoadModel("RustedToolbox");
                applyCatalogPbr = modelPrefab != null;
                modelScale = new Vector3(1.15f, 1.15f, 1.15f);
            }
            else if (kind == PropKind.Crate)
            {
                modelPrefab = TerrainArtCatalog.LoadModel("SteelCabinet");
                applyCatalogPbr = modelPrefab != null;
                modelScale = new Vector3(1.15f, 0.72f, 1.45f);
            }

            if (modelPrefab != null)
            {
                GameObject instance = Object.Instantiate(modelPrefab, root.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = modelPrefab.transform.localRotation;
                instance.transform.localScale = Vector3.Scale(instance.transform.localScale, modelScale);
                if (applyCatalogPbr)
                {
                    TerrainArtCatalog.ApplyPropMaterials(instance);
                }
                foreach (Collider c in instance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(c);
                }
                foreach (Transform part in instance.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = GrayboxLayers.TallWall;
                }

                // Ground the FBX visual's exact Renderer bounds bottom flush onto position.y (zero floating/sinking).
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds combined = renderers[0].bounds;
                    for (int r = 1; r < renderers.Length; r++)
                    {
                        combined.Encapsulate(renderers[r].bounds);
                    }

                    float dy = position.y - combined.min.y;
                    if (Mathf.Abs(dy) > 0.001f && Mathf.Abs(dy) < 5f)
                    {
                        instance.transform.position += Vector3.up * dy;
                    }
                }
            }

            foreach (PropBox box in PropShapes.Boxes(kind, position.x, position.z, alongX))
            {
                float height = box.Top - box.Bottom;
                if (modelPrefab == null)
                {
                    // A single cylinder is a real round shaft (the primitive brings a capsule collider that rolls once it lies down).
                    GameObject block = GameObject.CreatePrimitive(kind == PropKind.SingleCylinder ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                    block.name = "Prop_" + kind;
                    block.layer = GrayboxLayers.TallWall;
                    block.transform.SetParent(root.transform, true);
                    block.transform.SetPositionAndRotation(
                        position + root.transform.rotation * new Vector3(box.CenterX - position.x, box.Bottom + height * 0.5f, box.CenterZ - position.z),
                        root.transform.rotation);
                    block.transform.localScale = kind == PropKind.SingleCylinder
                        ? new Vector3(box.HalfX * 2f, height * 0.5f, box.HalfZ * 2f)
                        : new Vector3(box.HalfX * 2f, height, box.HalfZ * 2f);
                    Collider primCol = block.GetComponent<Collider>();
                    if (primCol != null)
                    {
                        primCol.isTrigger = false;
                        primCol.enabled = true;
                    }
                    SetMaterial(block, Tinted(kind, material));
                }
                else
                {
                    BoxCollider collider = root.AddComponent<BoxCollider>();
                    collider.isTrigger = false;
                    collider.enabled = true;
                    collider.center = new Vector3(box.CenterX - position.x, box.Bottom + height * 0.5f, box.CenterZ - position.z);
                    collider.size = new Vector3(box.HalfX * 2f, height, box.HalfZ * 2f);
                }

                if (spec.Anchored && map != null)
                {
                    // Its block follows the prop when the room it stands in moves (RoomMap.RebuildAfterMove).
                    Collider own = modelPrefab == null ? root.transform.GetChild(root.transform.childCount - 1).GetComponent<Collider>() : root.GetComponents<BoxCollider>()[root.GetComponents<BoxCollider>().Length - 1];
                    map.AddFixedProp(room, box, own, false);
                }

                if (box.Bottom <= 0f)
                {
                    // The map camera does not draw tall walls; a knee-high copy shows the footprint from above.
                    GameObject low = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    low.name = "MapProp";
                    // Immediately: a rigidbody added below would otherwise count this collider in its inertia.
                    Object.DestroyImmediate(low.GetComponent<Collider>());
                    low.layer = GrayboxLayers.MapWall;
                    low.transform.SetParent(root.transform, true);
                    low.transform.SetPositionAndRotation(
                        position + root.transform.rotation * new Vector3(box.CenterX - position.x, MapWallHeight * 0.5f, box.CenterZ - position.z),
                        root.transform.rotation);
                    low.transform.localScale = new Vector3(box.HalfX * 2f, MapWallHeight, box.HalfZ * 2f);
                    SetMaterial(low, material);
                }
            }

            Physics.SyncTransforms();
            if (spec.Anchored)
            {
                AnchoredProp.Attach(root, spec);
            }
            else
            {
                PhysicalProp.Attach(root, spec, map);
            }

            return root;
        }

        /// <summary>The largest axis-aligned block inside a cooling tower's footprint when it stands turned <paramref name="yaw"/> degrees.</summary>
        public static PropBox InscribedTowerBox(Vector3 position, float yaw)
        {
            float turn = Mathf.Abs(Mathf.Repeat(yaw, 90f));
            float fit = Mathf.Cos(turn * Mathf.Deg2Rad) + Mathf.Sin(turn * Mathf.Deg2Rad);
            float half = Mathf.Min(PropShapes.CoolingTowerHalfX, PropShapes.CoolingTowerHalfZ) / fit;
            return new PropBox(position.x, position.z, half, half, 0f, PropShapes.CoolingTowerHeight);
        }

        /// <summary>Loose pieces get their own colour so they read as something to grab: grey-green shaft, brown crate.</summary>
        private static Material Tinted(PropKind kind, Material material)
        {
            if (material == null || (kind != PropKind.SingleCylinder && kind != PropKind.SmallCrate))
            {
                return material;
            }

            Material copy = new Material(material) { name = material.name + "_" + kind };
            copy.color = kind == PropKind.SingleCylinder ? new Color(0.45f, 0.55f, 0.48f) : new Color(0.5f, 0.36f, 0.2f);
            return copy;
        }

        private static void SetMaterial(GameObject block, Material material)
        {
            if (material != null)
            {
                block.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        private static bool TryFindClearPosition(PropKind kind, ref Vector3 position, bool alongX, float yaw, Room room)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            if (!OverlapsStructureOrSetpiece(kind, position, alongX, rot))
            {
                return true;
            }

            float roomRadius = room.Size > 0.5f ? room.Size : HexGeometry.Radius;
            Vector3 center = room.Center;

            // 1. Try nudging inward toward room center
            Vector3 inward = center - position;
            inward.y = 0f;
            if (inward.sqrMagnitude > 0.04f)
            {
                Vector3 dir = inward.normalized;
                float[] steps = { 0.45f, 0.85f };
                for (int s = 0; s < steps.Length; s++)
                {
                    Vector3 candidate = position + dir * steps[s];
                    if (IsValidRoomSpot(kind, candidate, alongX, rot, center, roomRadius))
                    {
                        position = candidate;
                        return true;
                    }
                }
            }

            // 2. Try other hex corners in the same room (respecting LowPassage corner orientation)
            float radius = kind == PropKind.LowPassage ? PropPlanner.PassageSpotRadius : PropPlanner.DefaultSpotRadius;
            for (int corner = 0; corner < 6; corner++)
            {
                if (kind == PropKind.LowPassage && corner != 1 && corner != 4)
                {
                    continue;
                }

                float rad = Mathf.Deg2Rad * (30f + 60f * corner);
                Vector3 candidate = new Vector3(
                    center.x + Mathf.Cos(rad) * radius,
                    position.y,
                    center.z + Mathf.Sin(rad) * radius);
                if (IsValidRoomSpot(kind, candidate, alongX, rot, center, roomRadius))
                {
                    position = candidate;
                    return true;
                }
            }

            return false;
        }

        private static bool IsValidRoomSpot(PropKind kind, Vector3 candidate, bool alongX, Quaternion rot, Vector3 roomCenter, float roomRadius)
        {
            var boxes = PropShapes.Boxes(kind, candidate.x - roomCenter.x, candidate.z - roomCenter.z, alongX);
            for (int i = 0; i < boxes.Count; i++)
            {
                if (!InteriorPlacementValidator.ValidatePropAgainstDoorways(boxes[i], roomRadius, 0.05f).IsValid)
                {
                    return false;
                }
            }

            return !OverlapsStructureOrSetpiece(kind, candidate, alongX, rot);
        }

        private static bool OverlapsStructureOrSetpiece(PropKind kind, Vector3 position, bool alongX, Quaternion rot)
        {
            int mask = (1 << GrayboxLayers.TallWall) | (1 << GrayboxLayers.SeeThroughBarrier);
            var boxes = PropShapes.Boxes(kind, position.x, position.z, alongX);
            for (int i = 0; i < boxes.Count; i++)
            {
                PropBox box = boxes[i];
                float height = box.Top - box.Bottom;
                Vector3 localCenter = new Vector3(box.CenterX - position.x, box.Bottom + height * 0.5f, box.CenterZ - position.z);
                Vector3 worldCenter = position + rot * localCenter;
                Vector3 halfExtents = new Vector3(
                    Mathf.Max(0.05f, box.HalfX - 0.02f),
                    Mathf.Max(0.05f, height * 0.5f - 0.04f),
                    Mathf.Max(0.05f, box.HalfZ - 0.02f));

                Collider[] hits = Physics.OverlapBox(worldCenter, halfExtents, rot, mask, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h] != null && IsStructureOrSetpiece(hits[h].transform))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsStructureOrSetpiece(Transform t)
        {
            while (t != null)
            {
                string n = t.name;
                if (n == "InteriorShell"
                    || n == "HeroSetpiece"
                    || n.StartsWith("Interior_")
                    || n.StartsWith("CoolingTower")
                    || n.StartsWith("DeHexCornerEnclosures"))
                {
                    return true;
                }

                t = t.parent;
            }

            return false;
        }
    }
}
