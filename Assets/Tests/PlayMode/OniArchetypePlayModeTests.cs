using System.Collections;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class OniArchetypePlayModeTests
    {
        [UnityTest]
        public IEnumerator WhenArchetypesEnabledSpawnsHeterogeneousBreakerAndStalker()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.ArchetypesEnabled = true;

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            Assert.AreEqual(2, onis.Length, "Should spawn 2 onis");

            OniController breaker = onis.FirstOrDefault(o => o.Archetype == OniArchetype.Breaker);
            OniController stalker = onis.FirstOrDefault(o => o.Archetype == OniArchetype.Stalker);

            Assert.IsNotNull(breaker, "Should spawn one Breaker oni");
            Assert.IsNotNull(stalker, "Should spawn one Stalker oni");

            Assert.AreEqual(0.48f, breaker.Body.Radius, 0.01f);
            Assert.AreEqual(2.3f, breaker.Body.Height, 0.01f);
            Assert.IsFalse(breaker.CanEnterPassages, "Breaker cannot enter low passages");
            Assert.IsFalse(breaker.Body.VulnerableToFloorSpikes, "Breaker is immune to floor spikes");
            Assert.AreEqual(2, breaker.BarricadeBashDamage, "Breaker deals 2 damage to barricades");

            Assert.AreEqual(0.32f, stalker.Body.Radius, 0.01f);
            Assert.AreEqual(1.75f, stalker.Body.Height, 0.01f);
            Assert.IsTrue(stalker.CanEnterPassages, "Stalker can enter low passages");
            Assert.IsTrue(stalker.Body.VulnerableToFloorSpikes, "Stalker is vulnerable to floor spikes");
            Assert.AreEqual(1, stalker.BarricadeBashDamage, "Stalker deals 1 damage to barricades");

            GrayboxBootstrap.ArchetypesEnabled = false;
        }
    }
}
