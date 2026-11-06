using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The one way a character gets its physics body (D-061): an upright rigidbody with the body's mass and a capsule the
    /// size of the body. The legs push it with a horizontal force (<see cref="BodyMotion.LegForce"/>); gravity, collisions
    /// with walls, props and other characters are PhysX's. The capsule's own friction is zero (the legs are a force, not a
    /// foot on the ground) and its restitution is the body's, softer of the pair wins.
    /// </summary>
    public static class RigidCharacter
    {
        public static PhysicsMaterial MaterialFor(BodySpec body)
        {
            return new PhysicsMaterial("Character")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = body.Restitution,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        /// <summary>Adds the rigidbody (mass from the body, rotation frozen so it stays upright, interpolated) to <paramref name="owner"/>.</summary>
        public static Rigidbody AddBody(GameObject owner, BodySpec body)
        {
            Rigidbody rigid = owner.GetComponent<Rigidbody>();
            if (rigid == null)
            {
                rigid = owner.AddComponent<Rigidbody>();
            }

            rigid.mass = body.Mass;
            rigid.useGravity = true;
            rigid.isKinematic = false;
            rigid.constraints = RigidbodyConstraints.FreezeRotation;
            rigid.interpolation = RigidbodyInterpolation.Interpolate;
            rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return rigid;
        }

        public static CapsuleCollider AddCapsule(GameObject owner, BodySpec body)
        {
            CapsuleCollider capsule = owner.GetComponent<CapsuleCollider>();
            if (capsule == null)
            {
                capsule = owner.AddComponent<CapsuleCollider>();
            }

            capsule.direction = 1;
            capsule.radius = body.Radius;
            capsule.sharedMaterial = MaterialFor(body);
            return capsule;
        }

        /// <summary>Name of the child object that carries the armour box.</summary>
        public const string ArmourName = "Armour";

        /// <summary>
        /// The chest armour (D-061, the user's pick of 2026-11-01): a box child of <paramref name="owner"/>, so part of the same
        /// compound rigid body, for a body whose measured armour leaves its capsule (<see cref="BodySpec.HasArmour"/>). It is a
        /// box because the measured block is a front, a back and two sides (plates and back tanks, flat faced, each measured as an
        /// extent): a box is that block and a capsule would round off the corners that meet door posts and walls. It uses the
        /// capsule's physics material (friction 0, restitution of the body). Returns null for a body without armour.
        /// </summary>
        public static BoxCollider AddArmour(GameObject owner, BodySpec body, CapsuleCollider capsule)
        {
            if (!body.HasArmour)
            {
                return null;
            }

            GameObject armour = new GameObject(ArmourName);
            armour.transform.SetParent(owner.transform, false);
            armour.layer = owner.layer;
            BoxCollider box = armour.AddComponent<BoxCollider>();
            box.sharedMaterial = capsule.sharedMaterial;
            return box;
        }

        /// <summary>
        /// Sizes the armour for a body of <paramref name="height"/> whose feet are <paramref name="bottomOffset"/> from the
        /// pivot (the oni's pivot is its centre: -height / 2). The measured extents (standing heights above the feet) scale with
        /// the posture like the capsule (<see cref="BodySpec.Scale"/>); front and back give the box's depth and the offset of its
        /// centre along the facing.
        /// </summary>
        public static void SizeArmour(BoxCollider box, BodySpec body, float height, float bottomOffset)
        {
            float scale = body.Scale(height);
            float low = body.ArmourBottom * scale;
            float high = body.ArmourTop * scale;
            box.size = new Vector3(2f * body.ArmourHalfWidth, high - low, body.ArmourFront + body.ArmourBack);
            box.center = new Vector3(0f, bottomOffset + 0.5f * (low + high), 0.5f * (body.ArmourFront - body.ArmourBack));
        }

        /// <summary>Name of the child object that carries the shoulder box.</summary>
        public const string ShouldersName = "Shoulders";

        /// <summary>
        /// The shoulder plates (D-061, the user's pick of 2026-11-02: the pauldrons are body): a second box child of
        /// <paramref name="owner"/>, the same rigid body and the capsule's physics material, for a body whose measured shoulder block
        /// leaves its capsule (<see cref="BodySpec.HasShoulders"/>). Null for a body without.
        /// </summary>
        public static BoxCollider AddShoulders(GameObject owner, BodySpec body, CapsuleCollider capsule)
        {
            if (!body.HasShoulders)
            {
                return null;
            }

            GameObject shoulders = new GameObject(ShouldersName);
            shoulders.transform.SetParent(owner.transform, false);
            shoulders.layer = owner.layer;
            BoxCollider box = shoulders.AddComponent<BoxCollider>();
            box.sharedMaterial = capsule.sharedMaterial;
            return box;
        }

        /// <summary>Sizes the shoulder box like <see cref="SizeArmour"/>: measured standing heights scaled with the posture, front and back giving its depth and the offset of its centre.</summary>
        public static void SizeShoulders(BoxCollider box, BodySpec body, float height, float bottomOffset)
        {
            float scale = body.Scale(height);
            float low = body.ShoulderBottom * scale;
            float high = body.ShoulderTop * scale;
            box.size = new Vector3(2f * body.ShoulderHalfWidth, high - low, body.ShoulderFront + body.ShoulderBack);
            box.center = new Vector3(0f, bottomOffset + 0.5f * (low + high), 0.5f * (body.ShoulderFront - body.ShoulderBack));
        }

        /// <summary>Name of the child object that carries the lower-body box.</summary>
        public const string LegsName = "Legs";

        /// <summary>
        /// The boots and greaves (D-061, the user's pick of 2026-11-02, "加下半身塊": they are body): a third box child of
        /// <paramref name="owner"/>, the same rigid body and the capsule's physics material, for a body whose measured lower-body
        /// block leaves its capsule (<see cref="BodySpec.HasLegs"/>). Null for a body without.
        /// </summary>
        public static BoxCollider AddLegs(GameObject owner, BodySpec body, CapsuleCollider capsule)
        {
            if (!body.HasLegs)
            {
                return null;
            }

            GameObject legs = new GameObject(LegsName);
            legs.transform.SetParent(owner.transform, false);
            legs.layer = owner.layer;
            BoxCollider box = legs.AddComponent<BoxCollider>();
            box.sharedMaterial = capsule.sharedMaterial;
            return box;
        }

        /// <summary>Sizes the lower-body box like <see cref="SizeShoulders"/>: measured standing heights scaled with the posture (its underside at <see cref="BodySpec.LegBottom"/>, the highest step, not the floor), front and back giving its depth and the offset of its centre.</summary>
        public static void SizeLegs(BoxCollider box, BodySpec body, float height, float bottomOffset)
        {
            float scale = body.Scale(height);
            float low = body.LegBottom * scale;
            float high = body.LegTop * scale;
            box.size = new Vector3(2f * body.LegHalfWidth, high - low, body.LegFront + body.LegBack);
            box.center = new Vector3(0f, bottomOffset + 0.5f * (low + high), 0.5f * (body.LegFront - body.LegBack));
        }

        /// <summary>
        /// Keeps the rigidbody's centre of mass and inertia those of the capsule alone, whatever colliders are added to it
        /// (the armour is plates on a body of <see cref="BodySpec.Mass"/>, not extra mass): the centre of mass is the capsule's
        /// centre and the inertia tensor that of a solid capsule of the body's mass (cylinder plus two hemispheres, uniform density).
        /// The rotation is frozen anyway, this keeps the numbers honest.
        /// </summary>
        public static void KeepCapsuleMassProperties(Rigidbody rigid, CapsuleCollider capsule)
        {
            float r = capsule.radius;
            float h = Mathf.Max(0f, Mathf.Max(capsule.height, 2f * r) - 2f * r);
            float cylinder = Mathf.PI * r * r * h;
            float sphere = 4f / 3f * Mathf.PI * r * r * r;
            float mass = rigid.mass;
            float mc = mass * cylinder / (cylinder + sphere);
            float ms = mass - mc;
            float along = mc * r * r * 0.5f + ms * 0.4f * r * r;
            float d = h * 0.5f + 3f * r / 8f;
            float across = mc * (3f * r * r + h * h) / 12f + ms * (83f / 320f * r * r + d * d);
            rigid.centerOfMass = capsule.center;
            rigid.inertiaTensorRotation = Quaternion.identity;
            rigid.inertiaTensor = new Vector3(across, along, across);
        }

        /// <summary>A capsule of <paramref name="height"/> (at least its diameter) whose bottom sits <paramref name="bottomOffset"/> above the pivot (0 for a pivot at the feet).</summary>
        public static void SizeCapsule(CapsuleCollider capsule, float height, float bottomOffset)
        {
            // A capsule is never lower than its own width: a slide (0.6 m) is a 0.7 m capsule, bottom still on the floor.
            height = Mathf.Max(height, 2f * capsule.radius);
            capsule.height = height;
            capsule.center = new Vector3(0f, bottomOffset + height * 0.5f, 0f);
        }

        /// <summary>Gives the rigidbody the facing the transform now has (a no-op while they agree).</summary>
        public static void TakeFacing(Rigidbody rigid, Transform transform)
        {
            if (rigid != null && !rigid.isKinematic && Quaternion.Angle(rigid.rotation, transform.rotation) > 0.0001f)
            {
                rigid.rotation = transform.rotation;
            }
        }

        /// <summary>
        /// The highest edge a stride steps up onto (D-061, the user's pick): a capsule has no legs to lift, so this is the
        /// stated model of a foot going up a kerb. Above it a body must climb, jump or go round.
        /// </summary>
        public const float MaxStep = 0.35f;

        /// <summary>Edges lower than this are the floor's own unevenness, not a step.</summary>
        private const float MinStep = 0.01f;

        private static readonly RaycastHit[] stepHits = new RaycastHit[8];

        /// <summary>
        /// A stride onto an edge no higher than <see cref="MaxStep"/> ahead of the feet, along <paramref name="wanted"/>
        /// (what the legs are walking toward, so a body pressed still against the edge steps too). The legs push the body up
        /// once, at the speed whose coast tops out level with the edge (sqrt(2 g height), plus what the engine's discrete
        /// step loses), never higher. They push when the body, at the
        /// speed it really carries toward the edge, will be over the edge as it tops out: the edge is as far ahead as it travels in sqrt(2 height / g)
        /// (its speed now, gaining with <paramref name="legForce"/> toward the wanted speed) (at a walk about 1.2 m: the rise takes a stride). Risen on that arc the rounded bottom of the
        /// capsule clears the corner at any speed above sqrt(g radius), 1.9 m/s; slower or pressed still, it pushes at once and
        /// the corner may graze it. (It used to push rise * speed / radius from one radius out and kept pushing, so a
        /// walking body sailed 0.2 m and a sprinting one 0.5 m over a 0.33 m kerb, and the capsule's round bottom struck
        /// the corner and was thrown up.) Only edges of things that do not move (no rigidbody, or a kinematic one) are
        /// stepped on; a crate or another character is pushed, not climbed. Needs room for the whole body over the edge.
        /// Returns the rise it asked for (0 when no step).
        /// </summary>
        public static float StepUp(Rigidbody rigid, CapsuleCollider capsule, Transform owner, Planar wanted, Vector3 legForce, float dt, BoxCollider armour = null, BoxCollider shoulders = null, BoxCollider legs = null)
        {
            float speed = (float)System.Math.Sqrt(wanted.X * wanted.X + wanted.Z * wanted.Z);
            if (rigid == null || rigid.isKinematic || speed < 0.05f)
            {
                return 0f;
            }

            Vector3 feet = Feet(rigid, capsule);
            if (!IsGrounded(owner, feet, capsule.radius))
            {
                return 0f;
            }

            Vector3 dir = new Vector3(wanted.X / speed, 0f, wanted.Z / speed);
            float radius = capsule.radius;
            float g = -Physics.gravity.y;
            // Speeds against the floor under the feet (a moving room carries the body).
            float closing = Mathf.Max(0f, Vector3.Dot(rigid.linearVelocity - GroundVelocity(rigid, capsule, out _), dir));
            // The legs keep driving through the rise (toward the wanted speed), so the body covers more than its speed now times the rise.
            float accel = Mathf.Max(0f, Vector3.Dot(legForce, dir)) / rigid.mass;
            float reach = Mathf.Max(radius, Travel(closing, speed, accel, Mathf.Sqrt(2f * MaxStep / g) + dt)) + closing * dt + 0.05f;
            Vector3 origin = feet + Vector3.up * (MinStep + 0.01f);
            int count = Physics.RaycastNonAlloc(origin, dir, stepHits, reach, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit front = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = stepHits[i];
                if (hit.collider.transform.IsChildOf(owner) || hit.distance >= best || hit.normal.y > 0.7f)
                {
                    continue;
                }

                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                {
                    continue;
                }

                best = hit.distance;
                front = hit;
            }

            if (best == float.MaxValue)
            {
                return 0f;
            }

            Vector3 above = front.point + dir * 0.05f + Vector3.up * (MaxStep + 0.02f - (front.point.y - feet.y));
            if (!front.collider.Raycast(new Ray(above, Vector3.down), out RaycastHit top, MaxStep + 0.02f) || top.normal.y < 0.7f)
            {
                return 0f;
            }

            float rise = top.point.y - feet.y;
            if (rise <= MinStep || rise > MaxStep)
            {
                return 0f;
            }

            // Room for the body standing on the edge, one radius past it.
            Vector3 standAt = new Vector3(front.point.x, top.point.y, front.point.z) + dir * radius;
            float height = Mathf.Max(capsule.height, 2f * radius);
            Vector3 bottom = standAt + Vector3.up * (radius + 0.02f);
            Vector3 topSphere = standAt + Vector3.up * (height - radius);
            int blockers = Physics.OverlapCapsuleNonAlloc(bottom, topSphere, radius * 0.95f, overlaps, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < blockers; i++)
            {
                // Something loose over the edge is no reason not to step up: the body shoves it as it goes (a fallen turnstile's cage lying over its bars).
                Rigidbody loose = overlaps[i].attachedRigidbody;
                if (!overlaps[i].transform.IsChildOf(owner) && (loose == null || loose.isKinematic))
                {
                    return 0f;
                }
            }

            // The armour boxes (chest, shoulders, lower body) ride on the body too: they need room over the edge as well, rising with the feet.
            if (!RoomForBox(armour, rigid, feet, standAt, owner) || !RoomForBox(shoulders, rigid, feet, standAt, owner) || !RoomForBox(legs, rigid, feet, standAt, owner))
            {
                return 0f;
            }

            // The take-off speed whose coast tops out at the edge under the engine's step (velocity takes gravity, then moves
            // the body: the climb is dt * sum(v0 - k g dt), about v0^2 / 2g - v0 dt / 2), and the time it takes to top out.
            // It tops out the capsule's contact offset above the edge: topping out level with it, the round bottom grazed the corner
            // as it passed over, the engine solved that as a hit and threw a sprinting body 4.7 cm higher (a 0.25 m capsule; 0.35 m
            // rounded the corner off).
            float gdt = g * dt;
            float clear = rise + capsule.contactOffset;
            float lift = 0.5f * (gdt + Mathf.Sqrt(gdt * gdt + 8f * g * clear));
            float rising = lift / g;

            // Not yet: the body would top out short of the edge. Pressed still or slow (under sqrt(g r)), it steps at once.
            if (closing > Mathf.Sqrt(g * radius) && best > Travel(closing, speed, accel, rising) + closing * dt)
            {
                return 0f;
            }

            float vy = rigid.linearVelocity.y;
            if (lift > vy)
            {
                rigid.AddForce(Vector3.up * (lift - vy), ForceMode.VelocityChange);
            }

            return rise;
        }

        /// <summary>How far a body at <paramref name="speed"/> goes in <paramref name="seconds"/> while it gains <paramref name="accel"/> up to <paramref name="top"/>.</summary>
        private static float Travel(float speed, float top, float accel, float seconds)
        {
            if (accel <= 0f || speed >= top)
            {
                return speed * seconds;
            }

            float gaining = Mathf.Min(seconds, (top - speed) / accel);
            return speed * gaining + 0.5f * accel * gaining * gaining + top * (seconds - gaining);
        }

        private static bool RoomForBox(BoxCollider box, Rigidbody rigid, Vector3 feet, Vector3 standAt, Transform owner)
        {
            if (box == null)
            {
                return true;
            }

            Vector3 offset = rigid.rotation * box.center + rigid.position - feet;
            Vector3 half = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;
            int found = Physics.OverlapBoxNonAlloc(standAt + offset, half, overlapsArmour, rigid.rotation, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < found; i++)
            {
                Rigidbody loose = overlapsArmour[i].attachedRigidbody;
                if (!overlapsArmour[i].transform.IsChildOf(owner) && (loose == null || loose.isKinematic))
                {
                    return false;
                }
            }

            return true;
        }

        private static readonly Collider[] overlaps = new Collider[8];
        private static readonly Collider[] overlapsArmour = new Collider[8];

        /// <summary>The lowest point of the capsule in the world (the body is upright).</summary>
        public static Vector3 Feet(Rigidbody rigid, CapsuleCollider capsule)
        {
            float height = Mathf.Max(capsule.height, 2f * capsule.radius);
            return rigid.position + rigid.rotation * capsule.center - Vector3.up * (height * 0.5f);
        }

        /// <summary>A body this close under its feet counts as standing: the cast starts at the feet and is one skin and a step long.</summary>
        public const float GroundProbe = 0.05f;

        private static readonly RaycastHit[] groundHits = new RaycastHit[8];

        /// <summary>
        /// The velocity of the floor under the feet (m/s, horizontal): that of the <see cref="RoomPlatform"/> the body stands on, else
        /// zero (the same short sphere cast as <see cref="IsGrounded"/>; in the air the body has no floor and carries its own speed).
        /// The legs act against this velocity: they hold the body to the floor, so a floor that speeds up or slows down is what the
        /// soles' grip has to keep up with (<see cref="BodyMotion.LegForce"/> is limited by what the soles grip).
        /// </summary>
        public static Vector3 GroundVelocity(Rigidbody rigid, CapsuleCollider capsule, out RoomPlatform platform)
        {
            return GroundVelocity(rigid, capsule, out platform, out _);
        }

        /// <summary>As above; <paramref name="onFloor"/> tells whether the feet are on anything at all (a still floor is a floor too).</summary>
        public static Vector3 GroundVelocity(Rigidbody rigid, CapsuleCollider capsule, out RoomPlatform platform, out bool onFloor)
        {
            platform = null;
            onFloor = false;
            if (rigid == null || rigid.isKinematic || capsule == null)
            {
                return Vector3.zero;
            }

            float probeRadius = capsule.radius * 0.9f;
            Vector3 feet = Feet(rigid, capsule);
            Vector3 origin = feet + Vector3.up * (probeRadius + 0.01f);
            int count = Physics.SphereCastNonAlloc(
                origin, probeRadius, Vector3.down, groundHits, GroundProbe + 0.01f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            RaycastHit floor = default;
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].distance < nearest && !groundHits[i].collider.transform.IsChildOf(rigid.transform))
                {
                    nearest = groundHits[i].distance;
                    floor = groundHits[i];
                }
            }

            onFloor = nearest != float.MaxValue;
            if (!onFloor || floor.rigidbody == null)
            {
                return Vector3.zero;
            }

            platform = floor.rigidbody.GetComponent<RoomPlatform>();
            if (platform == null)
            {
                return Vector3.zero;
            }

            Vector3 velocity = platform.PointVelocity(floor.point);
            velocity.y = 0f;
            return velocity;
        }

        /// <summary>
        /// Feet on something? A sphere (0.9 of the capsule radius) cast straight down from the feet, <see cref="GroundProbe"/> long;
        /// the character's own colliders do not count. <paramref name="feet"/> is the lowest point of the capsule.
        /// </summary>
        public static bool IsGrounded(Transform owner, Vector3 feet, float radius)
        {
            float probeRadius = radius * 0.9f;
            Vector3 origin = feet + Vector3.up * (probeRadius + 0.01f);
            int count = Physics.SphereCastNonAlloc(
                origin, probeRadius, Vector3.down, groundHits, GroundProbe + 0.01f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!groundHits[i].collider.transform.IsChildOf(owner))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
