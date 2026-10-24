using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Builds graybox props (crates, pillars, low passages) as plain colliders and registers their blocks with the room.</summary>
    public static class GrayboxProps
    {
        private const float MapWallHeight = 0.4f;

        /// <summary>
        /// Builds one prop standing on the floor at <paramref name="position"/> and registers its blocks with the room
        /// nearest to it. The blocks are named <c>Prop_&lt;Kind&gt;</c> and are as solid as walls.
        /// </summary>
        public static GameObject Spawn(PropKind kind, Vector3 position, bool alongX, RoomMap map, Material material)
        {
            GameObject root = new GameObject("Prop_" + kind);
            root.transform.position = position;
            RoomId room = RoomMap.ToId(map.Nearest(position));
            if (kind == PropKind.LowPassage)
            {
                map.AddPassage(new PassageInfo(position.x, position.z, alongX));
            }

            foreach (PropBox box in PropShapes.Boxes(kind, position.x, position.z, alongX))
            {
                float height = box.Top - box.Bottom;
                GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Prop_" + kind;
                block.layer = GrayboxLayers.TallWall;
                block.transform.SetParent(root.transform, true);
                block.transform.position = new Vector3(box.CenterX, position.y + box.Bottom + height * 0.5f, box.CenterZ);
                block.transform.localScale = new Vector3(box.HalfX * 2f, height, box.HalfZ * 2f);
                SetMaterial(block, material);
                map.AddProp(room, box);

                if (box.Bottom <= 0f)
                {
                    // The map camera does not draw tall walls; a knee-high copy shows the footprint from above.
                    GameObject low = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    low.name = "MapProp";
                    Object.Destroy(low.GetComponent<Collider>());
                    low.layer = GrayboxLayers.MapWall;
                    low.transform.SetParent(root.transform, true);
                    low.transform.position = new Vector3(box.CenterX, position.y + MapWallHeight * 0.5f, box.CenterZ);
                    low.transform.localScale = new Vector3(box.HalfX * 2f, MapWallHeight, box.HalfZ * 2f);
                    SetMaterial(low, material);
                }
            }

            Physics.SyncTransforms();
            return root;
        }

        private static void SetMaterial(GameObject block, Material material)
        {
            if (material != null)
            {
                block.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
    }
}
