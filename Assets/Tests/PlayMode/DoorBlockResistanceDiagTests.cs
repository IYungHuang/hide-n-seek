using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Diagnostic (the user's request, 2026-11-03: "a barricade's extra opening resistance comes from its weight and its contact
    /// area"): a prop stands just behind one leaf of a swing door, and a torque about the hinge that grows steadily turns the leaf
    /// into it. Logs the torque at which the prop first moves, whether it slides or turns away, and the torque pure sliding would
    /// need (floor friction x weight x the lever of the first contact).
    /// </summary>
    public class DoorBlockResistanceDiagTests : PropArenaTests
    {
        private const float TorqueRate = 150f;   // N m per second
        private const float Gap = 0.03f;          // m between the closed leaf and the prop's face

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator DiagBarricadeBreakawayTorque()
        {
            yield return PropArena();
            Teleport(rig.Controller, InSpawnRoom(-4f, -4f) + Vector3.up * 0.05f);
            Door door = null;
            Vector3 toward = Vector3.zero;
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind == DoorKind.StandardSwing && (each.RoomA.Equals(spawn) || each.RoomB.Equals(spawn)))
                {
                    door = each;
                    toward = each.RoomA.Equals(spawn) ? each.Normal : -each.Normal;
                    break;
                }
            }

            Assert.IsNotNull(door);
            toward.y = 0f;
            toward.Normalize();
            Vector3 along = door.HingeB - door.HingeA;
            along.y = 0f;
            along.Normalize();
            Rigidbody leaf = door.LeafCollider(0).attachedRigidbody;
            float sign = Vector3.Dot(Vector3.Cross(Vector3.up, along), toward) > 0f ? 1f : -1f;
            float k = door.ClosingStiffness;
            var log = new StringBuilder($"DOORBLOCK leaf length {door.LeafLength:F2} m, closer {k:F0} N m/rad");

            // Baseline: the empty leaf to 10 degrees (the closer alone).
            yield return Ramp(door, leaf, sign, null, 10f, (t, a) => log.Append($"\n  no prop: {t:F0} N m to reach {a:F1} degrees (closer k theta = {k * a * Mathf.Deg2Rad:F0})"));

            var cases = new (PropKind kind, float r)[]
            {
                (PropKind.GasCylinder, 0.45f), (PropKind.GasCylinder, 0.9f),
                (PropKind.SingleCylinder, 0.3f), (PropKind.SingleCylinder, 0.6f), (PropKind.SingleCylinder, 0.85f),
                (PropKind.SmallCrate, 0.3f), (PropKind.SmallCrate, 0.6f),
            };
            foreach (var c in cases)
            {
                PhysicalPropSpec spec = PropCatalog.For(c.kind);
                // The prop's HalfX lies along the door, HalfZ across it.
                float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg - 90f;
                Vector3 at = door.HingeA + along * c.r + toward * (Gap + spec.HalfZ);
                PhysicalProp prop = SpawnProp(c.kind, new Vector3(at.x, 0f, at.z), yaw);
                yield return Settled(prop, 3f);
                Vector3 start = prop.transform.position;
                float startYaw = prop.transform.eulerAngles.y;
                float firstContact = Mathf.Min(door.LeafLength, c.r + spec.HalfX);
                float slideTorque = spec.Friction * spec.Mass * TipRules.Gravity * firstContact;
                float breakTorque = -1f, breakAngle = 0f, movedAtBreak = 0f;
                string how = "-";
                yield return Ramp(door, leaf, sign, prop, 40f, (t, a) => { }, (t, a) =>
                {
                    Vector3 moved = prop.transform.position - start;
                    moved.y = 0f;
                    float turned = Mathf.Abs(Mathf.DeltaAngle(startYaw, prop.transform.eulerAngles.y));
                    if (breakTorque < 0f && (moved.magnitude > 0.01f || turned > 1f))
                    {
                        breakTorque = t;
                        breakAngle = a;
                    }

                    if (breakTorque >= 0f && how == "-" && (moved.magnitude > 0.08f || turned > 8f || prop.IsToppled))
                    {
                        movedAtBreak = moved.magnitude;
                        how = prop.IsToppled ? "toppled" : $"moved {moved.magnitude:F2} m, turned {turned:F0} degrees";
                    }
                });

                Vector3 end = prop.transform.position - start;
                end.y = 0f;
                log.Append($"\n  {c.kind} {spec.Mass:F0} kg at {c.r:F2} m from the hinge: moves at {(breakTorque < 0f ? "never" : breakTorque.ToString("F0") + " N m")} (leaf {breakAngle:F1} deg);"
                    + $" pure slide would need {slideTorque:F0} N m (mu {spec.Friction} x {spec.Mass * TipRules.Gravity:F0} N x {firstContact:F2} m);"
                    + $" first big motion: {how}; by 40 deg: moved {end.magnitude:F2} m, turned {Mathf.Abs(Mathf.DeltaAngle(startYaw, prop.transform.eulerAngles.y)):F0} deg, toppled {prop.IsToppled}");
                Object.Destroy(prop.gameObject);
                door.ForceClose();
                yield return Seconds(1f);
            }

            Debug.Log(log.ToString());
        }

        /// <summary>Turns the leaf with a torque growing at <see cref="TorqueRate"/> until it stands open <paramref name="untilDegrees"/> (or 20 s).</summary>
        private IEnumerator Ramp(Door door, Rigidbody leaf, float sign, PhysicalProp prop, float untilDegrees,
            System.Action<float, float> reached, System.Action<float, float> each = null)
        {
            door.ForceClose();
            yield return Seconds(0.5f);
            float torque = 0f;
            float t0 = Time.time;
            while (Time.time - t0 < 20f)
            {
                yield return new WaitForFixedUpdate();
                torque += TorqueRate * Time.fixedDeltaTime;
                leaf.AddTorque(Vector3.up * (sign * torque), ForceMode.Force);
                float angle = Mathf.Abs(door.Angle);
                each?.Invoke(torque, angle);
                if (angle >= untilDegrees)
                {
                    reached(torque, angle);
                    yield break;
                }
            }

            reached(torque, Mathf.Abs(door.Angle));
        }
    }
}
