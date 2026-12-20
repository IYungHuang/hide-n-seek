using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum VentSocketKind
    {
        None = 0,
        HighEdgeVent = 1,
        LowCornerVent = 2
    }

    public enum VentPurgeState
    {
        Safe = 0,
        Warning = 1,
        Purging = 2
    }

    public readonly struct LadderSpec
    {
        public const float DefaultWidth = 0.70f;
        public const float DefaultTopY = 2.85f;

        public readonly float LocalX;
        public readonly float LocalZ;
        public readonly float FacingYaw;
        public readonly float BottomY;
        public readonly float TopY;
        public readonly float Width;

        public LadderSpec(
            float localX,
            float localZ,
            float facingYaw,
            float bottomY = 0f,
            float topY = DefaultTopY,
            float width = DefaultWidth)
        {
            LocalX = localX;
            LocalZ = localZ;
            FacingYaw = facingYaw;
            BottomY = bottomY;
            TopY = topY;
            Width = width;
        }
    }

    public static class LadderRules
    {
        public const float NormalSpeed = 2.2f;
        public const float QuietSpeed = 1.1f;
        public const float SlideDownSpeed = 4.8f;

        public const float NormalNoise = 0.25f;
        public const float QuietNoise = 0.14f;
        public const float SlideDownNoise = 0.95f;
        public const float HeavyGrabHighLimit = 2.20f;

        public const float MountDuration = 0.22f;
        public const float ClimbTopDuration = 0.45f;
        public const float ClimbTopTriggerMargin = 0.12f;
        public const float MaxLookYawDegrees = 115f;
        public const float MinLookPitchDegrees = -55f;
        public const float MaxLookPitchDegrees = 75f;
        public const float RungSpacing = 0.30f;
        public const float SwayRollDegrees = 1.4f;
        public const float SwayBobMeters = 0.035f;
        public const float EmergencyDropUpSpeed = 2.0f;
        public const float EmergencyDropBackSpeed = 1.2f;
        public const float HardLandingHeight = 2.6f;
        public const float HardLandingStaggerSeconds = 0.65f;
        public const float HardLandingSpeedFactor = 0.45f;
        public const float HardLandingNoiseSeconds = 0.90f;

        public static float ClampLookYaw(float yawOffset)
        {
            if (yawOffset < -MaxLookYawDegrees) return -MaxLookYawDegrees;
            if (yawOffset > MaxLookYawDegrees) return MaxLookYawDegrees;
            return yawOffset;
        }

        public static float ClampLookPitch(float pitch)
        {
            if (pitch < MinLookPitchDegrees) return MinLookPitchDegrees;
            if (pitch > MaxLookPitchDegrees) return MaxLookPitchDegrees;
            return pitch;
        }

        public static bool IsHardLanding(float dropHeight)
        {
            return dropHeight > HardLandingHeight;
        }

        public static float SpeedFor(bool quietHeld, bool slideDownHeld)
        {
            if (slideDownHeld)
            {
                return SlideDownSpeed;
            }

            return quietHeld ? QuietSpeed : NormalSpeed;
        }

        public static float NoiseFor(bool moving, bool quietHeld, bool slideDownHeld)
        {
            if (!moving)
            {
                return 0.05f;
            }

            if (slideDownHeld)
            {
                return SlideDownNoise;
            }

            return quietHeld ? QuietNoise : NormalNoise;
        }

        public static bool CanHeavyOniPullOff(float playerFeetY)
        {
            return playerFeetY <= HeavyGrabHighLimit;
        }
    }

    public readonly struct VentSegmentSpec
    {
        public readonly float LocalStartX;
        public readonly float LocalStartZ;
        public readonly float LocalEndX;
        public readonly float LocalEndZ;
        public readonly float BottomY;
        public readonly float Width;
        public readonly float Height;
        public readonly bool HasDropGrate;

        public VentSegmentSpec(
            float localStartX,
            float localStartZ,
            float localEndX,
            float localEndZ,
            float bottomY = VentCrawlRules.OverheadBottomY,
            float width = VentCrawlRules.DuctWidth,
            float height = VentCrawlRules.DuctHeight,
            bool hasDropGrate = true)
        {
            LocalStartX = localStartX;
            LocalStartZ = localStartZ;
            LocalEndX = localEndX;
            LocalEndZ = localEndZ;
            BottomY = bottomY;
            Width = width;
            Height = height;
            HasDropGrate = hasDropGrate;
        }
    }

    public static class VentCrawlRules
    {
        public const float DuctWidth = 1.00f;
        public const float DuctHeight = 1.00f;
        public const float OverheadBottomY = 2.85f;

        public const float NormalCrawlSpeed = 1.80f;
        public const float QuietCrawlSpeed = 0.95f;
        public const float FastCrawlSpeed = 2.45f;
        public const float NormalCrawlNoise = 0.38f;
        public const float QuietCrawlNoise = 0.12f;
        public const float FastCrawlNoise = 0.62f;
        public const float GrateOpenNoise = 0.85f;
        public const float QuietGrateOpenNoise = 0.22f;
        public const float KickGrateOpenNoise = 0.95f;
        public const float QuietGrateOpenDuration = 0.65f;
        public const float DefaultPurgeWarningSeconds = 4.0f;

        public const float TransitionDuration = 0.28f;
        public const float CrawlCameraHeight = 0.55f;
        public const float CrawlCapsuleHeight = 0.72f;
        public const float DefaultFov = 72f;
        public const float VentFov = 64f;
        public const float CrawlRollDegrees = 1.8f;
        public const float GratePeekThreshold01 = 0.85f;

        public static float SpeedFor(bool quietHeld) => quietHeld ? QuietCrawlSpeed : NormalCrawlSpeed;

        public static float SpeedFor(bool quietHeld, bool fastHeld)
        {
            if (quietHeld) return QuietCrawlSpeed;
            return fastHeld ? FastCrawlSpeed : NormalCrawlSpeed;
        }

        public static float NoiseFor(bool moving, bool quietHeld)
        {
            if (!moving)
            {
                return 0.05f;
            }

            return quietHeld ? QuietCrawlNoise : NormalCrawlNoise;
        }

        public static float NoiseFor(bool moving, bool quietHeld, bool fastHeld)
        {
            if (!moving)
            {
                return 0.05f;
            }

            if (quietHeld)
            {
                return QuietCrawlNoise;
            }

            return fastHeld ? FastCrawlNoise : NormalCrawlNoise;
        }

        public static bool CanOniFit(BodySpec body)
        {
            if (body == null)
            {
                return false;
            }

            float width = body.ClearanceRadius(0f, body.CrouchHeight, false) * 2f;
            return body.CrouchHeight <= DuctHeight + 1e-4f && width <= DuctWidth + 1e-4f;
        }

        public static VentPurgeState EvaluatePurge(
            float stayTime,
            float safeSeconds,
            bool spikesRaised,
            float warningSeconds = DefaultPurgeWarningSeconds)
        {
            if (spikesRaised)
            {
                return VentPurgeState.Purging;
            }

            if (safeSeconds - stayTime <= warningSeconds)
            {
                return VentPurgeState.Warning;
            }

            return VentPurgeState.Safe;
        }
    }

    public readonly struct VentConnection
    {
        public readonly RoomId RoomA;
        public readonly int LocalEdgeA;
        public readonly RoomId RoomB;
        public readonly int LocalEdgeB;
        public readonly VentSocketKind Kind;

        public VentConnection(RoomId roomA, int localEdgeA, RoomId roomB, int localEdgeB, VentSocketKind kind)
        {
            RoomA = roomA;
            LocalEdgeA = localEdgeA;
            RoomB = roomB;
            LocalEdgeB = localEdgeB;
            Kind = kind;
        }
    }

    /// <summary>
    /// Computes active inter-room vent connections and closed fire dampers after any B-029 reconfiguration.
    /// </summary>
    public sealed class VentNetworkGraph
    {
        private readonly List<VentConnection> connections = new List<VentConnection>();
        private readonly HashSet<(RoomId, int)> openSockets = new HashSet<(RoomId, int)>();

        public IReadOnlyList<VentConnection> Connections => connections;

        public bool IsOpen(RoomId room, int localEdge) => openSockets.Contains((room, ((localEdge % 6) + 6) % 6));

        public static VentNetworkGraph Rebuild(
            FloorArrangement arrangement,
            IReadOnlyDictionary<RoomId, VentSocketKind[]> roomSockets)
        {
            var graph = new VentNetworkGraph();
            if (arrangement == null || roomSockets == null)
            {
                return graph;
            }

            foreach (KeyValuePair<RoomId, VentSocketKind[]> kv in roomSockets)
            {
                RoomId roomA = kv.Key;
                VentSocketKind[] socketsA = kv.Value;
                if (socketsA == null || !arrangement.Contains(roomA))
                {
                    continue;
                }

                HexCell cellA = arrangement.CellOf(roomA);
                int maxEdge = Math.Min(6, socketsA.Length);
                for (int localA = 0; localA < maxEdge; localA++)
                {
                    VentSocketKind kindA = socketsA[localA];
                    if (kindA == VentSocketKind.None)
                    {
                        continue;
                    }

                    int worldEdgeA = arrangement.WorldEdge(roomA, localA);
                    (int dq, int dr) = MazeTopology.EdgeOffsets[worldEdgeA];
                    var cellB = new HexCell(cellA.Q + dq, cellA.R + dr);
                    if (!arrangement.TryRoomAt(cellB, out RoomId roomB))
                    {
                        continue;
                    }

                    if (!roomSockets.TryGetValue(roomB, out VentSocketKind[] socketsB) || socketsB == null)
                    {
                        continue;
                    }

                    int worldEdgeB = (worldEdgeA + 3) % 6;
                    int localB = arrangement.LocalEdge(roomB, worldEdgeB);
                    if (localB < 0 || localB >= socketsB.Length || socketsB[localB] != kindA)
                    {
                        continue;
                    }

                    graph.openSockets.Add((roomA, localA));
                    if (roomA.Q < roomB.Q || (roomA.Q == roomB.Q && roomA.R < roomB.R))
                    {
                        graph.connections.Add(new VentConnection(roomA, localA, roomB, localB, kindA));
                    }
                }
            }

            return graph;
        }
    }
}
