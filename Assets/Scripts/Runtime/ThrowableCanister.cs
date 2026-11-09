using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>What a thrown canister does where it lands.</summary>
    public enum ThrownPayload { Decoy, Smoke }

    /// <summary>
    /// Physical metallic canister thrown by the player.
    /// A decoy bounces across rooms and generates a NoiseLog sound event upon impact, luring nearby Onis;
    /// a smoke canister starts pouring smoke (a <see cref="SmokeCloud"/> source in the room's smoke field) where it settles.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ThrowableCanister : MonoBehaviour
    {
        private Rigidbody rb;
        private bool hasClattered;
        private RoomMap map;
        private ThrownPayload payload;
        private float burstDeadline;

        /// <summary>Where the canister first touched something (the origin until it does).</summary>
        public Vector3 ImpactPoint { get; private set; }

        /// <summary>Seconds after the first impact at which a smoke canister bursts even if it is still rolling.</summary>
        private const float SmokeSettleSeconds = 2f;

        /// <summary>End-over-end spin per m/s of throw speed (a 13 m/s tap turns about 2.5 times a second).</summary>
        public const float SpinPerSpeed = 1.2f;

        /// <summary>The body of the can in the hand (<see cref="ItemGrips"/>, sized to the model's hand), half a kilogram. Its height is its model's.</summary>
        public const float Diameter = 0.055f;
        public const float Height = 0.137f;
        public const float Mass = 0.5f;

        /// <summary>
        /// Rolling resistance coefficient while touching something (a gritty concrete floor). PhysX has none, so a can
        /// rolling on its side would never stop; a constant slow-down of g * this / radius brings it to rest,
        /// and in flight nothing slows the tumble.
        /// </summary>
        public const float RollingResistance = 0.09f;

        /// <summary>Spin lost per second while touching something (rad/s per second).</summary>
        public static float RollingDecel => RollingResistance * 9.81f / (Diameter * 0.5f);

        /// <summary>
        /// A rolling can hops on the flats of its 20-sided body, so "on the ground" is any contact this recently.
        /// </summary>
        private const float GroundContactWindow = 0.15f;

        private float lastContactTime = float.NegativeInfinity;

        private static PhysicsMaterial metalMaterial;

        /// <summary>Bouncy, fairly grippy metal; Maximum bounce so plain floors (no material) do not halve it.</summary>
        private static PhysicsMaterial MetalMaterial
        {
            get
            {
                if (metalMaterial == null)
                {
                    metalMaterial = new PhysicsMaterial("CanisterMetal")
                    {
                        bounciness = 0.3f,
                        dynamicFriction = 0.4f,
                        staticFriction = 0.45f,
                        bounceCombine = PhysicsMaterialCombine.Maximum,
                        frictionCombine = PhysicsMaterialCombine.Average
                    };
                }

                return metalMaterial;
            }
        }

        /// <summary>The can's own collider (on the body mesh child).</summary>
        public Collider Body { get; private set; }

        public static ThrowableCanister Launch(Vector3 origin, Vector3 velocity, RoomMap roomMap, ThrownPayload payload, Transform thrower = null)
        {
            GameObject obj = new GameObject("DecoyCanister");
            obj.transform.position = origin;

            ThrowableCanister can = obj.AddComponent<ThrowableCanister>();
            can.map = roomMap;
            can.payload = payload;
            can.BuildVisuals();
            can.rb.linearVelocity = velocity;
            can.rb.angularVelocity = Spin(velocity, thrower);

            // Thrown steeply down it starts inside the thrower's own capsule; it must not hit its owner.
            if (thrower != null)
            {
                foreach (Collider other in thrower.GetComponentsInChildren<Collider>())
                {
                    Physics.IgnoreCollision(can.Body, other);
                }
            }

            return can;
        }

        /// <summary>
        /// An overhand throw tips the top forward: spin about the throw's right axis, faster the harder it is thrown.
        /// Straight down there is no horizontal direction, so the thrower's (or the world's) right is used.
        /// </summary>
        public static Vector3 Spin(Vector3 velocity, Transform thrower)
        {
            Vector3 right = Vector3.Cross(Vector3.up, velocity);
            if (right.sqrMagnitude < 1e-4f)
            {
                right = thrower != null ? thrower.right : Vector3.right;
            }

            return right.normalized * (velocity.magnitude * SpinPerSpeed);
        }

        private void BuildVisuals()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = Mass;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            // What was in the hand flies: the same model, its origin on the can's axis. Without one, a plain can.
            ItemModel? look = ItemGrips.Model(payload == ThrownPayload.Smoke ? PickupType.SmokeGrenade : PickupType.DecoyBeacon);
            Mesh mesh = look != null ? Resources.Load<Mesh>("Items/" + look.Value.Mesh) : null;
            Material material = look != null ? Resources.Load<Material>("Items/" + look.Value.Material) : null;
            float height = mesh != null ? mesh.bounds.size.y : Height;
            float middle = mesh != null ? mesh.bounds.center.y : 0f;

            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cyl.name = "CanisterBody";
            cyl.transform.SetParent(transform, false);
            cyl.transform.localPosition = new Vector3(0f, middle, 0f);
            // The primitive is 1 wide and 2 tall.
            cyl.transform.localScale = new Vector3(Diameter, height * 0.5f, Diameter);

            // A real cylinder (flat ends, rolls only on its side), not the primitive's capsule or a ball; the lever and the ring are only looks.
            DestroyImmediate(cyl.GetComponent<Collider>());
            MeshCollider col = cyl.AddComponent<MeshCollider>();
            col.sharedMesh = cyl.GetComponent<MeshFilter>().sharedMesh;
            col.convex = true;
            col.sharedMaterial = MetalMaterial;
            Body = col;

            if (mesh != null && material != null)
            {
                cyl.GetComponent<MeshRenderer>().enabled = false;
                GameObject shown = new GameObject("CanisterModel");
                shown.transform.SetParent(transform, false);
                shown.AddComponent<MeshFilter>().sharedMesh = mesh;
                shown.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            Destroy(gameObject, 6f);
        }

        private void Update()
        {
            if (payload != ThrownPayload.Smoke || !hasClattered)
            {
                return;
            }

            if (rb.linearVelocity.sqrMagnitude < 0.04f || Time.time >= burstDeadline)
            {
                // Over the abyss or in the gap between rooms that are apart there is no air to fill: it only clatters (D-083).
                bool burns = SmokeCloud.Create(transform.position) != null;
                if (GrayboxAudio.Instance != null)
                {
                    if (burns)
                    {
                        GrayboxAudio.Instance.PlaySmokeHiss();
                    }
                    else
                    {
                        GrayboxAudio.Instance.PlayCanClatter();
                    }
                }

                Destroy(gameObject);
            }
        }

        private void FixedUpdate()
        {
            if (Time.fixedTime - lastContactTime <= GroundContactWindow)
            {
                Vector3 w = rb.angularVelocity;
                float slow = RollingDecel * Time.fixedDeltaTime;
                rb.angularVelocity = w.sqrMagnitude > slow * slow ? w - w.normalized * slow : Vector3.zero;
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            lastContactTime = Time.fixedTime;
        }

        private void OnCollisionEnter(Collision collision)
        {
            lastContactTime = Time.fixedTime;
            if (hasClattered) return;
            hasClattered = true;
            ImpactPoint = transform.position;

            if (payload == ThrownPayload.Smoke)
            {
                burstDeadline = Time.time + SmokeSettleSeconds;
                return;
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayCanClatter();
            }

            if (map != null && map.NoiseLog != null)
            {
                Room room = map.Nearest(transform.position);
                if (room != null)
                {
                    RoomId roomId = RoomMap.ToId(room);
                    map.NoiseLog.Add(roomId, roomId, 42f, transform.position, null);
                }
            }
        }
    }
}
