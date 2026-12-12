using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A camera looking down at the whole maze at a fixed 45 degree tilt, turned by yaw and moved in and out by zoom.
    /// It draws low walls instead of tall ones, without fog and with extra light, so every room is readable.
    /// </summary>
    public class MapView : MonoBehaviour
    {
        public const float Tilt = 45f;
        private const float FieldOfView = 40f;
        private const float MinZoom = 0.25f;
        private const float MaxZoom = 1.6f;

        private static readonly Color MapAmbient = new Color(0.75f, 0.77f, 0.85f);

        public Camera Camera { get; private set; }
        public float TiltDegrees => Tilt;
        public float Yaw { get; private set; }
        public float Distance { get; private set; }

        private Vector3 center;
        private float framedDistance;
        private bool savedFog;
        private Color savedAmbient;

        public static MapView Create(string name, Rect viewport, Bounds maze, bool showOnis)
        {
            GameObject cameraObject = new GameObject(name);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 600f;
            camera.depth = 10;
            camera.rect = viewport;
            int hidden = (1 << GrayboxLayers.TallWall) | (1 << GrayboxLayers.SeeThroughBarrier) | (1 << GrayboxLayers.Leaf) |
                         (showOnis ? 0 : 1 << GrayboxLayers.Oni) |
                         (1 << GrayboxLayers.Ceiling) |
                         (1 << GrayboxLayers.MapExit) |
                         (1 << GrayboxLayers.MapPickup) |
                         (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)) |
                         (1 << GrayboxLayers.SelfBody) | (1 << (GrayboxLayers.SelfBody + 1)) |
                         (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1));
            camera.cullingMask = ~hidden;
            camera.enabled = false;

            MapView view = cameraObject.AddComponent<MapView>();
            view.Camera = camera;
            view.Frame(maze);
            return view;
        }

        /// <summary>
        /// Updates map camera layer culling dynamically based on player's active reconnaissance intel capabilities.
        /// </summary>
        public void ApplyIntel(Core.MapIntel intel)
        {
            if (Camera == null)
            {
                return;
            }

            int culling = Camera.cullingMask;

            if (intel != null && intel.RevealExit)
            {
                culling |= (1 << GrayboxLayers.MapExit);
            }
            else
            {
                culling &= ~(1 << GrayboxLayers.MapExit);
            }

            if (intel != null && intel.RevealPickups)
            {
                culling |= (1 << GrayboxLayers.MapPickup);
            }
            else
            {
                culling &= ~(1 << GrayboxLayers.MapPickup);
            }

            if (intel != null && intel.RevealOnis)
            {
                culling |= (1 << GrayboxLayers.Oni);
            }
            else
            {
                culling &= ~(1 << GrayboxLayers.Oni);
            }

            Camera.cullingMask = culling;
        }

        /// <summary>Centres the maze and backs off until its bounding sphere fits the camera's narrower field of view.</summary>
        public void Frame(Bounds maze)
        {
            center = maze.center;
            float radius = maze.extents.magnitude;
            float aspect = Mathf.Max(0.5f, Camera.aspect);
            float vertical = FieldOfView * 0.5f * Mathf.Deg2Rad;
            float horizontal = Mathf.Atan(Mathf.Tan(vertical) * aspect);
            framedDistance = radius / Mathf.Sin(Mathf.Min(vertical, horizontal)) * 1.05f;
            Distance = framedDistance;
            Yaw = 0f;
            Apply();
        }

        public void Rotate(float degrees)
        {
            Yaw = Mathf.Repeat(Yaw + degrees, 360f);
            Apply();
        }

        /// <summary>Positive moves closer, negative moves away; the step is a fraction of the current distance.</summary>
        public void Zoom(float fraction)
        {
            Distance = Mathf.Clamp(Distance * (1f - fraction), framedDistance * MinZoom, framedDistance * MaxZoom);
            Apply();
        }

        private void Apply()
        {
            Quaternion rotation = Quaternion.Euler(Tilt, Yaw, 0f);
            transform.rotation = rotation;
            transform.position = center - rotation * Vector3.forward * Distance;
        }

        private void OnPreRender()
        {
            savedFog = RenderSettings.fog;
            savedAmbient = RenderSettings.ambientLight;
            RenderSettings.fog = false;
            RenderSettings.ambientLight = MapAmbient;
        }

        private void OnPostRender()
        {
            RenderSettings.fog = savedFog;
            RenderSettings.ambientLight = savedAmbient;
        }
    }
}
