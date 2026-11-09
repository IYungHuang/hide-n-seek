using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A breaching charge stuck to a cracked wall (D-082). It is placed by the player (<see cref="PlayerRig"/>'s use of the item, on a crack only),
    /// ticks for <see cref="CrackRules.GelFuseSeconds"/> of game time (a lamp at its tail blinks and the fuse ticks aloud, faster at the end), and
    /// then goes off: the wall breaks at once (one noise of <see cref="CrackRules.GelLoudness"/>, the wall's own break) and everything within
    /// <see cref="CrackRules.GelBlastRadius"/> of the charge, on either side of the wall, takes the push and the harm of <see cref="BlastRules"/>:
    /// a player by tier, an oni and a movable prop only the push (no damage, no stun: an oni is thrown about and hears it). A body behind another
    /// fixed wall or post is shielded. The player may walk away during the fuse; the charge rides the room it is stuck to. If something else
    /// breaks the wall first the charge drops to the floor and goes off where it lands, with no wall to break.
    /// <para>
    /// A charge is put on the wall unarmed (<see cref="Armed"/> false: the fuse does not run, the lamp is dark) when the right hand presses it home and
    /// armed (<see cref="Arm"/>) when the left hand has drawn the ring, <see cref="CrackRules.GelArmSeconds"/> - <see cref="CrackRules.GelPressSeconds"/> later
    /// (<see cref="GelPlacer"/>). An unarmed charge whose wall breaks falls like any other and does not go off.
    /// </para>
    /// </summary>
    public sealed class BreachGel : MonoBehaviour
    {
        /// <summary>Seconds of fuse still to run (game time).</summary>
        public float Remaining { get; private set; }

        public bool HasGoneOff { get; private set; }

        /// <summary>The ring has been drawn: the fuse runs. A charge that is not armed only sits there.</summary>
        public bool Armed { get; private set; }

        /// <summary>The wall it is stuck to, until that wall goes.</summary>
        public CrackedWall Wall { get; private set; }

        /// <summary>The way the face it is stuck to points (toward where the player stood).</summary>
        public Vector3 Normal { get; private set; }

        /// <summary>Where on the wall's face it was put (world, when placed).</summary>
        public Vector3 StuckAt { get; private set; }

        public static readonly List<BreachGel> All = new List<BreachGel>();

        private PlayerRig placedBy;
        private Renderer lamp;
        private int lastWholeSecond = -1;
        private float fallSpeed;
        private bool fallen;
        private float halfLength;

        /// <summary>How far above the floor a loose charge comes to rest (its half thickness), metres.</summary>
        private const float RestHeight = 0.03f;

        public static BreachGel Create(CrackedWall wall, Vector3 point, Vector3 normal, Transform owner, PlayerRig by, bool armed = true, Quaternion? modelTurn = null)
        {
            GameObject host = new GameObject("BreachGel");
            host.transform.SetParent(owner, true);
            BreachGel gel = host.AddComponent<BreachGel>();
            gel.Wall = wall;
            gel.Normal = normal;
            gel.StuckAt = point;
            gel.placedBy = by;
            gel.Remaining = CrackRules.GelFuseSeconds;
            gel.Armed = armed;
            gel.Build(point, normal, modelTurn);
            All.Add(gel);
            GrayboxAudio.Instance?.PlayShoveThud();
            return gel;
        }

        /// <summary>The ring is drawn: the fuse starts (once).</summary>
        public void Arm()
        {
            if (!Armed && !HasGoneOff)
            {
                Armed = true;
                lastWholeSecond = -1;
            }
        }

        /// <summary>Takes away every charge that is still ticking (the round was reset or the floor rebuilt).</summary>
        public static void ClearAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (All[i] != null)
                {
                    Destroy(All[i].gameObject);
                }
            }

            All.Clear();
        }

        /// <summary>
        /// <paramref name="modelTurn"/> is how the hand held the tube (its head toward the nozzle on <paramref name="point"/>, up to 45 degrees off the wall's normal): the charge on
        /// the wall lies exactly so, nozzle on the point. Without it the tube stands square to the face.
        /// </summary>
        private void Build(Vector3 point, Vector3 normal, Quaternion? modelTurn)
        {
            // The model as it is in the hand (head along +Y, the nozzle), the head against the wall: the item as it lies on the wall.
            ItemModel? look = ItemGrips.Model(PickupType.BreachGel);
            Mesh mesh = look != null ? Resources.Load<Mesh>("Items/" + look.Value.Mesh) : null;
            Material material = look != null ? Resources.Load<Material>("Items/" + look.Value.Material) : null;
            GameObject model = new GameObject("Model");
            model.transform.SetParent(transform, false);
            Quaternion turn = modelTurn ?? Quaternion.FromToRotation(Vector3.up, -normal);
            Vector3 toward = turn * Vector3.up;          // the tube's head: into the wall
            if (mesh != null && material != null)
            {
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = material;
                halfLength = mesh.bounds.max.y;
                model.transform.SetPositionAndRotation(point - toward * halfLength, turn);
                tailLocal = new Vector3(0f, mesh.bounds.min.y, 0f);
            }
            else
            {
                // No model yet: a plain tube of the same size.
                GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(tube.GetComponent<Collider>());
                tube.transform.SetParent(model.transform, false);
                tube.transform.localScale = new Vector3(0.04f, 0.09f, 0.04f);
                halfLength = 0.09f;
                model.transform.SetPositionAndRotation(point - toward * halfLength, turn);
                tailLocal = new Vector3(0f, -halfLength, 0f);
            }

            GameObject lampObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(lampObject.GetComponent<Collider>());
            lampObject.name = "Lamp";
            lampObject.transform.SetParent(model.transform, false);
            lampObject.transform.localPosition = tailLocal + Vector3.up * 0.01f;
            lampObject.transform.localScale = Vector3.one * 0.016f;
            lamp = lampObject.GetComponent<Renderer>();
            Material lampMaterial = new Material(Shader.Find("Standard"));
            lampMaterial.color = new Color(0.9f, 0.1f, 0.05f);
            lampMaterial.EnableKeyword("_EMISSION");
            lampMaterial.SetColor("_EmissionColor", new Color(3f, 0.2f, 0.1f));
            lamp.sharedMaterial = lampMaterial;
            lamp.enabled = false;
        }

        private Vector3 tailLocal;

        private void OnDestroy()
        {
            All.Remove(this);
        }

        private void Update()
        {
            if (HasGoneOff || GrayboxGame.Instance == null || !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            if (!fallen && Wall == null)
            {
                // The wall was broken some other way: nothing holds it any more.
                fallen = true;
                fallSpeed = 0f;
            }

            if (fallen)
            {
                Fall();
            }

            if (!Armed)
            {
                return;
            }

            Remaining -= Time.deltaTime;
            int whole = Mathf.CeilToInt(Mathf.Max(Remaining, 0f));
            if (whole != lastWholeSecond)
            {
                lastWholeSecond = whole;
                GrayboxAudio.Instance?.PlayLockpickTick();
            }

            // The lamp blinks once a second, twice as fast in the last second.
            float rate = Remaining <= 1f ? 2f : 1f;
            lamp.enabled = Mathf.Repeat(Remaining * rate, 1f) > 0.5f;
            if (Remaining <= 0f)
            {
                GoOff();
            }
        }

        private void Fall()
        {
            Transform model = transform.GetChild(0);
            fallSpeed += Physics.gravity.y * -1f * Time.deltaTime;
            Vector3 position = model.position;
            float drop = fallSpeed * Time.deltaTime;
            float floorY = position.y - drop;
            if (Physics.Raycast(position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.2f + drop + RestHeight, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore) && !hit.collider.isTrigger)
            {
                floorY = hit.point.y + RestHeight;
                fallSpeed = 0f;
                model.rotation = Quaternion.Euler(0f, model.eulerAngles.y, 0f) * Quaternion.Euler(90f, 0f, 0f);
            }

            model.position = new Vector3(position.x, floorY, position.z);
        }

        private void GoOff()
        {
            HasGoneOff = true;
            // Stuck, the charge's centre is the head's point on the wall; loose, where it lies.
            Transform model = transform.GetChild(0);
            Vector3 at = fallen ? model.position : model.position + model.up * halfLength;

            Normal = Normal.sqrMagnitude > 0f ? Normal : Vector3.up;
            CrackedWall wall = Wall;
            if (wall != null && wall.IsHittable)
            {
                // The wall's own break is the noise (loudness 1 = GelLoudness) and the jolt, the sound and the rubble.
                wall.Break();
            }

            Blast(at, wall);
            All.Remove(this);
            Destroy(gameObject);
        }

        private const string Source = "破牆凝膠";

        /// <summary>The charge goes off at <paramref name="at"/>: pushes and hurts what is within the radius and in the clear.</summary>
        private void Blast(Vector3 at, CrackedWall wall)
        {
            float radius = CrackRules.GelBlastRadius;
            foreach (IPhysicalBody body in new List<IPhysicalBody>(PhysicalBodies.All))
            {
                if (body == null || (body is Object o && o == null))
                {
                    continue;
                }

                Vector3 centre = body.Position;
                float distance = Mathf.Max(0f, Vector3.Distance(at, centre) - body.Radius);
                if (distance >= radius || !InTheClear(at, centre, wall))
                {
                    continue;
                }

                Vector3 away = centre - at;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Normal;
                if (body is PlayerController controller)
                {
                    controller.Rig?.TakeBlast(distance, radius, away, Source);
                }
                else
                {
                    // An oni (or any other body): pushed, never hurt or stunned.
                    body.TakeImpulse(away * BlastRules.Impulse(distance, radius), null);
                }
            }

            foreach (IPhysicalProp prop in new List<IPhysicalProp>(PhysicalProps.All))
            {
                if (prop == null || (prop is Object o && o == null))
                {
                    continue;
                }

                Vector3 closest = prop.ClosestPoint(at);
                float distance = Vector3.Distance(at, closest);
                if (distance >= radius || !InTheClear(at, closest, wall))
                {
                    continue;
                }

                Vector3 dir = closest - at;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Normal;
                if (prop is PhysicalProp piece && piece.Spec.Kind == PropKind.Rubble)
                {
                    // The wall's own break was the noise (D-082, 2026-11-09); the charge throws its pieces by the same law as everything else
                    // in the blast, and one noise per piece would be a dozen bangs of one blast.
                    piece.Body.AddForce(dir * BlastRules.Impulse(distance, radius), ForceMode.Impulse);
                    continue;
                }

                prop.TakeImpulseAt(dir * BlastRules.Impulse(distance, radius), closest, null);
            }
        }

        /// <summary>No fixed wall or post stands between the charge and <paramref name="target"/>, but for the wall the charge is on, which breaks with it.</summary>
        private static bool InTheClear(Vector3 from, Vector3 target, CrackedWall wall)
        {
            Vector3 along = target - from;
            float length = along.magnitude;
            if (length < 1e-3f)
            {
                return true;
            }

            RaycastHit[] hits = Physics.RaycastAll(from, along / length, length, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                Collider collider = hit.collider;
                if (collider == null || collider.isTrigger || (wall != null && wall.OwnsCollider(collider)))
                {
                    continue;
                }

                Rigidbody rigid = collider.attachedRigidbody;
                if (rigid == null || rigid.isKinematic)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
