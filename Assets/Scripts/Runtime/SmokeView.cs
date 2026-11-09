using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// What the smoke field looks like (D-083; the look is <see cref="SmokeLook"/>, approved by the user 2026-11-09). One particle system under
    /// every room that has smoke, in the room's own frame so the puffs ride the room. Each field step it adds puffs where the field is thick
    /// (more where it is thicker, none under <see cref="VisibleDepth"/>), sets every live puff's opacity from the field where it floats, lets the
    /// abyss's pull carry it toward the opening, and carries one that has left the room's walls on in the plume outside (opacity from the
    /// plume, out at its speed; fresh puffs there too) until it is past the plume's edge, where it fades at once. A burning canister also throws its
    /// own puffs out of the nozzle. Looks only: no rule reads a puff; the field is what sight reads, so what is drawn thick is what stops sight.
    /// All numbers are set values chosen by eye.
    /// </summary>
    public sealed class SmokeView
    {
        /// <summary>Below this optical depth per metre a cell makes no new puffs (the field's last trace; anything above it shows, if faintly).</summary>
        public const float VisibleDepth = 0.03f;

        /// <summary>
        /// The depth of smoke one puff stands for (m): a puff where the field has optical depth c per metre lets e^-(c * PuffDepth) of the
        /// light through, the smoke's own law. Set value, about a puff's size. (It used to be a ramp to full opacity at 2.0 per metre with
        /// nothing under 0.3, so thin smoke that drifted into the next room did not show at all, 2026-11-09.)
        /// </summary>
        public const float PuffDepth = 1.5f;

        /// <summary>Most puffs one room holds.</summary>
        public const int MaxPuffs = 260;

        /// <summary>What a burning canister throws out of its nozzle (puffs per second); the rubble's dust is a quarter of one second of it.</summary>
        public const float PourPerSecond = 80f;

        /// <summary>The puffs a thick cell keeps alive (the field makes them again as they fade), and how long one lives (s).</summary>
        private const float PuffsPerThickCell = 2.2f;
        private const int PlumePuffs = 80; // of a room's cap kept for the plume outside its openings onto the abyss
        private const float MinLife = 2.6f, MaxLife = 3.5f;

        /// <summary>A canister's nozzle throws within this distance, at these speeds (m/s).</summary>
        private const float NozzleReach = 1f;
        private const float NozzleMin = 1.5f, NozzleMax = 3.8f;

        private sealed class RoomSmoke
        {
            public Room Room;
            public ParticleSystem System;
            public ParticleSystem.Particle[] Buffer = new ParticleSystem.Particle[MaxPuffs];
        }

        private readonly Dictionary<RoomId, RoomSmoke> shown = new Dictionary<RoomId, RoomSmoke>();
        private readonly System.Random random = new System.Random(0x5A0C);
        private bool burstDone;

        /// <summary>Forgets every system (the floor was rebuilt: they went with their rooms).</summary>
        public void Reset()
        {
            shown.Clear();
        }

        /// <summary>Takes every puff away (a round reset).</summary>
        public void Clear()
        {
            foreach (RoomSmoke each in shown.Values)
            {
                if (each.System != null)
                {
                    each.System.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    each.System.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>The puffs alive in a room now.</summary>
        public int ParticleCount(RoomId id) => shown.TryGetValue(id, out RoomSmoke each) && each.System != null && each.System.gameObject.activeSelf ? each.System.particleCount : 0;

        /// <summary>The system that draws a room's smoke, or null if it never had any.</summary>
        public ParticleSystem SystemOf(RoomId id) => shown.TryGetValue(id, out RoomSmoke each) ? each.System : null;

        /// <summary>Called after each field step.</summary>
        public void Step(SmokeAir air)
        {
            SmokeField field = air.Field;
            foreach (RoomId id in air.SmokyRooms)
            {
                Room room = air.RoomOf(id);
                if (room == null)
                {
                    continue;
                }

                RoomSmoke view = Ensure(id, room);
                if (!view.System.gameObject.activeSelf)
                {
                    view.System.gameObject.SetActive(true);
                    view.System.Play();
                }

                UpdateLive(view, field, id);
                Spawn(view, field, id, air);
            }

            // A room that has no smoke now lets its last puffs fade and is switched off when none is left.
            foreach (KeyValuePair<RoomId, RoomSmoke> pair in shown)
            {
                RoomSmoke view = pair.Value;
                if (view.System == null || !view.System.gameObject.activeSelf || field.HasSmoke(pair.Key))
                {
                    continue;
                }

                UpdateLive(view, field, pair.Key);
                if (view.System.particleCount == 0)
                {
                    view.System.gameObject.SetActive(false);
                }
            }
        }

        private RoomSmoke Ensure(RoomId id, Room room)
        {
            if (shown.TryGetValue(id, out RoomSmoke view) && view.System != null)
            {
                return view;
            }

            GameObject obj = new GameObject("RoomSmoke");
            obj.transform.SetParent(room.transform, false);
            ParticleSystem ps = obj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = MaxPuffs;
            main.startLifetime = MaxLife;
            main.startSize = 1.5f;
            main.startSpeed = 0f;
            main.gravityModifier = -0.015f; // warm smoke rises a little
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false; // every puff is placed by the field (Emit)
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            // Linear drag: a puff thrown at v stops about v / drag out, so a canister's cloud reaches a few metres and no further.
            ParticleSystem.LimitVelocityOverLifetimeModule slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 100f;
            slow.drag = 1.1f;
            slow.multiplyDragByParticleSize = false;
            slow.multiplyDragByParticleVelocity = false;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.35f, 1.4f), new Keyframe(1f, 2.6f)));

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.92f, 0.94f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.95f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(grad);

            SmokeLook.Apply(ps, 0.45f, 0.25f, HexGeometry.Radius);
            ps.Play();
            view = new RoomSmoke { Room = room, System = ps };
            shown[id] = view;
            return view;
        }

        /// <summary>Each live puff takes the opacity of the field where it floats, is carried by the abyss's pull, and goes if it has left the room.</summary>
        private void UpdateLive(RoomSmoke view, SmokeField field, RoomId id)
        {
            ParticleSystem.Particle[] puffs = view.Buffer;
            int count = view.System.GetParticles(puffs);
            SmokeGrid grid = field.GridOf(id);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = puffs[i].position;
                bool inside = grid.Contains(at.x, at.z);
                // Out of the walls a puff has gone through an opening onto the abyss: it takes the opacity of the plume out there.
                float depth = inside ? grid.Density(at.x, at.z) : field.PlumeDensity(id, at.x, at.z);
                Color32 colour = puffs[i].startColor;
                colour.a = (byte)Mathf.RoundToInt(BaseAlpha(puffs[i].randomSeed) * Opacity(depth) * 255f);
                puffs[i].startColor = colour;
                if (!inside)
                {
                    if (depth <= 0f)
                    {
                        // Past the plume's end or its edge, or the plume has thinned out: gone in a moment.
                        puffs[i].remainingLifetime = Mathf.Min(puffs[i].remainingLifetime, 0.25f);
                    }
                    else
                    {
                        (float fx, float fz) = field.PlumeFlowAt(id, at.x, at.z);
                        puffs[i].velocity = Vector3.Lerp(puffs[i].velocity, new Vector3(fx, 0f, fz), 0.5f);
                    }

                    continue;
                }

                (float px, float pz) = field.PullAt(id, at.x, at.z);
                if (px != 0f || pz != 0f)
                {
                    puffs[i].velocity = Vector3.Lerp(puffs[i].velocity, new Vector3(px, 0f, pz), 0.5f);
                }
            }

            view.System.SetParticles(puffs, count);
        }

        private void Spawn(RoomSmoke view, SmokeField field, RoomId id, SmokeAir air)
        {
            SmokeGrid grid = field.GridOf(id);
            ParticleSystem system = view.System;
            int room = system.particleCount;
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams();

            // The canisters of this room, first: their puffs come out of the nozzle.
            foreach (SmokeCloud cloud in SmokeCloud.ActiveClouds)
            {
                if (cloud == null || cloud.Room != view.Room)
                {
                    continue;
                }

                Vector3 at = cloud.transform.localPosition;
                int count = Mathf.RoundToInt(PourPerSecond * SmokeRules.StepSeconds) + (cloud.Age < SmokeRules.StepSeconds * 1.5f ? 45 : 0);
                for (int i = 0; i < count && room < MaxPuffs; i++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                    float speed = Mathf.Lerp(NozzleMin, NozzleMax, (float)random.NextDouble());
                    // Thrown out along the floor more than up, so the cloud fills the room's width before its height.
                    Vector3 direction = new Vector3(Mathf.Cos(angle), 0.25f * (float)random.NextDouble(), Mathf.Sin(angle));
                    emit.position = at + new Vector3(0f, 0.1f, 0f) + direction * 0.1f;
                    emit.velocity = direction * speed;
                    Emit(system, emit, 1f);
                    room++;
                }
            }

            // Then where the field is thick, more the thicker it is. A room with a plume outside keeps some of its puffs for it.
            float expectedPerCell = PuffsPerThickCell / MaxLife * SmokeRules.StepSeconds;
            int roomCap = field.HasPlume(id) ? MaxPuffs - PlumePuffs : MaxPuffs;
            for (int cell = 0; cell < grid.Count && room < roomCap; cell++)
            {
                float depth = grid[cell];
                if (depth < VisibleDepth)
                {
                    continue;
                }

                float expected = expectedPerCell * Opacity(depth);
                int count = (int)expected + (random.NextDouble() < expected - (int)expected ? 1 : 0);
                (float cx, float cz) = grid.CentreOf(cell);
                for (int i = 0; i < count && room < roomCap; i++)
                {
                    emit.position = new Vector3(cx + ((float)random.NextDouble() - 0.5f) * SmokeRules.CellSize, 0.3f + (float)random.NextDouble() * 2f, cz + ((float)random.NextDouble() - 0.5f) * SmokeRules.CellSize);
                    (float px, float pz) = field.PullAt(id, cx, cz);
                    emit.velocity = new Vector3(px, 0f, pz) + new Vector3(((float)random.NextDouble() - 0.5f) * 0.2f, 0f, ((float)random.NextDouble() - 0.5f) * 0.2f);
                    Emit(system, emit, depth);
                    room++;
                }
            }

            // The plumes outside the openings onto the abyss: puffs in the room's frame, out past its wall, carried out at the plume's speed.
            foreach (SmokePlume plume in field.Plumes(id))
            {
                float tx = -plume.DirZ, tz = plume.DirX;
                for (int cell = 0; cell < plume.Count && room < MaxPuffs; cell++)
                {
                    float depth = plume.ConcentrationAt(cell);
                    if (depth < VisibleDepth)
                    {
                        continue;
                    }

                    // A cell of the strip is as wide as the plume there: as many puffs as that many cells of the room would make.
                    float expected = expectedPerCell * Opacity(depth) * (plume.WidthAt(cell) / SmokeRules.CellSize);
                    int count = (int)expected + (random.NextDouble() < expected - (int)expected ? 1 : 0);
                    float s = plume.CentreOf(cell);
                    for (int i = 0; i < count && room < MaxPuffs; i++)
                    {
                        float along = s + ((float)random.NextDouble() - 0.5f) * SmokeRules.CellSize;
                        float across = ((float)random.NextDouble() - 0.5f) * plume.WidthAt(cell);
                        emit.position = new Vector3(plume.OriginX + plume.DirX * along + tx * across, 0.3f + (float)random.NextDouble() * 2f, plume.OriginZ + plume.DirZ * along + tz * across);
                        emit.velocity = new Vector3(plume.DirX * plume.Speed, 0f, plume.DirZ * plume.Speed);
                        Emit(system, emit, depth);
                        room++;
                    }
                }
            }
        }

        private void Emit(ParticleSystem system, ParticleSystem.EmitParams emit, float depth)
        {
            float seed = (float)random.NextDouble();
            emit.startLifetime = Mathf.Lerp(MinLife, MaxLife, (float)random.NextDouble());
            emit.startSize = Mathf.Lerp(0.7f, 2.4f, (float)random.NextDouble());
            emit.rotation = (float)random.NextDouble() * 360f;
            emit.randomSeed = (uint)(seed * 1000f) + 1u;
            float grey = Mathf.Lerp(0.86f, 0.96f, (float)random.NextDouble());
            emit.startColor = new Color(grey, grey, Mathf.Min(1f, grey + 0.01f), BaseAlpha(emit.randomSeed) * Opacity(depth));
            system.Emit(emit, 1);
        }

        /// <summary>A puff's own opacity, 0.55 to 0.75, from its seed (each is thin; the cloud is thick where many lie behind each other).</summary>
        private static float BaseAlpha(uint seed) => Mathf.Lerp(0.55f, 0.75f, (seed % 1000u) / 1000f);

        /// <summary>How opaque a puff is where the field has this optical depth per metre (see <see cref="PuffDepth"/>).</summary>
        public static float Opacity(float depth) => depth <= 0f ? 0f : 1f - Mathf.Exp(-depth * PuffDepth);
    }
}
