using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The wall piece that closes the opening of a room's edge on a floor that moves rooms (D-081), in two halves that slide apart into
    /// the walls either side, like the doors of a lift, and back. Each half is as long as half the opening and its collider belongs to
    /// the room's body. It opens when the layout wants an opening here and closes when the layout wants a wall; closing waits for
    /// anybody in the way (<see cref="ClosingGuard"/>): it stops short of a body, hurts and pushes nobody, and goes on when the body
    /// has left. A half is 1 cm thinner than the wall piece it hides in, so the two never share a face.
    /// </summary>
    public sealed class RoomEdgePanels : MonoBehaviour
    {
        /// <summary>Seconds for the panels to slide the whole way.</summary>
        public const float Seconds = 1.5f;

        private Transform[] pieces;
        private BoxCollider[] colliders;
        private Vector3[] closedLocal;
        private Vector3[] slideLocal;
        private float slideLength;
        private Renderer[] signs;
        private float progress;
        private float target;

        /// <summary>The middle of the closed plug in the frame of the room, the way the wall faces out of the room (also in that frame), and the plug's width, height and thickness.</summary>
        public Vector3 ClosedMidLocal { get; private set; }
        public Vector3 OutwardLocal { get; private set; }
        public float Width => slideLength * 2f;
        public float Height { get; private set; }
        public float Thickness { get; private set; }

        /// <summary>The wall colliders of the two halves.</summary>
        public System.Collections.Generic.IReadOnlyList<BoxCollider> Colliders => colliders;

        /// <summary>The layout wants a wall here; <see cref="RoomEdgeApplier.CloseWalls"/> closes it once the rooms have docked.</summary>
        public bool ShutDue { get; set; }

        /// <summary>0 = shut, 1 = open.</summary>
        public float Progress => progress;

        /// <summary>The panels are, or are on their way to being, shut: what the navigation is built from.</summary>
        public bool TargetShut => target <= 0f;

        /// <summary>Shut all the way (no gap left).</summary>
        public bool IsFullyShut => progress <= 0f;

        public bool IsMoving => !Mathf.Approximately(progress, target);

        /// <summary>
        /// Makes the panels of an edge from its two wall halves (already built and parented to the room): <paramref name="left"/> slides
        /// toward -<paramref name="alongWorld"/>, <paramref name="right"/> toward +. Both are shut.
        /// </summary>
        public static RoomEdgePanels Create(GameObject root, GameObject left, GameObject right, Vector3 alongWorld, float travel)
        {
            RoomEdgePanels panels = root.AddComponent<RoomEdgePanels>();
            panels.pieces = new[] { left.transform, right.transform };
            panels.colliders = new[] { left.GetComponent<BoxCollider>(), right.GetComponent<BoxCollider>() };
            panels.closedLocal = new Vector3[2];
            panels.slideLocal = new Vector3[2];
            Vector3 along = root.transform.InverseTransformDirection(alongWorld).normalized;
            panels.slideLocal[0] = -along;
            panels.slideLocal[1] = along;
            panels.slideLength = travel;
            for (int i = 0; i < 2; i++)
            {
                panels.pieces[i].SetParent(root.transform, true);
                panels.closedLocal[i] = panels.pieces[i].localPosition;
            }

            System.Collections.Generic.List<Renderer> signs = new System.Collections.Generic.List<Renderer>();
            foreach (Renderer each in root.GetComponentsInChildren<Renderer>(true))
            {
                if (each.name.StartsWith("Decal_"))
                {
                    signs.Add(each);
                }
            }

            panels.signs = signs.ToArray();
            panels.ClosedMidLocal = (panels.closedLocal[0] + panels.closedLocal[1]) * 0.5f;
            panels.OutwardLocal = panels.pieces[0].localRotation * Vector3.forward;
            panels.Height = panels.pieces[0].localScale.y;
            panels.Thickness = panels.pieces[0].localScale.z;
            return panels;
        }

        /// <summary>
        /// Where <paramref name="child"/> of one of the halves is, in the frame of the plug, with its half shut: something taken off a
        /// half while the panels are open is put back where it belongs on the shut wall.
        /// </summary>
        public Vector3 ShutPlaceLocal(Transform child)
        {
            Vector3 local = transform.InverseTransformPoint(child.position);
            for (int i = 0; i < pieces.Length; i++)
            {
                if (child.IsChildOf(pieces[i]))
                {
                    return local - slideLocal[i] * (slideLength * progress);
                }
            }

            return local;
        }

        public void Open() => target = 1f;

        public void Close() => target = 0f;

        /// <summary>A wall that breaks (D-082): open at once, with no sliding, and never to close again by itself.</summary>
        public void Shatter()
        {
            ShutDue = false;
            Snap(true);
        }

        /// <summary>At once, with no sliding (a floor being built or put back).</summary>
        public void Snap(bool open)
        {
            target = open ? 1f : 0f;
            progress = target;
            Apply(progress);
            Physics.SyncTransforms();
        }

        private void Apply(float p)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i].localPosition = closedLocal[i] + slideLocal[i] * (slideLength * p);
            }

            // Slid into the wall, a sign 5 mm off a face 5 mm under the wall's lies exactly on the wall's face and flickers (the user's recording, 2026-11-07).
            foreach (Renderer sign in signs)
            {
                sign.enabled = p <= 0f;
            }
        }

        private void FixedUpdate()
        {
            if (!IsMoving || (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused))
            {
                return;
            }

            float next = Mathf.MoveTowards(progress, target, Time.fixedDeltaTime / Seconds);
            if (next < progress && BodyInTheWay(next))
            {
                return;
            }

            progress = next;
            Apply(progress);
            Physics.SyncTransforms();
        }

        /// <summary>Whether a body is where a half would be at progress <paramref name="next"/>, or <see cref="ClosingGuard.Clearance"/> short of it toward the opening.</summary>
        private bool BodyInTheWay(float next)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                Transform piece = pieces[i];
                // A wall piece is a primitive cube: its collider is centred on it.
                Vector3 centre = transform.TransformPoint(closedLocal[i] + slideLocal[i] * (slideLength * next));
                Vector3 half = Vector3.Scale(colliders[i].size, piece.lossyScale) * 0.5f;
                Vector3 toward = transform.TransformDirection(-slideLocal[i]);
                Vector3 local = piece.InverseTransformDirection(toward);
                half += new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) * (ClosingGuard.Clearance * 0.5f);
                centre += toward * (ClosingGuard.Clearance * 0.5f);
                if (ClosingGuard.BodyIn(centre, half, piece.rotation))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// A wall collider of these panels as it stands when they are shut, for the navigation (which is built from the target, not from
        /// wherever the panels have got to): its centre and rotation in the world. Returns false for a collider that is not a panel's.
        /// </summary>
        public bool TryClosedPose(BoxCollider box, out Vector3 centre, out Quaternion rotation)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                if (colliders[i] == box)
                {
                    centre = transform.TransformPoint(closedLocal[i]);
                    rotation = pieces[i].rotation;
                    return true;
                }
            }

            centre = default;
            rotation = default;
            return false;
        }
    }
}
