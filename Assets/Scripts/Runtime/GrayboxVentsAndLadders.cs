using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Builds Plan E vertical ladders and overhead vent ducts as children of a <see cref="Room"/>
    /// so they follow B-029 moving-room reconfiguration intact.
    /// </summary>
    public static class GrayboxVentsAndLadders
    {
        private static Material ladderSteelMat;
        private static Material ductMetalMat;
        private static Material grateMat;

        public static GameObject SpawnRoomVentAndLadder(Room room, int rotationStep = 0)
        {
            if (room == null)
            {
                return null;
            }

            EnsureMaterials();

            var root = new GameObject("VentAndLadderSystem");
            root.transform.SetParent(room.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.Euler(0f, rotationStep * 60f, 0f);

            // Place vertical ladder beside outer wall vertex 0 (offset from doorway axes)
            var ladderSpec = new LadderSpec(localX: -2.50f, localZ: -3.20f, facingYaw: 0f, bottomY: 0f, topY: LadderSpec.DefaultTopY);
            BuildLadder(root.transform, room, ladderSpec);

            // Overhead vent duct running from top of ladder across room (y = 2.85m .. 3.85m) to drop grate
            var ventSpec = new VentSegmentSpec(
                localStartX: -2.50f, localStartZ: -3.20f,
                localEndX: 2.20f, localEndZ: 2.20f,
                bottomY: VentCrawlRules.OverheadBottomY,
                width: VentCrawlRules.DuctWidth,
                height: VentCrawlRules.DuctHeight,
                hasDropGrate: true);
            BuildVentDuct(root.transform, room, ventSpec);

            return root;
        }

        private static void BuildLadder(Transform parent, Room room, LadderSpec spec)
        {
            var ladderRoot = new GameObject("Ladder_Vertical");
            ladderRoot.transform.SetParent(parent, false);
            ladderRoot.transform.localPosition = new Vector3(spec.LocalX, spec.BottomY, spec.LocalZ);
            ladderRoot.transform.localRotation = Quaternion.Euler(0f, spec.FacingYaw, 0f);

            float height = spec.TopY - spec.BottomY;
            float halfW = spec.Width * 0.5f;

            // Left and right vertical rails (visual only, no blocking collider to preserve doorway clearance)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = side < 0 ? "LadderRail_L" : "LadderRail_R";
                Object.DestroyImmediate(rail.GetComponent<Collider>());
                rail.transform.SetParent(ladderRoot.transform, false);
                rail.transform.localPosition = new Vector3(side * halfW, height * 0.5f, 0f);
                rail.transform.localScale = new Vector3(0.05f, height, 0.05f);
                Renderer r = rail.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = ladderSteelMat;
            }

            // Rungs every 0.30 m
            for (float y = 0.30f; y < height; y += 0.30f)
            {
                GameObject rung = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rung.name = $"LadderRung_{y:F2}";
                Object.DestroyImmediate(rung.GetComponent<Collider>());
                rung.transform.SetParent(ladderRoot.transform, false);
                rung.transform.localPosition = new Vector3(0f, y, 0f);
                rung.transform.localScale = new Vector3(spec.Width, 0.035f, 0.035f);
                Renderer r = rung.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = ladderSteelMat;
            }

            LadderVolume vol = ladderRoot.AddComponent<LadderVolume>();
            vol.Configure(room, spec);
        }

        private static void BuildVentDuct(Transform parent, Room room, VentSegmentSpec spec)
        {
            Vector3 start = new Vector3(spec.LocalStartX, spec.BottomY + spec.Height * 0.5f, spec.LocalStartZ);
            Vector3 end = new Vector3(spec.LocalEndX, spec.BottomY + spec.Height * 0.5f, spec.LocalEndZ);
            Vector3 delta = end - start;
            float length = Mathf.Max(0.5f, delta.magnitude);

            var ventRoot = new GameObject("OverheadVentDuct");
            ventRoot.transform.SetParent(parent, false);
            ventRoot.transform.localPosition = (start + end) * 0.5f;
            ventRoot.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);

            // Duct shell (top + two sides; no solid floor blocking below 2.85 m)
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shell.name = "VentDuctShell";
            Object.DestroyImmediate(shell.GetComponent<Collider>());
            shell.transform.SetParent(ventRoot.transform, false);
            shell.transform.localScale = new Vector3(spec.Width, spec.Height, length);
            Renderer sr = shell.GetComponent<Renderer>();
            if (sr != null) sr.sharedMaterial = ductMetalMat;

            // Hinged see-through drop grate at the exit end
            GameObject grate = null;
            if (spec.HasDropGrate)
            {
                grate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                grate.name = "VentDropGrate";
                grate.layer = GrayboxLayers.SeeThroughBarrier;
                grate.transform.SetParent(parent, false);
                grate.transform.localPosition = new Vector3(spec.LocalEndX, spec.BottomY, spec.LocalEndZ);
                grate.transform.localScale = new Vector3(spec.Width, 0.04f, spec.Width);
                Renderer gr = grate.GetComponent<Renderer>();
                if (gr != null) gr.sharedMaterial = grateMat;
            }

            VentDuctVolume vol = ventRoot.AddComponent<VentDuctVolume>();
            vol.Configure(room, spec, grate);
        }

        private static void EnsureMaterials()
        {
            if (ladderSteelMat != null)
            {
                return;
            }

            Shader standard = Shader.Find("Standard");
            ladderSteelMat = new Material(standard) { name = "LadderSteel", color = new Color(0.52f, 0.50f, 0.36f, 1f) };
            ladderSteelMat.SetFloat("_Metallic", 0.55f);

            ductMetalMat = new Material(standard) { name = "VentDuctMetal", color = new Color(0.42f, 0.45f, 0.48f, 1f) };
            ductMetalMat.SetFloat("_Metallic", 0.65f);

            grateMat = new Material(standard) { name = "VentDropGrate", color = new Color(0.55f, 0.62f, 0.65f, 0.45f) };
            grateMat.SetFloat("_Mode", 3f);
            grateMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            grateMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            grateMat.SetInt("_ZWrite", 0);
            grateMat.EnableKeyword("_ALPHABLEND_ON");
            grateMat.renderQueue = 3000;
        }
    }
}
