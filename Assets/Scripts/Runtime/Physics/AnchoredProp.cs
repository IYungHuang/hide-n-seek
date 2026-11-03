using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A prop bolted to the floor (robotic arm, cooling tower, crates, pillars, passages). It has no rigidbody and takes
    /// no impulse; a character that runs into it gives up all its speed into the contact, like a wall.
    /// </summary>
    public sealed class AnchoredProp : MonoBehaviour, IPhysicalProp
    {
        private Collider[] colliders;

        public PhysicalPropSpec Spec { get; private set; }

        public static AnchoredProp Attach(GameObject root, PhysicalPropSpec spec)
        {
            AnchoredProp prop = root.AddComponent<AnchoredProp>();
            prop.Spec = spec;
            prop.colliders = root.GetComponentsInChildren<Collider>();
            return prop;
        }

        private void OnEnable()
        {
            PhysicalProps.Register(this);
        }

        private void OnDisable()
        {
            PhysicalProps.Unregister(this);
        }

        public Vector3 ClosestPoint(Vector3 point) => PhysicalProp.ClosestOn(colliders, point);

        public Vector3 PointVelocity(Vector3 point) => Vector3.zero;

        public void TakeImpulseAt(Vector3 newtonSeconds, Vector3 point, IPhysicalBody from)
        {
        }
    }
}
