using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum PlayerView { FirstPerson, God, Spectate }

    /// <summary>One player's body, state and camera. Out and escaped players stop affecting the world.</summary>
    public class PlayerRig : MonoBehaviour, IImpactReceiver
    {
        public int Id;
        /// <summary>True for the autonomous third-person AI companion survivor (single-player only; excluded from human player count/HUD/defeat rules).</summary>
        public bool IsAiCompanion;
        public PlayerController Controller;
        public PlayerHealth Health;
        public PlayerPressure Pressure;
        public PlayerStamina Stamina;
        public PlayerPeek Peek;

        /// <summary>How long the injection shows (s). A look only: the injector works the moment it is used (the user's OK, 2026-11-07), and the body may walk meanwhile.</summary>
        public const float InjectSeconds = 0.8f;

        private float injectStartedAt = -10f;

        /// <summary>The injector being shown, after it has left the belt.</summary>
        public PickupType InjectedItem { get; private set; }

        public bool IsInjecting => Time.time - injectStartedAt < InjectSeconds;

        /// <summary>How far through the injection the look is (0 to 1).</summary>
        public float InjectProgress => Mathf.Clamp01((Time.time - injectStartedAt) / InjectSeconds);

        private void BeginInjectionLook(PickupType item)
        {
            InjectedItem = item;
            injectStartedAt = Time.time;
            GrayboxAudio.Instance?.PlaySmokeHiss();
        }
        public PlayerGrab Grab;
        public StatusDisplay Readout;
        public Camera Camera;

        /// <summary>Draws this player's hands and throw arc over the world (child of <see cref="Camera"/>).</summary>
        public ViewmodelCamera Viewmodel;

        /// <summary>This player's full-body look; null when no survivor model is assigned (the capsule look stays).</summary>
        public PlayerBodyView BodyView;
        public RetroIndustrialCameraEffect PostProcess;
        public CrtScreen Screen;
        public RoomMap Map;
        public Vector3 Spawn;

        /// <summary>What other players see of this player (the whole body, or the capsule marker); hidden once out or escaped. Null for a lone player.</summary>
        public GameObject Body;

        /// <summary>Map camera shown in this player's half once they are out or escaped. Only exists with two players.</summary>
        public MapView GodView;

        /// <summary>Looks through the teammate's eyes while spectating.</summary>
        public Camera SpectateCamera;

        public PlayerInventory Inventory { get; } = new PlayerInventory();
        public Core.PickupType LastAcquiredItem { get; set; } = Core.PickupType.None;
        public float LastAcquiredTime { get; set; } = -999f;
        public PickupItem NearbyPickup { get; set; }
        public int HairpinCount { get; set; } = 0;

        /// <summary>Injuries this player started the current floor with (only on difficulties that carry them over).</summary>
        public System.Collections.Generic.List<InjuryRecord> CarriedInjuries { get; set; } = new System.Collections.Generic.List<InjuryRecord>();
        public bool HasLockpickKit => Inventory != null && Inventory.Slot == Core.PickupType.LockpickKit;
        public TacticalFlashlight Flashlight { get; private set; }

        private void Start()
        {
            if (IsAiCompanion)
            {
                return;
            }

            if (Flashlight == null)
            {
                Flashlight = gameObject.AddComponent<TacticalFlashlight>();
                Flashlight.Setup(this, Camera);
            }

            // The observer listens for F3 in its own Update, so it has to exist before the first press (its camera is made on first use).
            _ = Observer;
        }

        public PlayerView View { get; private set; }

        public PlayerStatus Status { get; private set; }
        public bool IsActive => Status == PlayerStatus.Alive;

        /// <summary>Taken out by a failed grab: the body stays and collapses where it stood instead of vanishing, until the round is reset.</summary>
        public bool KeepBodyWhenOut { get; set; }

        /// <summary>
        /// Watching an oni through the observe camera (development tool, one player). The player is still in the round but out of play:
        /// frozen, off the doors, no collider, not a target for any oni, no room pressure or damage (see <see cref="OniObserver"/>).
        /// </summary>
        public bool Observing { get; private set; }

        /// <summary>Alive and in the maze: what the onis, pickups, exits and doors react to. False while out, escaped or observing.</summary>
        public bool IsInPlay => IsActive && !Observing;

        private OniObserver observer;

        /// <summary>The observe camera of this player (the component is added in Start; its camera is made on first use).</summary>
        public OniObserver Observer => observer != null ? observer : (observer = GetComponent<OniObserver>() ?? gameObject.AddComponent<OniObserver>());

        /// <summary>Takes the player out of play for the observe camera, or puts them back exactly where and how they were.</summary>
        internal void SetObserving(bool on)
        {
            if (on == Observing || (on && !IsActive))
            {
                return;
            }

            Observing = on;
            if (on)
            {
                ThrowAim.Cancel();
                Grip.Release();
                Controller.Climb.Cancel();
                Gel.Cancel();
                if (Peek != null)
                {
                    Peek.Tick(false);
                }

                Controller.Frozen = true;
                Controller.SetBodyActive(false);
                if (Map != null)
                {
                    Map.RemoveDoorBody(Controller);
                }
            }
            else if (IsActive)
            {
                Controller.Frozen = false;
                Controller.SetBodyActive(true);
                if (Map != null)
                {
                    Map.AddDoorBody(Controller);
                }
            }
        }

        private static readonly ImpactTuning PropImpact = new ImpactTuning();
        private static readonly DamageTuning PropDamage = new DamageTuning();

        /// <summary>
        /// A moving prop hits this player (momentum = its mass times its own speed toward them). Graze and Hit hurt and
        /// stagger; a hard one knocks the player down. Ignored while held, down or out.
        /// </summary>
        public void TakeImpact(float momentum, Vector3 direction, string source)
        {
            if (!IsInPlay || (Grab != null && Grab.IsBusy))
            {
                return;
            }

            ImpactGrade grade = ImpactRules.Grade(momentum, PropImpact);
            if (grade == ImpactGrade.None)
            {
                return;
            }

            DamageEvent blow = DamageEvent.FromContact(ImpactRules.TierFor(grade), momentum, source, PropDamage);
            if (grade == ImpactGrade.Knockdown && Grab != null)
            {
                Grab.KnockDownByImpact(blow, direction);
                return;
            }

            Health.Apply(blow);
            if (!IsActive)
            {
                return;
            }

            Controller.Stagger(0.4f, 0.5f);
            if (grade == ImpactGrade.Hit)
            {
                Controller.Jolt(0.8f, 0.6f);
            }
        }

        /// <summary>
        /// A breaching charge went off <paramref name="distance"/> from this player (<see cref="BlastRules"/>): the tier it stands in sets the harm
        /// (a hit hurts and staggers, a tackle or a slam knocks down) and the same impulse pushes the body. Ignored while held, down or out.
        /// </summary>
        public void TakeBlast(float distance, float radius, Vector3 direction, string source)
        {
            if (!IsInPlay || (Grab != null && Grab.IsBusy))
            {
                return;
            }

            DamageEvent blow = BlastRules.Blow(distance, radius, source);
            if (blow.Tier == DamageTier.Fixed)
            {
                return;
            }

            Controller.TakeImpulse(direction.normalized * blow.Momentum, null);
            if (blow.CanKnockDown && Grab != null)
            {
                Grab.KnockDownByImpact(blow, direction);
                return;
            }

            Health.Apply(blow);
            if (!IsActive)
            {
                return;
            }

            Controller.Stagger(0.4f, 0.5f);
            Controller.Jolt(0.8f, 0.6f);
        }

        private PlayerRig spectating;

        public void SetOut() => Retire(PlayerStatus.Out);

        public void SetEscaped() => Retire(PlayerStatus.Escaped);

        private void Retire(PlayerStatus status)
        {
            if (!IsActive)
            {
                return;
            }

            if (Observing)
            {
                Observer.Stop();
            }

            Status = status;
            ThrowAim.Cancel();
            Grip.Release();
            Controller.Climb.Cancel();
            Gel.Cancel();
            bool alreadyDown = Grab != null && Grab.IsKnockedDown;
            bool fell = Controller.PhysicalPosition.y < AbyssRules.FallY;
            Vector3 fallVelocity = Controller.Rigid != null ? Controller.Rigid.linearVelocity : Vector3.zero;
            Grab?.Clear();
            if (Peek != null)
            {
                Peek.Tick(false);
            }

            Pressure.ResetAll();
            Pressure.enabled = false;
            Controller.Frozen = true;
            Controller.SetBodyActive(false);
            if (KeepBodyWhenOut && BodyView != null)
            {
                BodyView.PlayCollapse();
            }
            else if (status == PlayerStatus.Out && BodyView != null && GrayboxGame.Instance != null && (GrayboxGame.Instance.Players.Count > 1 || IsAiCompanion))
            {
                // A teammate is watching: nobody vanishes on the spot. Alone nobody sees the body, and a clip falling forward would take it through the toppling eyes.
                KeepBodyWhenOut = true;
                if (fell)
                {
                    BodyView.KeepFalling(fallVelocity);
                }
                else
                {
                    BodyView.DieOnFloor(alreadyDown);
                }
            }
            else if (Body != null)
            {
                Body.SetActive(false);
            }

            if (Map != null)
            {
                Map.RemoveDoorBody(Controller);
            }

            EnterGodView();
        }

        /// <summary>Out or escaped players switch between the god-view map and watching the teammate.</summary>
        public void ToggleView()
        {
            if (IsActive || GodView == null)
            {
                return;
            }

            if (View == PlayerView.God)
            {
                PlayerRig other = FirstOtherActive();
                if (other == null)
                {
                    return;
                }

                spectating = other;
                SpectateCamera.transform.SetParent(other.Camera.transform, false);
                SpectateCamera.transform.localPosition = Vector3.zero;
                SpectateCamera.transform.localRotation = Quaternion.identity;
                GodView.Camera.enabled = false;
                SpectateCamera.enabled = true;
                View = PlayerView.Spectate;
            }
            else
            {
                EnterGodView();
            }
        }

        private void EnterGodView()
        {
            if (GodView == null)
            {
                return;
            }

            Camera.enabled = false;
            SpectateCamera.enabled = false;
            spectating = null;
            GodView.Camera.enabled = true;
            View = PlayerView.God;
        }

        /// <summary>Every camera of this player off, e.g. while the full-screen map is shown.</summary>
        public void HideCameras()
        {
            Camera.enabled = false;
            if (GodView != null)
            {
                GodView.Camera.enabled = false;
                SpectateCamera.enabled = false;
            }
        }

        /// <summary>Back inside the maze (or, if out or escaped, on the map).</summary>
        public void ShowFirstPerson()
        {
            if (IsActive)
            {
                ExitToFirstPerson();
            }
            else
            {
                EnterGodView();
            }
        }

        private void ExitToFirstPerson()
        {
            if (GodView != null)
            {
                GodView.Camera.enabled = false;
                SpectateCamera.enabled = false;
                SpectateCamera.transform.SetParent(null, false);
            }

            spectating = null;
            if (Camera != null)
            {
                Camera.enabled = !IsAiCompanion;
            }
            View = PlayerView.FirstPerson;
        }

        private PlayerRig FirstOtherActive()
        {
            if (GrayboxGame.Instance == null)
            {
                return null;
            }

            foreach (PlayerRig rig in GrayboxGame.Instance.Players)
            {
                if (rig != this && rig.IsActive)
                {
                    return rig;
                }
            }

            return null;
        }

        private void Update()
        {
            if (IsActive || GodView == null)
            {
                return;
            }

            if (View == PlayerView.Spectate && (spectating == null || !spectating.IsActive))
            {
                EnterGodView();
            }

            if (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused)
            {
                return;
            }

            PadSlotInput pad = Controller.InputSource as PadSlotInput;
            bool toggle = Id == 0 ? Input.GetKeyDown(KeyCode.Tab) : pad != null && pad.ToggleViewPressed();
            if (toggle)
            {
                ToggleView();
            }

            if (View != PlayerView.God)
            {
                return;
            }

            PlayerInputFrame look = Controller.InputSource.Read();
            GodView.Rotate(Id == 0 ? 0f : look.LookX * 2f);
            GodView.Zoom(Id == 0 ? Input.mouseScrollDelta.y * 0.1f : look.LookY * 0.02f);
        }

        public void ResetForRound()
        {
            injectStartedAt = -10f;
            if (Observing)
            {
                Observer.Stop();
            }

            Status = PlayerStatus.Alive;
            ThrowAim.Cancel();
            Grip.Release();
            Controller.Climb.Cancel();
            Gel.Cancel();
            Controller.Frozen = false;
            Controller.SetBodyActive(true);
            Pressure.enabled = true;
            Pressure.ResetAll();
            Grab?.Clear();
            Health.ResetHealth();
            Stamina.ResetStamina();
            HairpinCount = 0;
            Flashlight?.ResetCharges();
            if (Body != null)
            {
                Body.SetActive(true);
            }

            if (KeepBodyWhenOut && BodyView != null)
            {
                BodyView.ClearCollapse();
            }

            KeepBodyWhenOut = false;

            if (Map != null)
            {
                Map.AddDoorBody(Controller);
            }

            Controller.Teleport(Spawn);
            transform.rotation = Quaternion.identity;
            PlayerCameraBob bob = GetComponent<PlayerCameraBob>();
            if (bob != null)
            {
                bob.ResetBob();
            }

            ExitToFirstPerson();
        }

        /// <summary>Items that are aimed and thrown instead of taking effect on the press.</summary>
        public static bool IsThrowable(Core.PickupType item)
        {
            return item == Core.PickupType.DecoyBeacon || item == Core.PickupType.SmokeGrenade;
        }

        private ThrowAim throwAim;
        private PropGrip grip;

        /// <summary>The prop this player holds on to (push, drag or carry).</summary>
        public PropGrip Grip => grip != null ? grip : (grip = GetComponent<PropGrip>() ?? gameObject.AddComponent<PropGrip>());

        private WallKick kick;

        /// <summary>Kicks a cracked wall down while the peek key is held and no door is in reach (D-082).</summary>
        public WallKick Kick => kick != null ? kick : (kick = GetComponent<WallKick>() ?? gameObject.AddComponent<WallKick>());

        private GelPlacer gel;

        /// <summary>Sticks a breach gel on a cracked wall: the squat, the press and the ring (the user's pick, 2026-11-08).</summary>
        public GelPlacer Gel => gel != null ? gel : (gel = GetComponent<GelPlacer>() ?? gameObject.AddComponent<GelPlacer>());

        public ThrowAim ThrowAim => throwAim != null ? throwAim : (throwAim = GetComponent<ThrowAim>() ?? gameObject.AddComponent<ThrowAim>());
        public float LastThrowTime { get; private set; } = -999f;
        public float LastJamDoorTime { get; private set; } = -999f;

        /// <summary>
        /// One frame of the use button. A throwable is aimed while it is held and thrown on release (a quick press throws at once);
        /// everything else, and anything used while an oni has hold, takes effect on the press.
        /// </summary>
        public void TickUseItem(bool pressed, bool held)
        {
            bool busy = Grab != null && Grab.IsBusy;
            bool canAim = IsActive && !busy && Inventory != null && IsThrowable(Inventory.Slot);
            if (canAim || ThrowAim.IsAiming)
            {
                ThrowAim.Tick(pressed, held, canAim);
            }
            else if (IsActive && !busy && Flashlight != null && Inventory != null && Inventory.Slot == Core.PickupType.TacticalFlashlight)
            {
                // The torch has its own button: a tap switches the lamp, a hold flashes the strobe (B-037, the user's pick, 2026-11-09).
                Flashlight.TickButton(pressed, held, Time.deltaTime);
            }
            else if (pressed)
            {
                UseTacticalItem();
            }
        }

        /// <summary>The strobe from the button: a charge is spent, and the torch is used up with the last one. True when it flashed.</summary>
        public bool StrobeFlashlight()
        {
            if (!SpendStrobe())
            {
                return false;
            }

            if (GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Stats.AddItemUsed();
            }

            return true;
        }

        private bool SpendStrobe()
        {
            if (Flashlight == null)
            {
                return false;
            }

            bool strobed = Flashlight.TryStrobe();
            if (strobed && Flashlight.BatteryCharges <= 0)
            {
                Inventory.Use();
            }

            return strobed;
        }

        /// <summary>Spends the selected throwable and launches it at this velocity from just ahead of the eyes.</summary>
        public void Throw(Vector3 velocity)
        {
            if (!IsActive || Inventory == null || !IsThrowable(Inventory.Slot))
            {
                return;
            }

            ThrownPayload payload = Inventory.Slot == Core.PickupType.SmokeGrenade ? ThrownPayload.Smoke : ThrownPayload.Decoy;
            Inventory.Use();
            LastThrowTime = Time.time;
            Vector3 camPos = Camera != null ? Camera.transform.position : (transform.position + Vector3.up * 1.5f);
            Vector3 dir = velocity.sqrMagnitude > 0f ? velocity.normalized : transform.forward;
            ThrowableCanister.Launch(camPos + dir * 0.4f, velocity, Map, payload, transform);
            if (GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Stats.AddItemUsed();
            }
        }

        public void UseTacticalItem()
        {
            if (!IsActive || Inventory == null || !Inventory.HasItem)
            {
                return;
            }

            // Held by an oni, an item is only good for breaking the grip; lying knocked down, nothing is.
            if (Grab != null && Grab.IsBusy)
            {
                if (Grab.IsHolding)
                {
                    Grab.TryItemEscape();
                }

                return;
            }

            ActivateItem();
        }

        /// <summary>Uses the item whose data says it breaks a grip. False (and nothing consumed) when it did not take effect.</summary>
        public bool TryUseCaptureItem()
        {
            return Inventory != null && Inventory.HasItem && ActivateItem();
        }

        /// <summary>Runs the selected item's effect. True when it took effect (and was spent where it is spent).</summary>
        private bool ActivateItem()
        {
            PickupType item = Inventory.Slot;
            bool used = true;
            switch (item)
            {
                case PickupType.MedicalInjector:
                    BeginInjectionLook(PickupType.MedicalInjector);
                    Inventory.Use();
                    if (Stamina != null)
                    {
                        Stamina.Modifiers.RemoveByTag(Injuries.Tag);
                        Stamina.Pool?.Restore(50f);
                    }
                    if (Health != null)
                    {
                        Health.Heal(ItemTuning.MedicalInjectorHeal);
                    }
                    break;

                case PickupType.AdrenalineShot:
                    BeginInjectionLook(PickupType.AdrenalineShot);
                    Inventory.Use();
                    if (Stamina != null)
                    {
                        Stamina.Modifiers.Add(new Modifier
                        {
                            Stat = StatId.MoveSpeed,
                            Multiplier = 1.25f,
                            Source = "Adrenaline",
                            Tag = "Adrenaline"
                        });
                        if (Stamina.Pool != null)
                        {
                            Stamina.Pool.Restore(Stamina.Pool.Max);
                        }
                        StartCoroutine(ExpireAdrenaline(8f));
                    }
                    break;

                case PickupType.DecoyBeacon:
                    // Normally thrown through ThrowAim; here only a plain throw is left (no used-item count: the tail below adds it).
                    Inventory.Use();
                    {
                        Vector3 camPos = Camera != null ? Camera.transform.position : (transform.position + Vector3.up * 1.5f);
                        Vector3 camFwd = Camera != null ? Camera.transform.forward : transform.forward;
                        Vector3 vel = camFwd * 13f + Vector3.up * 3.2f + (Controller != null ? Controller.PlanarVelocity : Vector3.zero);
                        ThrowableCanister.Launch(camPos + camFwd * 0.4f, vel, Map, ThrownPayload.Decoy, transform);
                    }
                    break;

                case PickupType.SmokeGrenade:
                    // Only reached held by an oni: the canister bursts at the feet to break the grip.
                    Inventory.Use();
                    {
                        Vector3 spawnPos = transform.position + transform.forward * 1.2f + Vector3.up * 0.4f;
                        SmokeCloud.Create(spawnPos);
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlaySmokeHiss();
                        }
                    }
                    break;

                case PickupType.DoorJammer:
                    used = false;
                    if (Peek != null)
                    {
                        Door door = Peek.FindDoor();
                        if (door != null && door.IsClosed && !door.IsBarricaded)
                        {
                            Inventory.Use();
                            used = true;
                            LastJamDoorTime = Time.time;
                            door.InstallBarricade(3);
                            if (GrayboxAudio.Instance != null)
                            {
                                GrayboxAudio.Instance.PlayDoorBarricade();
                            }
                        }
                    }
                    break;

                case PickupType.BreachGel:
                    // Only a cracked wall within an arm's reach, the body facing it within 30 degrees, takes it; anywhere else it stays in the hand. The item
                    // leaves the belt at the press, a moment into the squat (GelPlacer), so it is not counted as used here.
                    used = false;
                    Gel.TryBegin();
                    break;

                case PickupType.TacticalFlashlight:
                    // Only reached to break a grip (the button has its own route, TickUseItem): the torch flashes in the face that holds it.
                    used = SpendStrobe();
                    break;

                case PickupType.LayoutScanner:
                    used = GrayboxGame.Instance != null && GrayboxGame.Instance.ToggleLayoutScan(this);
                    break;

                default:
                    used = false;
                    break;
            }

            if (used && GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Stats.AddItemUsed();
            }

            return used;
        }

        private System.Collections.IEnumerator ExpireAdrenaline(float duration)
        {
            yield return new WaitForSeconds(duration);
            if (Stamina != null)
            {
                Stamina.Modifiers.RemoveByTag("Adrenaline");
            }
        }
    }
}
