using System.Collections.Generic;
using HideNSeek.Core;
using HideNSeek.Runtime;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runtime agent for one 12-floor ecology NPC (<see cref="EntityFaction.DivineDegraded"/> or
    /// <see cref="EntityFaction.DegradedPatient"/>). Owns the grounded 4K character prefab visual,
    /// safe Animator parameter driving, <see cref="EyeLookAtController"/> distance culling,
    /// 4 Hz distant AI throttling, and execution of <see cref="EcologyTargetDecision"/>.
    /// </summary>
    public sealed class EcologyEntityAgent : MonoBehaviour
    {
        public const float NearThinkIntervalSeconds = 0.10f;
        public const float BaseWalkSpeed = 1.65f;
        public const float BaseRunSpeed = 3.25f;
        public const float MeleeContactRange = 1.35f;
        public const float InfightingClashRange = 1.85f;
        public const float AttackCooldownSeconds = 2.0f;
        public const float ClashCooldownSeconds = 2.5f;
        public const float WarnCooldownSeconds = 12.0f;
        private const float RoomPatrolRadius = 2.4f;
        private const float TurnSharpness = 8.5f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int UseInjuredWalkHash = Animator.StringToHash("UseInjuredWalk");

        public int EntityId { get; private set; }
        public EcologyCharacterId CharacterId { get; private set; }
        public EntityFaction Faction { get; private set; }
        public EntityEcologyProfile Profile { get; private set; }
        public Room CurrentRoom { get; private set; }
        public Room HomeRoom { get; private set; }
        public EcologyTargetDecision LastDecision { get; private set; } = EcologyTargetDecision.Idle();
        public float CurrentNoiseLevel { get; private set; } = 0.05f;
        public bool IsAlive { get; private set; } = true;

        public bool IsInfighting => LastDecision.Kind == EcologyDecisionKind.InfightingClash;
        public int InfightingClashCount { get; private set; }
        public int WarnSurvivorCount { get; private set; }
        public int PlayerAttackCount { get; private set; }

        public bool IsDistantThrottled { get; private set; }
        public int RoomHopsFromPlayer { get; private set; }
        public float CurrentThinkInterval =>
            IsDistantThrottled ? EntityEcologyProfile.DistantThinkIntervalSeconds : NearThinkIntervalSeconds;
        public float LastThinkTime { get; private set; } = -999f;

        public GameObject VisualRoot { get; private set; }
        public EyeLookAtController EyeLookAt { get; private set; }
        public Animator CharacterAnimator { get; private set; }
        public bool UsesRealPrefab { get; private set; }

        private RoomMap roomMap;
        private DoorNoiseLog noiseLog;
        private Transform activeTargetTransform;
        private OniController activeTargetOni;
        private PlayerRig activeTargetPlayer;

        private bool hasSpeedParam;
        private bool hasUseInjuredWalkParam;
        private float currentPlanarSpeed;
        private float lastAttackTime = -999f;
        private float lastClashTime = -999f;
        private float lastWarnTime = -999f;
        private Vector3 patrolWaypoint;
        private float nextPatrolPickTime;
        private uint patrolRngState;

        public void Initialize(
            int entityId,
            EcologyCharacterId characterId,
            EntityFaction faction,
            EntityEcologyProfile profile,
            Room startRoom,
            RoomMap map,
            EcologyCharacterCatalog catalog = null)
        {
            EntityId = entityId;
            CharacterId = characterId;
            Faction = faction;
            Profile = profile;
            CurrentRoom = startRoom;
            HomeRoom = startRoom;
            roomMap = map;
            noiseLog = map != null ? map.NoiseLog : null;
            IsAlive = true;
            LastDecision = EcologyTargetDecision.Idle();
            LastThinkTime = -999f;
            patrolRngState = (uint)(entityId * 747796405 + 2891336453);

            if (startRoom != null)
            {
                Vector3 pos = transform.position;
                pos.y = startRoom.Center.y;
                transform.position = pos;
                patrolWaypoint = startRoom.Center;
            }

            BuildVisual(catalog ?? EcologyCharacterCatalog.Load());
        }

        private void BuildVisual(EcologyCharacterCatalog catalog)
        {
            if (VisualRoot != null)
            {
                Destroy(VisualRoot);
                VisualRoot = null;
            }

            GameObject prefab = catalog != null ? catalog.GetPrefab(CharacterId) : null;
            if (prefab != null)
            {
                // Preserve prefab.transform.localRotation per Neutral Parent Rule.
                VisualRoot = Instantiate(prefab, transform);
                VisualRoot.name = CharacterId + "_Visual";
                VisualRoot.transform.localPosition = Vector3.zero;
                VisualRoot.transform.localRotation = prefab.transform.localRotation;
                UsesRealPrefab = true;
            }
            else
            {
                VisualRoot = EcologyCharacterCatalog.CreateFallbackVisual(CharacterId, Faction, transform);
                UsesRealPrefab = false;
            }

            foreach (Collider col in VisualRoot.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            foreach (Transform t in VisualRoot.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = GrayboxLayers.Oni;
            }

            gameObject.layer = GrayboxLayers.Oni;
            EnsureVisualGrounded();

            CharacterAnimator = VisualRoot.GetComponentInChildren<Animator>(true);
            CacheAnimatorParameters();

            EyeLookAt = VisualRoot.GetComponentInChildren<EyeLookAtController>(true);
        }

        private void EnsureVisualGrounded()
        {
            if (VisualRoot == null)
            {
                return;
            }

            Renderer[] renderers = VisualRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
            {
                return;
            }

            bool hasBounds = false;
            float minY = float.MaxValue;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled)
                {
                    continue;
                }

                Bounds b = r.bounds;
                if (b.size.sqrMagnitude <= 0.0001f)
                {
                    continue;
                }

                if (b.min.y < minY)
                {
                    minY = b.min.y;
                    hasBounds = true;
                }
            }

            if (hasBounds)
            {
                float deltaY = transform.position.y - minY;
                if (Mathf.Abs(deltaY) > 0.04f && Mathf.Abs(deltaY) < 2.5f)
                {
                    VisualRoot.transform.localPosition += new Vector3(0f, deltaY, 0f);
                }
            }
        }

        private void CacheAnimatorParameters()
        {
            hasSpeedParam = false;
            hasUseInjuredWalkParam = false;

            if (CharacterAnimator == null || CharacterAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            CharacterAnimator.applyRootMotion = false;
            AnimatorControllerParameter[] parameters = CharacterAnimator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].nameHash == SpeedHash && parameters[i].type == AnimatorControllerParameterType.Float)
                {
                    hasSpeedParam = true;
                }
                else if (parameters[i].nameHash == UseInjuredWalkHash && parameters[i].type == AnimatorControllerParameterType.Bool)
                {
                    hasUseInjuredWalkParam = true;
                }
            }

            if (hasUseInjuredWalkParam && CharacterAnimator.isActiveAndEnabled)
            {
                CharacterAnimator.SetBool(UseInjuredWalkHash, Faction == EntityFaction.DegradedPatient);
            }
        }

        /// <summary>
        /// Updates distant-AI throttling (4 Hz when > 2 rooms from player) and toggles <see cref="EyeLookAtController"/>
        /// to keep skeletal/eye-tracking cost bounded across all 12 floors.
        /// </summary>
        public void SetPlayerRoomDistance(int hopDistance, Transform defaultLookTarget = null)
        {
            RoomHopsFromPlayer = hopDistance;
            IsDistantThrottled = hopDistance > EntityEcologyProfile.DistantRoomHopThreshold;

            if (EyeLookAt != null)
            {
                bool shouldEnable = !IsDistantThrottled;
                if (EyeLookAt.enabled != shouldEnable)
                {
                    EyeLookAt.enabled = shouldEnable;
                }

                if (shouldEnable)
                {
                    EyeLookAt.Target = activeTargetTransform != null ? activeTargetTransform : defaultLookTarget;
                }
            }
        }

        public void ApplyDecision(
            EcologyTargetDecision decision,
            Transform targetTransform = null,
            OniController targetOni = null,
            PlayerRig targetPlayer = null,
            DoorNoiseLog overrideNoiseLog = null)
        {
            LastDecision = decision;
            LastThinkTime = Time.time;
            activeTargetTransform = targetTransform;
            activeTargetOni = targetOni;
            activeTargetPlayer = targetPlayer;
            if (overrideNoiseLog != null)
            {
                noiseLog = overrideNoiseLog;
            }

            if (EyeLookAt != null && EyeLookAt.enabled && activeTargetTransform != null)
            {
                EyeLookAt.Target = activeTargetTransform;
            }

            switch (decision.Kind)
            {
                case EcologyDecisionKind.WarnSurvivor:
                    TryEmitChapelWarning();
                    CurrentNoiseLevel = 0.25f;
                    break;

                case EcologyDecisionKind.InfightingClash:
                    CurrentNoiseLevel = 0.85f;
                    TryExecuteInfightingClash();
                    break;

                case EcologyDecisionKind.ChaseAndAttack:
                    CurrentNoiseLevel = 0.65f;
                    TryExecutePlayerContact();
                    break;

                case EcologyDecisionKind.InvestigateSound:
                    CurrentNoiseLevel = 0.45f;
                    if (decision.IsSoundTriggered)
                    {
                        TryExecutePlayerContact();
                    }
                    break;

                case EcologyDecisionKind.Flee:
                    CurrentNoiseLevel = 0.35f;
                    break;

                case EcologyDecisionKind.StalkTrace:
                case EcologyDecisionKind.IdleOrPatrol:
                default:
                    CurrentNoiseLevel = 0.05f;
                    break;
            }
        }

        private void Update()
        {
            if (!IsAlive)
            {
                UpdateAnimator(0f);
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float speedScale = Profile.MoveSpeedScale > 0.05f ? Profile.MoveSpeedScale : 1f;
            Vector3 desiredMove = Vector3.zero;
            Vector3 desiredFacing = transform.forward;
            float moveSpeed = 0f;

            switch (LastDecision.Kind)
            {
                case EcologyDecisionKind.Flee:
                case EcologyDecisionKind.WarnSurvivor:
                {
                    Vector3 threat = new Vector3(LastDecision.TargetX, transform.position.y, LastDecision.TargetZ);
                    Vector3 away = ComputeFleeDirection(threat);
                    moveSpeed = BaseWalkSpeed * (LastDecision.Kind == EcologyDecisionKind.Flee ? 1.45f : 1.15f) * speedScale;
                    desiredMove = away * moveSpeed;
                    if (away.sqrMagnitude > 0.001f)
                    {
                        desiredFacing = away;
                    }
                    break;
                }

                case EcologyDecisionKind.StalkTrace:
                {
                    Vector3 targetPos = GetCurrentTargetPosition();
                    Vector3 toTarget = targetPos - transform.position;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    if (dist > 0.05f)
                    {
                        desiredFacing = toTarget / dist;
                        if (dist < 4.5f)
                        {
                            moveSpeed = BaseWalkSpeed * 0.75f * speedScale;
                            desiredMove = -desiredFacing * moveSpeed;
                        }
                        else if (dist > 8.0f)
                        {
                            moveSpeed = BaseWalkSpeed * 0.85f * speedScale;
                            desiredMove = desiredFacing * moveSpeed;
                        }
                    }
                    break;
                }

                case EcologyDecisionKind.InvestigateSound:
                {
                    Vector3 targetPos = GetCurrentTargetPosition();
                    Vector3 toTarget = targetPos - transform.position;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    if (dist > 0.6f)
                    {
                        desiredFacing = toTarget / dist;
                        moveSpeed = BaseWalkSpeed * 1.35f * speedScale;
                        desiredMove = desiredFacing * moveSpeed;
                    }
                    if (LastDecision.IsSoundTriggered && dist < MeleeContactRange)
                    {
                        TryExecutePlayerContact();
                    }
                    break;
                }

                case EcologyDecisionKind.ChaseAndAttack:
                {
                    Vector3 targetPos = GetCurrentTargetPosition();
                    Vector3 toTarget = targetPos - transform.position;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    if (dist > 0.65f)
                    {
                        desiredFacing = toTarget / dist;
                        moveSpeed = BaseRunSpeed * speedScale;
                        desiredMove = desiredFacing * moveSpeed;
                    }
                    if (dist < MeleeContactRange)
                    {
                        TryExecutePlayerContact();
                    }
                    break;
                }

                case EcologyDecisionKind.InfightingClash:
                {
                    Vector3 targetPos = GetCurrentTargetPosition();
                    Vector3 toTarget = targetPos - transform.position;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    if (dist > 0.85f)
                    {
                        desiredFacing = toTarget / dist;
                        moveSpeed = BaseRunSpeed * 1.1f * speedScale;
                        desiredMove = desiredFacing * moveSpeed;
                    }
                    else if (dist > 0.05f)
                    {
                        desiredFacing = toTarget / dist;
                    }

                    if (dist <= InfightingClashRange)
                    {
                        TryExecuteInfightingClash();
                    }
                    break;
                }

                case EcologyDecisionKind.IdleOrPatrol:
                default:
                {
                    UpdateRoomPatrol(ref desiredMove, ref desiredFacing, ref moveSpeed, speedScale);
                    break;
                }
            }

            float actualSpeed = ApplySafePlanarMove(desiredMove, dt);
            SmoothFace(desiredFacing, dt);
            currentPlanarSpeed = Mathf.Lerp(currentPlanarSpeed, actualSpeed, 1f - Mathf.Exp(-10f * dt));
            UpdateAnimator(currentPlanarSpeed);
        }

        private Vector3 GetCurrentTargetPosition()
        {
            if (activeTargetTransform != null)
            {
                Vector3 p = activeTargetTransform.position;
                p.y = transform.position.y;
                return p;
            }

            return new Vector3(LastDecision.TargetX, transform.position.y, LastDecision.TargetZ);
        }

        private Vector3 ComputeFleeDirection(Vector3 threat)
        {
            if (CurrentRoom != null && roomMap != null && roomMap.Layout != null)
            {
                RoomId currentId = RoomMap.ToId(CurrentRoom);
                Room bestNeighbor = null;
                float bestDistSqr = (CurrentRoom.Center - threat).sqrMagnitude;

                foreach (RoomId neighborId in roomMap.Layout.Neighbors(currentId))
                {
                    Room neighbor = roomMap.Get(neighborId);
                    if (neighbor == null)
                    {
                        continue;
                    }

                    float dSqr = (neighbor.Center - threat).sqrMagnitude;
                    if (dSqr > bestDistSqr)
                    {
                        bestDistSqr = dSqr;
                        bestNeighbor = neighbor;
                    }
                }

                if (bestNeighbor != null)
                {
                    Vector3 toNeighbor = bestNeighbor.Center - transform.position;
                    toNeighbor.y = 0f;
                    if (toNeighbor.sqrMagnitude > 0.04f)
                    {
                        return toNeighbor.normalized;
                    }
                }
            }

            Vector3 away = transform.position - threat;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f)
            {
                return away.normalized;
            }

            return transform.forward;
        }

        private void UpdateRoomPatrol(ref Vector3 desiredMove, ref Vector3 desiredFacing, ref float moveSpeed, float speedScale)
        {
            if (CurrentRoom == null)
            {
                return;
            }

            Vector3 toWp = patrolWaypoint - transform.position;
            toWp.y = 0f;
            if (toWp.sqrMagnitude < 0.25f || Time.time >= nextPatrolPickTime)
            {
                if (Time.time >= nextPatrolPickTime)
                {
                    float angle = NextRandom01() * Mathf.PI * 2f;
                    float dist = 0.6f + NextRandom01() * (RoomPatrolRadius - 0.6f);
                    patrolWaypoint = CurrentRoom.Center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                    nextPatrolPickTime = Time.time + 4.5f + NextRandom01() * 3.5f;
                }

                moveSpeed = 0f;
                desiredMove = Vector3.zero;
                return;
            }

            desiredFacing = toWp.normalized;
            moveSpeed = BaseWalkSpeed * 0.55f * speedScale;
            desiredMove = desiredFacing * moveSpeed;
        }

        private float ApplySafePlanarMove(Vector3 velocity, float dt)
        {
            float speed = velocity.magnitude;
            if (speed <= 0.001f)
            {
                return 0f;
            }

            Vector3 dir = velocity / speed;
            float step = speed * dt;

            // Prevent clipping through solid walls on GrayboxLayers.TallWall.
            Vector3 probeOrigin = transform.position + Vector3.up * 0.9f;
            int wallMask = 1 << GrayboxLayers.TallWall;
            if (Physics.Raycast(probeOrigin, dir, step + 0.45f, wallMask, QueryTriggerInteraction.Ignore))
            {
                return 0f;
            }

            Vector3 nextPos = transform.position + dir * step;
            if (roomMap != null)
            {
                Room nearest = roomMap.Nearest(nextPos);
                if (nearest != null)
                {
                    CurrentRoom = nearest;
                    nextPos.y = nearest.Center.y;
                }
            }

            transform.position = nextPos;
            return speed;
        }

        private void SmoothFace(Vector3 direction, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-TurnSharpness * dt));
        }

        private void UpdateAnimator(float speed)
        {
            if (CharacterAnimator == null || !CharacterAnimator.isActiveAndEnabled || CharacterAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            if (hasSpeedParam)
            {
                CharacterAnimator.SetFloat(SpeedHash, speed);
            }
        }

        private void TryEmitChapelWarning()
        {
            if (Time.time - lastWarnTime < WarnCooldownSeconds)
            {
                return;
            }

            lastWarnTime = Time.time;
            WarnSurvivorCount++;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayMetalGroanAt(transform.position, 0.34f, 22f);
            }
        }

        private void TryExecutePlayerContact()
        {
            if (!Profile.CanHostileTarget(EntityFaction.Survivor))
            {
                return;
            }

            if (activeTargetPlayer == null || !activeTargetPlayer.IsInPlay || activeTargetPlayer.Health == null)
            {
                return;
            }

            if (Time.time - lastAttackTime < AttackCooldownSeconds)
            {
                return;
            }

            Vector3 delta = activeTargetPlayer.transform.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude > MeleeContactRange)
            {
                return;
            }

            lastAttackTime = Time.time;
            PlayerAttackCount++;
            int dmg = LastDecision.Kind == EcologyDecisionKind.ChaseAndAttack ? 18 : 15;
            activeTargetPlayer.Health.TakeDamage(dmg, CharacterId.ToString());
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayShoveThud();
            }
        }

        private void TryExecuteInfightingClash()
        {
            if (Time.time - lastClashTime < ClashCooldownSeconds)
            {
                return;
            }

            Vector3 targetPos = GetCurrentTargetPosition();
            Vector3 delta = targetPos - transform.position;
            delta.y = 0f;
            if (delta.magnitude > InfightingClashRange)
            {
                return;
            }

            lastClashTime = Time.time;
            InfightingClashCount++;
            CurrentNoiseLevel = 1.0f;

            if (noiseLog != null)
            {
                RoomId roomId = CurrentRoom != null ? RoomMap.ToId(CurrentRoom) : new RoomId(0, 0);
                noiseLog.Add(roomId, roomId, 1.0f, transform.position, null);
            }

            if (activeTargetOni != null)
            {
                activeTargetOni.ApplyStun(1.4f);
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayShoveThud();
            }
        }

        private float NextRandom01()
        {
            patrolRngState ^= patrolRngState << 13;
            patrolRngState ^= patrolRngState >> 17;
            patrolRngState ^= patrolRngState << 5;
            return (patrolRngState & 0x00FFFFFFu) / 16777216f;
        }
    }
}
