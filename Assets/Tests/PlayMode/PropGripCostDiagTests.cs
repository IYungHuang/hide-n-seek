using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>The user's recording, 2026-11-07: gripping the array and pulling back took the game from 55 to 10 frames a second. Logs what the frames go on (GRIPCOST).</summary>
    public class PropGripCostDiagTests : PropArenaTests
    {
        private static readonly string[] Names =
        {
            "Physics.Simulate", "Physics.Processing", "FixedUpdate.ScriptRunBehaviourFixedUpdate", "FixedBehaviourUpdate", "Update.ScriptRunBehaviourUpdate", "BehaviourUpdate",
            "PreLateUpdate.ScriptRunBehaviourLateUpdate", "LateBehaviourUpdate", "PreLateUpdate.DirectorUpdateAnimationBegin", "Director.ProcessFrame", "PlayerLoop"
        };

        [UnityTest, Explicit]
        public IEnumerator WhatGrippingAndPullingCosts([Values(0.15f, 1f)] float press)
        {
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.BodiesEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.SeedOverride = 5UL;
            yield return Load(1);
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            GrayboxGame game = GrayboxGame.Instance;
            rig = game.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            game.Run.MarkGrabbed();
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            PhysicalProp prop = Object.FindObjectsOfType<PhysicalProp>().Where(p => p.Spec.Movable).OrderByDescending(p => p.Spec.Mass).First();
            Vector3 toward = (game.Map.Nearest(prop.transform.position).Center - prop.transform.position);
            toward.y = 0f;
            toward.Normalize();
            rig.Controller.MoveTo(prop.ClosestPoint(prop.transform.position + toward * 5f + Vector3.up) + toward * 0.45f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(-toward);
            Physics.SyncTransforms();
            yield return Seconds(1f);
            Debug.Log($"GRIPCOST prop {prop.name} mass {prop.Spec.Mass} candidate {rig.Grip.Candidate(out _) == prop}");
            yield return Measure("idle", 2f);
            input.Current = new PlayerInputFrame { GripHeld = true };
            yield return Seconds(0.2f);
            yield return Measure("grip", 2f);
            input.Current = new PlayerInputFrame { GripHeld = true, MoveY = -press };
            yield return Measure("pull", 5f);
            Debug.Log($"GRIPCOST end: mode {rig.Grip.Mode} force {rig.Grip.LastForce:F0} stretch {rig.Grip.LastHandDistance:F2}");
            input.Current = default;
        }

        private IEnumerator Measure(string label, float seconds)
        {
            List<Recorder> recorders = Names.Select(Recorder.Get).ToList();
            recorders.ForEach(r => r.enabled = true);
            double[] sum = new double[Names.Length];
            double[] worst = new double[Names.Length];
            int frames = 0;
            int[] modes = new int[4];
            int lastVersion = GrayboxGame.Instance.Map.PropVersion;
            float start = Time.realtimeSinceStartup;
            yield return null;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                for (int i = 0; i < Names.Length; i++)
                {
                    double ms = recorders[i].elapsedNanoseconds / 1e6;
                    sum[i] += ms;
                    worst[i] = System.Math.Max(worst[i], ms);
                }

                frames++;
                modes[(int)rig.Grip.Mode]++;
                int version = GrayboxGame.Instance.Map.PropVersion;
                if (recorders[Names.Length - 1].elapsedNanoseconds > 30e6 || version != lastVersion)
                {
                    Debug.Log($"GRIPSPIKE {label} t{Time.time:F2} mode {rig.Grip.Mode} frame {recorders[Names.Length - 1].elapsedNanoseconds / 1e6:F0} ms, version +{version - lastVersion}");
                }

                lastVersion = version;
                yield return null;
            }

            float elapsed = Time.realtimeSinceStartup - start;
            string report = string.Join(", ", Names.Select((n, i) => $"{n} {sum[i] / frames:F1}/{worst[i]:F0}"));
            Debug.Log($"GRIPCOST {label}: {frames / elapsed:F0} fps, modes {string.Join("/", modes)}, speed {rig.Controller.PlanarVelocity.magnitude:F2}; {report}");
            recorders.ForEach(r => r.enabled = false);
        }
    }
}
