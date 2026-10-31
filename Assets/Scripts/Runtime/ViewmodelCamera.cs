using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The near camera one player's hands and throw arc are drawn with: it clears only depth, so they paint over the world and
    /// never poke through a wall the player stands against. It draws that player's viewmodel layer and nothing else, and no
    /// other camera draws that layer, so with two players each sees only their own hands.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class ViewmodelCamera : MonoBehaviour
    {
        private Camera main;
        private Camera near;
        private Camera hands;

        /// <summary>Vertical FOV the hands are drawn with (degrees): the approved arm drafts' 60.</summary>
        public const float HandFov = 60f;

        /// <summary>How far behind the player's camera the hands camera sits (metres): none, the approved arm drafts were rendered from the eye itself (vertical FOV 60).</summary>
        public const float HandCameraBack = 0f;

        public Camera Camera => near;

        /// <summary>
        /// Extra pull-back of the hands camera (metres) on top of <see cref="HandCameraBack"/>, set by <see cref="PlayerBodyView"/>
        /// while sprinting: the fists swing to the chin, just under a 60-degree view from the eye; drawn from a little further
        /// back they show at the bottom edge. Only the owner's hands layer is drawn this way; everyone else sees the body as it is.
        /// </summary>
        public float HandsBack;

        /// <summary>Extra drop of the hands camera (metres) while sprinting, with <see cref="HandsBack"/>: the fists swing to the chin, below a 60-degree view.</summary>
        public float HandsDown;

        /// <summary>Draws this player's forearms and held item (layer <see cref="GrayboxLayers.SelfHands"/> + index).</summary>
        public Camera HandsCamera => hands;

        public static int HandsLayerFor(int playerIndex) => GrayboxLayers.SelfHands + playerIndex;

        public static int LayerFor(int playerIndex) => GrayboxLayers.FirstViewmodel + playerIndex;

        public static ViewmodelCamera Create(Camera mainCamera, int playerIndex)
        {
            GameObject obj = new GameObject("ViewmodelCamera");
            obj.transform.SetParent(mainCamera.transform, false);
            Camera near = obj.AddComponent<Camera>();
            near.clearFlags = CameraClearFlags.Depth;
            near.nearClipPlane = 0.01f;
            near.farClipPlane = mainCamera.farClipPlane;
            near.depth = mainCamera.depth + 1f;
            near.cullingMask = 1 << LayerFor(playerIndex);
            near.rect = new Rect(0f, 0f, 1f, 1f); // it paints into the main camera's own frame, which is already that player's half
            near.fieldOfView = mainCamera.fieldOfView;
            near.allowHDR = mainCamera.allowHDR;
            near.allowMSAA = mainCamera.allowMSAA;
            near.enabled = false;
            GameObject handsObject = new GameObject("HandsCamera");
            handsObject.transform.SetParent(mainCamera.transform, false);
            handsObject.transform.localPosition = new Vector3(0f, 0f, -HandCameraBack);
            Camera handsCamera = handsObject.AddComponent<Camera>();
            handsCamera.clearFlags = CameraClearFlags.Depth; // depth cleared, so hands and items never clip a wall
            handsCamera.nearClipPlane = 0.01f;
            handsCamera.farClipPlane = 5f;
            handsCamera.depth = mainCamera.depth + 2f;
            handsCamera.cullingMask = 1 << HandsLayerFor(playerIndex);
            handsCamera.rect = new Rect(0f, 0f, 1f, 1f);
            handsCamera.fieldOfView = HandFov;
            handsCamera.aspect = mainCamera.aspect;
            handsCamera.allowHDR = mainCamera.allowHDR;
            handsCamera.allowMSAA = mainCamera.allowMSAA;
            handsCamera.enabled = false;

            RetroIndustrialCameraEffect effect = mainCamera.GetComponent<RetroIndustrialCameraEffect>();
            if (effect != null)
            {
                effect.Overlay = near;
                effect.HandsOverlay = handsCamera;
            }

            ViewmodelCamera view = obj.AddComponent<ViewmodelCamera>();
            view.main = mainCamera;
            view.near = near;
            view.hands = handsCamera;
            return view;
        }

        private void LateUpdate()
        {
            if (main == null)
            {
                return;
            }

            // Whatever the main camera does (off for the map, god view, menu) the near camera follows.
            near.enabled = false; // drawn by the main camera's post effect, inside its frame, never on its own
            near.fieldOfView = main.fieldOfView;
            hands.enabled = false;
            hands.transform.localPosition = new Vector3(0f, -HandsDown, -(HandCameraBack + HandsBack));
            hands.fieldOfView = HandFov;
            hands.aspect = main.aspect;
        }
    }
}
