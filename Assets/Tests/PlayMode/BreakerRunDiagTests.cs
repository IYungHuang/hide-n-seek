using System.Collections;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Diagnostic (by name): does a chasing Breaker reach a run? Speed, endurance and the run weight every half second.</summary>
    public class BreakerRunDiagTests : GrabArenaTests
    {
        [TearDown]
        public void RunDiagTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
        }

        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator DiagBreakerChase()
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            OniController oni = null;
            foreach (OniController o in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && o.Archetype == OniArchetype.Breaker) oni = o;
                else o.gameObject.SetActive(false);
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            rig.Health.MaxHealth = 9999;
            rig.Health.ResetHealth();
            HeavyOniCharacterView view = oni.GetComponentInChildren<HeavyOniCharacterView>();
            var log = new StringBuilder($"BREAKERRUN chase {oni.ChaseSpeed} patrol {oni.PatrolSpeed}");
            float start = Time.time, next = 0f;
            while (Time.time - start < 14f)
            {
                // The player keeps 8 m ahead of the oni, in its sight line, so the chase never ends in a catch.
                Vector3 away = oni.transform.forward;
                away.y = 0f;
                rig.Controller.MoveTo(oni.PhysicalPosition + away.normalized * 8f + Vector3.up * 0.1f);
                yield return null;
                if (Time.time - start < next) continue;
                next += 0.5f;
                Vector3 v = oni.Rigid.linearVelocity; v.y = 0f;
                log.Append($"\n t {Time.time - start:F1} state {oni.State} speed {v.magnitude:F2} effort {oni.CurrentEffort:F2} spent {oni.Endurance.IsSpent} run {(view != null ? view.LastMix.Run : -1f):F2} walk {(view != null ? view.LastMix.Walk : -1f):F2}");
            }

            Debug.Log(log.ToString());
        }
    }
}
