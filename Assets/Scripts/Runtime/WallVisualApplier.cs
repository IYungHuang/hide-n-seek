using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HideNSeek
{
    public static class WallVisualApplier
    {
        public const float DecalSurfaceOffset = 0.005f; // 5 毫米防閃爍偏移
        public const float DecalEyeHeight = 1.65f;      // 貼片距離地面高度 (符合第一人稱平視高度)
        public static readonly Vector3 DecalScale = new Vector3(1.1f, 1.1f, 1.0f);

        /// <summary>Depth of the sign's steel plate (it stands in the 5 mm gap and 3 mm into the wall behind, which hides that).</summary>
        public const float SignPlateThickness = 0.007f;

        private static Material signPlateMaterial;

        private static Material SignPlateMaterial()
        {
            if (signPlateMaterial == null)
            {
                signPlateMaterial = new Material(Shader.Find("Standard")) { name = "SignPlate", color = new Color(0.22f, 0.23f, 0.24f) };
                signPlateMaterial.SetFloat("_Metallic", 0.7f);
                signPlateMaterial.SetFloat("_Glossiness", 0.45f);
            }

            return signPlateMaterial;
        }

        public static void ApplyWallMaterialAndDecal(
            GameObject wallObject,
            bool isPerimeter,
            int roomRow,
            int roomCol,
            Vector3 inwardNormal,
            bool spawnDecal = true,
            Material[] wallMaterials = null,
            Material[] sectorDecalMaterials = null)
        {
            if (wallObject == null) return;

            // 1. 套用牆面基礎材質
            var renderer = wallObject.GetComponentInChildren<Renderer>();
            if (renderer != null)
            {
                Material wallMat = ResolveWallMaterial(isPerimeter, roomRow, roomCol, wallMaterials);
                if (wallMat != null)
                {
                    renderer.sharedMaterial = wallMat;
                }

                // 自適應公尺 UV Tiling (Metric UV Tiling)：
                // 根據牆段實際長度與高度動態計算平鋪比例，確保 7.5m 長牆與 1.95m / 2.85m 短門牆具有完全一致的紋理像素密度 (每 2.0 公尺重複一次)，
                // 徹底消除水平拉伸變形或過度壓縮。
                float wallLength = Mathf.Max(wallObject.transform.localScale.x, wallObject.transform.localScale.z);
                if (wallLength > 0.01f)
                {
                    float wallHeight = wallObject.transform.localScale.y > 0.1f ? wallObject.transform.localScale.y : 4.0f;
                    float tileX = Mathf.Max(0.5f, wallLength / 2.0f);
                    float tileY = Mathf.Max(1.0f, wallHeight / 2.0f);

                    MaterialPropertyBlock block = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(block);
                    block.SetVector("_MainTex_ST", new Vector4(tileX, tileY, 0f, 0f));
                    block.SetVector("_BumpMap_ST", new Vector4(tileX, tileY, 0f, 0f));
                    renderer.SetPropertyBlock(block);
                }
            }

            if (!spawnDecal) return;

            // 2. 載入對應房間座標 (roomRow, roomCol) 的貼片材質
            SpawnRoomDecalOnWall(wallObject, roomRow, roomCol, inwardNormal, sectorDecalMaterials);
        }

        public static GameObject SpawnRoomDecalOnWall(
            GameObject wallObject,
            int roomRow,
            int roomCol,
            Vector3 inwardNormal,
            Material[] sectorDecalMaterials = null)
        {
            if (wallObject == null) return null;

            int clampedR = ((roomRow % 4) + 4) % 4;
            int clampedC = ((roomCol % 4) + 4) % 4;
            Material decalMat = ResolveDecalMaterial(clampedR, clampedC, sectorDecalMaterials);
            if (decalMat == null) return null;

            // 3. 建立無碰撞體的 5mm 偏移 Quad 貼片
            GameObject decalQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decalQuad.name = $"Decal_Sector_{clampedR}_{clampedC}";

            Collider col = decalQuad.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }

            Vector3 wallPos = wallObject.transform.position;
            Vector3 normalizedInward = inwardNormal.normalized;

            float halfThickness = GetWallHalfThickness(wallObject);
            Vector3 decalPos = new Vector3(wallPos.x, DecalEyeHeight, wallPos.z)
                               + normalizedInward * (halfThickness + DecalSurfaceOffset);

            decalQuad.transform.position = decalPos;
            decalQuad.transform.rotation = Quaternion.LookRotation(-normalizedInward, Vector3.up);
            decalQuad.transform.localScale = DecalScale;
            decalQuad.transform.SetParent(wallObject.transform, worldPositionStays: true);

            var quadRenderer = decalQuad.GetComponent<Renderer>();
            quadRenderer.sharedMaterial = decalMat;
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The sign is a steel plate, not paint (the user's point, 2026-11-08): a body SignPlateThickness deep behind the printed face, toward
            // the wall, with edges that catch the light and a shadow on the wall when it hangs askew from a cracked wall (CrackedWall).
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Decal_Plate";
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.SetParent(decalQuad.transform, false);
            // The quad looks at the room along its -z; +z goes into the wall. The face is 1 mm in front of the plate's front.
            plate.transform.localPosition = new Vector3(0f, 0f, SignPlateThickness * 0.5f + 0.001f);
            plate.transform.localScale = new Vector3(1f, 1f, SignPlateThickness);
            Renderer plateRenderer = plate.GetComponent<Renderer>();
            plateRenderer.sharedMaterial = SignPlateMaterial();
            plateRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            return decalQuad;
        }

        public static string SelectWallMaterialName(bool isPerimeter, int r, int c)
        {
            int posR = Mathf.Abs(r);
            int posC = Mathf.Abs(c);
            if (isPerimeter)
            {
                return ((posR + posC) % 2 == 0) ? "Mat_Wall_IronArmor_A" : "Mat_Wall_IronArmor_B";
            }
            if ((posR * 4 + posC) % 5 == 0)
            {
                return "Mat_Wall_Perforated";
            }
            return ((posR + posC) % 2 == 0) ? "Mat_Wall_Concrete_A" : "Mat_Wall_Concrete_B";
        }

        public static int SelectWallMaterialIndex(bool isPerimeter, int r, int c)
        {
            int posR = Mathf.Abs(r);
            int posC = Mathf.Abs(c);
            if (isPerimeter)
            {
                return ((posR + posC) % 2 == 0) ? 2 : 3; // 2: IronArmor_A, 3: IronArmor_B
            }
            if ((posR * 4 + posC) % 5 == 0)
            {
                return 4; // 4: Perforated
            }
            return ((posR + posC) % 2 == 0) ? 0 : 1; // 0: Concrete_A, 1: Concrete_B
        }

        public static Material ResolveWallMaterial(bool isPerimeter, int r, int c, Material[] wallMaterials)
        {
            int idx = SelectWallMaterialIndex(isPerimeter, r, c);
            if (wallMaterials != null && idx >= 0 && idx < wallMaterials.Length && wallMaterials[idx] != null)
            {
                return wallMaterials[idx];
            }

#if UNITY_EDITOR
            string matName = SelectWallMaterialName(isPerimeter, r, c);
            return AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/Walls/{matName}.mat");
#else
            return null;
#endif
        }

        private static Material ResolveDecalMaterial(int clampedR, int clampedC, Material[] sectorDecalMaterials)
        {
            int idx = clampedR * 4 + clampedC;
            if (sectorDecalMaterials != null && idx >= 0 && idx < sectorDecalMaterials.Length && sectorDecalMaterials[idx] != null)
            {
                return sectorDecalMaterials[idx];
            }

#if UNITY_EDITOR
            string decalMatPath = $"Assets/Materials/Decals/Mat_Decal_Sector_{clampedR}_{clampedC}.mat";
            return AssetDatabase.LoadAssetAtPath<Material>(decalMatPath);
#else
            return null;
#endif
        }

        private static float GetWallHalfThickness(GameObject wallObj)
        {
            var box = wallObj.GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 worldSize = Vector3.Scale(box.size, wallObj.transform.lossyScale);
                float minAxis = Mathf.Min(worldSize.x, worldSize.z);
                return minAxis * 0.5f;
            }
            return 0.15f;
        }
    }
}
