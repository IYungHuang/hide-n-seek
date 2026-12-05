using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// One player's aimed throw (D-056). While the use button is held with a throwable selected the hand is raised and an arc is drawn;
    /// on release the item is thrown with the strength <see cref="ThrowRules"/> gives for the time held (a quick press throws at once).
    /// If the item changed, the player got grabbed or went out between press and release, nothing is thrown or spent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThrowAim : MonoBehaviour
    {
        private const int ArcSteps = 30;
        private const float ArcStepSeconds = 0.04f;

        public static readonly ThrowTuning Tuning = new ThrowTuning();

        private PlayerRig rig;
        private LineRenderer line;
        private LineRenderer marker;
        private static Material dashMaterial;
        private bool arcHit;
        private Vector3 hitPoint;
        private Vector3 hitNormal;

        /// <summary>The drawn line starts this far from the eyes: nearer, it is an end-on wedge.</summary>
        private const float DrawFrom = 1.0f;
        private const float MarkerRadius = 0.22f;
        private const int MarkerSteps = 24;
        private readonly List<Vector3> arc = new List<Vector3>(ArcSteps + 1);
        private PickupType item;
        private int slotIndex;
        private bool needRelease;

        public bool IsAiming { get; private set; }
        public float LastThrowTime { get; private set; } = -999f;

        /// <summary>How many throws this aim has made (a look cue: the hand snaps forward on each).</summary>
        public int ThrowCount { get; private set; }

        public float HeldSeconds { get; private set; }

        /// <summary>Velocity of the last throw (zero before the first one).</summary>
        public Vector3 LastVelocity { get; private set; }

        /// <summary>The drawn arc, from just ahead of the eyes to the first thing it hits. Empty when not aiming.</summary>
        public IReadOnlyList<Vector3> ArcPoints => arc;

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        /// <summary>
        /// The velocity a throw would have right now: camera forward at the strength for the time held, plus the
        /// thrower's own planar velocity (a running throw carries the runner's speed). The arc is drawn from the same
        /// velocity, so it stays true on the move.
        /// </summary>
        public Vector3 CurrentVelocity(float heldSeconds)
        {
            Transform cam = Rig.Camera != null ? Rig.Camera.transform : transform;
            float speed = ThrowRules.Speed(heldSeconds, Tuning);
            Vector3 carried = Rig.Controller != null ? Rig.Controller.PlanarVelocity : Vector3.zero;
            return cam.forward * speed + Vector3.up * ThrowRules.Lift(speed, Tuning) + carried;
        }

        /// <summary>One frame of the use button. <paramref name="canAim"/> is whether a throwable may be raised right now.</summary>
        public void Tick(bool pressed, bool held, bool canAim)
        {
            if (needRelease)
            {
                if (held)
                {
                    return;
                }

                needRelease = false;
            }

            if (!IsAiming)
            {
                if (!canAim || !(pressed || held))
                {
                    return;
                }

                Begin();
            }
            else
            {
                if (!canAim || !SameItem())
                {
                    Cancel();
                    needRelease = held;
                    return;
                }

                HeldSeconds += Time.deltaTime;
            }

            if (held)
            {
                DrawArc();
                return;
            }

            Vector3 velocity = CurrentVelocity(HeldSeconds);
            Cancel();
            LastVelocity = velocity;
            ThrowCount++;
            LastThrowTime = Time.time;
            Rig.Throw(velocity);
        }

        /// <summary>Lowers the hand without throwing.</summary>
        public void Cancel()
        {
            IsAiming = false;
            HeldSeconds = 0f;
            arc.Clear();
            if (line != null)
            {
                line.enabled = false;
                marker.enabled = false;
            }
        }

        private void Begin()
        {
            IsAiming = true;
            HeldSeconds = 0f;
            item = Rig.Inventory.Slot;
            slotIndex = Rig.Inventory.SelectedIndex;
        }

        private bool SameItem()
        {
            return Rig.Inventory.SelectedIndex == slotIndex && Rig.Inventory.Slot == item;
        }

        private void DrawArc()
        {
            Transform cam = Rig.Camera != null ? Rig.Camera.transform : transform;
            Vector3 velocity = CurrentVelocity(HeldSeconds);
            Vector3 position = cam.position + velocity.normalized * 0.4f;
            int mask = GrayboxLayers.Queries & ~((1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));

            arc.Clear();
            arcHit = false;
            arc.Add(position);
            for (int i = 0; i < ArcSteps; i++)
            {
                velocity += Physics.gravity * ArcStepSeconds;
                Vector3 next = position + velocity * ArcStepSeconds;
                if (Physics.Linecast(position, next, out RaycastHit hit, mask, QueryTriggerInteraction.Ignore))
                {
                    arc.Add(hit.point);
                    arcHit = true;
                    hitPoint = hit.point;
                    hitNormal = hit.normal;
                    break;
                }

                arc.Add(next);
                position = next;
            }

            EnsureLine();
            int first = 0;
            while (first < arc.Count - 1 && (arc[first] - cam.position).sqrMagnitude < DrawFrom * DrawFrom)
            {
                first++;
            }

            line.positionCount = arc.Count - first;
            for (int i = first; i < arc.Count; i++)
            {
                line.SetPosition(i - first, arc[i]);
            }

            line.enabled = arc.Count - first >= 2;

            marker.enabled = arcHit;
            if (arcHit)
            {
                Vector3 up = hitNormal.normalized;
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 other = Vector3.Cross(up, side);
                for (int i = 0; i < MarkerSteps; i++)
                {
                    float a = i * Mathf.PI * 2f / MarkerSteps;
                    marker.SetPosition(i, hitPoint + up * 0.02f + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * MarkerRadius);
                }
            }
        }

        private void EnsureLine()
        {
            if (line != null)
            {
                return;
            }

            if (dashMaterial == null)
            {
                // Two lit texels and two dark ones, repeated along the line: a dotted trail.
                Texture2D dashes = new Texture2D(4, 1, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Point
                };
                dashes.SetPixels(new[] { Color.white, Color.white, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f) });
                dashes.Apply();
                dashMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = dashes };
                dashMaterial.mainTextureScale = new Vector2(6f, 1f);
            }

            int layer = GrayboxLayers.FirstViewmodel + Rig.Id;
            GameObject obj = new GameObject("ThrowArc");
            obj.transform.SetParent(transform, false);
            obj.layer = layer;
            line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.035f;
            line.textureMode = LineTextureMode.Tile;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sharedMaterial = dashMaterial;
            line.startColor = new Color(1f, 1f, 1f, 0.9f);
            line.endColor = new Color(1f, 1f, 1f, 0.5f);

            GameObject ring = new GameObject("ThrowMarker");
            ring.transform.SetParent(transform, false);
            ring.layer = layer;
            marker = ring.AddComponent<LineRenderer>();
            marker.useWorldSpace = true;
            marker.loop = true;
            marker.positionCount = MarkerSteps;
            marker.widthMultiplier = 0.03f;
            marker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker.receiveShadows = false;
            marker.material = new Material(Shader.Find("Sprites/Default"));
            marker.startColor = marker.endColor = new Color(1f, 1f, 1f, 0.9f);
            marker.enabled = false;
        }
    }
}
