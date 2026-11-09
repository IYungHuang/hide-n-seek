using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A development tool for single player: F3 swaps the player's eyes for a third-person camera that follows an oni, to watch its
    /// animation (walk, side step, head turn, legs at walls). F3 again goes to the next oni, and after the last one back to the
    /// player's own eyes. While watching, the player is out of play (<see cref="PlayerRig.Observing"/>): frozen, no collider, not a
    /// target for any oni, no room pressure; the onis patrol as if the player were elsewhere.
    /// The camera orbits the oni's chest (mouse turns it, wheel zooms) and is kept out of walls by a sphere cast.
    /// </summary>
    public sealed class OniObserver : MonoBehaviour
    {
        public const float MinDistance = 1.5f;
        public const float MaxDistance = 10f;
        public const float DefaultDistance = 4f;
        public const float MinPitch = 2f;
        public const float MaxPitch = 80f;
        public const float DefaultPitch = 18f;

        /// <summary>Radius of the ball that must fit between the oni and the camera.</summary>
        public const float ClearRadius = 0.25f;

        /// <summary>How far short of a wall the camera stops (metres).</summary>
        public const float WallMargin = 0.05f;

        /// <summary>Metres the camera keeps beyond the watched oni's widest reach before it rises over it instead of closing in.</summary>
        public const float BodyMargin = 0.4f;

        /// <summary>The pitch shown this frame: <see cref="Pitch"/>, or higher where walls would have put the camera inside the oni.</summary>
        public float ShownPitch { get; private set; }

        private PlayerRig rig;
        private Camera observeCamera;
        private AudioListener ownListener;
        private AudioListener observeListener;

        /// <summary>The oni being watched, or null while the player looks through their own eyes.</summary>
        public OniController Target { get; private set; }

        public bool IsObserving => Target != null;

        /// <summary>Index of the watched oni in <see cref="GrayboxGame.Onis"/> (-1 = the player's own eyes).</summary>
        public int TargetIndex { get; private set; } = -1;

        public Camera Camera => observeCamera;

        /// <summary>Turn of the camera around the oni (degrees, world yaw of the line from the oni to the camera's view direction).</summary>
        public float Yaw { get; private set; }

        /// <summary>Height of the camera above the oni's chest as an angle (degrees).</summary>
        public float Pitch { get; private set; } = DefaultPitch;

        public float Distance { get; private set; } = DefaultDistance;

        /// <summary>What the camera wants before walls shorten it, and what it got.</summary>
        public float ShownDistance { get; private set; }

        public float MouseSensitivity = 2f;

        /// <summary>
        /// 0 = the view turns only with the mouse. Above 0 the view swings round behind the watched oni, closing the angle with this
        /// time constant (seconds), as a person following it with the mouse would; used to record a walk unattended.
        /// </summary>
        public float AutoYawSeconds;

        /// <summary>Sets the orbit (degrees, degrees, metres), held within its limits.</summary>
        public void SetView(float yaw, float pitch, float distance)
        {
            Yaw = yaw;
            Pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            Distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        }

        private void Awake()
        {
            rig = GetComponent<PlayerRig>();
        }

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        /// <summary>The key the HUD names.</summary>
        public static string KeyName => "F3";

        /// <summary>The line the HUD shows while watching (only glyphs the terminal font has).</summary>
        public string Label
        {
            get
            {
                if (Target == null)
                {
                    return string.Empty;
                }

                GrayboxGame game = GrayboxGame.Instance;
                int count = game != null ? game.Onis.Count : 1;
                return "OBSERVE " + (TargetIndex + 1) + "/" + count + " · " + Target.Archetype.ToString().ToUpperInvariant();
            }
        }

        /// <summary>Whether F3 may be used right now: one player, the maze running, the player in play and not held.</summary>
        public bool CanObserve
        {
            get
            {
                GrayboxGame game = GrayboxGame.Instance;
                PlayerRig r = Rig;
                if (game == null || r == null || game.Players.Count != 1 || !game.IsSimulationRunning)
                {
                    return false;
                }

                if (IsObserving)
                {
                    return true;
                }

                return r.IsActive && (r.Grab == null || !r.Grab.IsBusy) && r.View == PlayerView.FirstPerson;
            }
        }

        private static bool Usable(OniController oni) => oni != null && oni.gameObject.activeInHierarchy;

        /// <summary>
        /// F3: own eyes, then each active oni in turn, then own eyes again. Returns false (and changes nothing) when it is not allowed
        /// right now or there is no oni to watch.
        /// </summary>
        public bool Cycle()
        {
            if (!CanObserve)
            {
                return false;
            }

            IReadOnlyList<OniController> onis = GrayboxGame.Instance.Onis;
            for (int i = TargetIndex + 1; i < onis.Count; i++)
            {
                if (Usable(onis[i]))
                {
                    Watch(i);
                    return true;
                }
            }

            if (!IsObserving)
            {
                return false;
            }

            Stop();
            return true;
        }

        private void Watch(int index)
        {
            GrayboxGame game = GrayboxGame.Instance;
            bool first = !IsObserving;
            TargetIndex = index;
            Target = game.Onis[index];
            if (first)
            {
                Rig.SetObserving(true);
                EnsureCamera();
                SwapToObserveCamera();
                Pitch = DefaultPitch;
                Distance = DefaultDistance;
            }

            Yaw = Target.transform.eulerAngles.y;
            Follow(true);
        }

        /// <summary>Back to the player's own eyes; everything the player was is as it was.</summary>
        public void Stop()
        {
            if (!IsObserving)
            {
                return;
            }

            Target = null;
            TargetIndex = -1;
            if (observeCamera != null)
            {
                observeCamera.enabled = false;
            }

            if (observeListener != null)
            {
                observeListener.enabled = false;
            }

            PlayerRig r = Rig;
            r.SetObserving(false);
            if (r.Camera != null)
            {
                r.Camera.enabled = r.IsActive;
            }

            if (ownListener != null)
            {
                ownListener.enabled = true;
            }
        }

        private void EnsureCamera()
        {
            if (observeCamera != null)
            {
                return;
            }

            Camera main = Rig.Camera;
            GameObject obj = new GameObject("ObserveCamera");
            obj.transform.SetParent(null, false);
            observeCamera = obj.AddComponent<Camera>();
            observeCamera.nearClipPlane = main.nearClipPlane;
            observeCamera.farClipPlane = main.farClipPlane;
            observeCamera.fieldOfView = main.fieldOfView;
            observeCamera.clearFlags = main.clearFlags;
            observeCamera.backgroundColor = main.backgroundColor;
            observeCamera.allowHDR = main.allowHDR;
            observeCamera.allowMSAA = main.allowMSAA;
            observeCamera.depth = main.depth;
            observeCamera.rect = main.rect;
            observeCamera.cullingMask = MaskFor(main.cullingMask);
            observeCamera.enabled = false;
            observeListener = obj.AddComponent<AudioListener>();
            observeListener.enabled = false;

            // The same CRT look and the same tube as the player's own screen (ticked once, by the main camera's effect).
            RetroIndustrialCameraEffect effect = obj.AddComponent<RetroIndustrialCameraEffect>();
            effect.Screen = Rig.Screen;
            effect.TicksScreen = false;
            effect.Setup(Rig);
        }

        /// <summary>What the observe camera draws: the real world and the oni's whole body, never the player's first-person-only layers or the map walls.</summary>
        public static int MaskFor(int mainMask)
        {
            int hidden = (1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.Ceiling);
            for (int i = 0; i < 2; i++)
            {
                hidden |= 1 << (GrayboxLayers.FirstViewmodel + i);
                hidden |= 1 << (GrayboxLayers.SelfBody + i);
                hidden |= 1 << (GrayboxLayers.SelfHands + i);
            }

            return mainMask & ~hidden;
        }

        private void SwapToObserveCamera()
        {
            if (Rig.Camera != null)
            {
                Rig.Camera.enabled = false;
                ownListener = Rig.Camera.GetComponent<AudioListener>();
            }

            if (ownListener != null)
            {
                ownListener.enabled = false;
            }

            observeCamera.enabled = true;
            if (observeListener != null)
            {
                observeListener.enabled = true;
            }
        }

        /// <summary>Mouse turn (degrees of yaw and pitch, already scaled by the caller if wanted).</summary>
        public void Look(float yawDegrees, float pitchDegrees)
        {
            Yaw = Mathf.Repeat(Yaw + yawDegrees, 360f);
            Pitch = Mathf.Clamp(Pitch + pitchDegrees, MinPitch, MaxPitch);
        }

        /// <summary>Wheel: positive comes closer. A tenth of the distance a notch.</summary>
        public void Zoom(float notches)
        {
            Distance = Mathf.Clamp(Distance * (1f - 0.1f * notches), MinDistance, MaxDistance);
        }

        private void Update()
        {
            if (!IsObserving)
            {
                if (Input.GetKeyDown(KeyCode.F3))
                {
                    Cycle();
                }

                return;
            }

            GrayboxGame game = GrayboxGame.Instance;
            // The tool ends with the play it belongs to: a floor over, a new round, a gone oni.
            if (game == null || game.Flow.Phase != Core.MatchPhase.Playing || game.RoundOver || !Rig.IsActive ||
                !Usable(Target))
            {
                Stop();
                return;
            }

            if (game.IsPaused)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.F3))
            {
                Cycle();
                if (!IsObserving)
                {
                    return;
                }
            }

            Look(Input.GetAxis("Mouse X") * MouseSensitivity, -Input.GetAxis("Mouse Y") * MouseSensitivity);
            Zoom(Input.mouseScrollDelta.y);
        }

        private void LateUpdate()
        {
            if (IsObserving)
            {
                Follow(false);
            }
        }

        /// <summary>The point the camera looks at: the watched oni's chest.</summary>
        public Vector3 Anchor
        {
            get
            {
                // The oni's pivot is the centre of its body, so the feet are half the current height below it.
                OniController oni = Target;
                Vector3 feet = oni.transform.position - Vector3.up * (oni.CurrentHeight * 0.5f);
                return feet + Vector3.up * (oni.Body.ChestHeight * oni.Body.Scale(oni.CurrentHeight));
            }
        }

        private static readonly RaycastHit[] castHits = new RaycastHit[16];

        /// <summary>Puts the camera behind and above the oni, as far as the walls allow.</summary>
        public void Follow(bool snap)
        {
            if (!IsObserving || observeCamera == null)
            {
                return;
            }

            if (AutoYawSeconds > 0f && !snap)
            {
                Yaw = Mathf.LerpAngle(Yaw, Target.transform.eulerAngles.y, 1f - Mathf.Exp(-Time.deltaTime / AutoYawSeconds));
            }

            Vector3 anchor = Anchor;
            // Walls may pull the camera in. Short of the oni's own body it would end inside it (a screen of red armour), so the
            // camera rises instead, over the oni's head, 5 degrees at a time, until the boom clears the body (or it is looking down
            // from MaxPitch); the pitch the viewer chose is kept for when there is room again.
            float clear = Mathf.Max(Target.Body.Radius, Target.Body.ArmourReach, Target.Body.ClearanceRadius(0f, float.MaxValue)) + ClearRadius + BodyMargin;
            float pitch = Pitch;
            Quaternion look = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 back = look * Vector3.back;
            float allowed = Allowed(anchor, back);
            float bestAllowed = allowed;
            float bestPitch = pitch;
            for (float p = Pitch + 5f; allowed < Mathf.Min(clear, Distance) && p <= MaxPitch + 1e-3f; p += 5f)
            {
                Vector3 b = Quaternion.Euler(p, Yaw, 0f) * Vector3.back;
                allowed = Allowed(anchor, b);
                if (allowed > bestAllowed)
                {
                    bestAllowed = allowed;
                    bestPitch = p;
                }
            }

            pitch = bestPitch;
            allowed = bestAllowed;
            look = Quaternion.Euler(pitch, Yaw, 0f);
            back = look * Vector3.back;
            ShownPitch = pitch;
            ShownDistance = allowed;
            Transform t = observeCamera.transform;
            t.position = anchor + back * allowed;
            t.rotation = look;
        }

        /// <summary>How far back along <paramref name="back"/> from the anchor the camera may stand before a wall (characters do not count).</summary>
        private float Allowed(Vector3 anchor, Vector3 back)
        {
            float allowed = Distance;
            int count = Physics.SphereCastNonAlloc(
                anchor, ClearRadius, back, castHits, Distance, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = castHits[i];
                // A ball that starts inside something reports distance 0; the ray below deals with those.
                if (hit.distance <= 0f || IsCharacter(hit.collider))
                {
                    continue;
                }

                allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - WallMargin));
            }

            count = Physics.RaycastNonAlloc(anchor, back, castHits, Distance, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = castHits[i];
                if (IsCharacter(hit.collider))
                {
                    continue;
                }

                allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - WallMargin));
            }

            return allowed;
        }

        private static bool IsCharacter(Collider collider)
        {
            return collider.GetComponentInParent<OniController>() != null || collider.GetComponentInParent<PlayerRig>() != null;
        }

        private void OnDestroy()
        {
            if (observeCamera != null)
            {
                Destroy(observeCamera.gameObject);
            }
        }
    }
}
