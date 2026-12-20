using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using HideNSeek.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests.PlayMode
{
    [TestFixture]
    public class EcologyRuntimePlayTests
    {
        private readonly List<GameObject> spawnedObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawnedObjects.Count; i++)
            {
                if (spawnedObjects[i] != null)
                {
                    Object.Destroy(spawnedObjects[i]);
                }
            }

            spawnedObjects.Clear();
            GrayboxBootstrap.SeedOverride = null;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.EcologyEnabled = true;
            GrayboxBootstrap.SkipMenu = false;
        }

        [UnityTest]
        public IEnumerator EcologyCharacterCatalog_LoadsAllFive4KPrefabsOrFallbackCleanly()
        {
            EcologyCharacterCatalog.ClearCache();
            EcologyCharacterCatalog catalog = EcologyCharacterCatalog.Load();
            if (catalog != null)
            {
                Assert.IsNotNull(catalog.MaleSurvivorBase_v1, "MaleSurvivorBase_v1 prefab should be populated in EcologyCharacterCatalog.");
                Assert.IsNotNull(catalog.TallNun_v1, "TallNun_v1 prefab should be populated in EcologyCharacterCatalog.");
                Assert.IsNotNull(catalog.DarkPriest_v1, "DarkPriest_v1 prefab should be populated in EcologyCharacterCatalog.");
                Assert.IsNotNull(catalog.HeavyMalePatient_v1, "HeavyMalePatient_v1 prefab should be populated in EcologyCharacterCatalog.");
                Assert.IsNotNull(catalog.HeavyFemalePatient_v1, "HeavyFemalePatient_v1 prefab should be populated in EcologyCharacterCatalog.");
                Assert.IsTrue(catalog.HasAllFivePrefabs, "Expected EcologyCharacterCatalog.HasAllFivePrefabs to be true.");
            }

            GameObject host = new GameObject("FallbackVisualHost");
            host.transform.position = Vector3.zero;
            spawnedObjects.Add(host);

            GameObject fallback = EcologyCharacterCatalog.CreateFallbackVisual(
                EcologyCharacterId.TallNun_v1, EntityFaction.DivineDegraded, host.transform);
            yield return null;

            Renderer renderer = fallback.GetComponentInChildren<Renderer>();
            Assert.IsNotNull(renderer, "Fallback visual should have a Renderer.");
            Assert.That(renderer.bounds.min.y, Is.InRange(-0.15f, 0.15f), "Fallback visual feet should be grounded near y = 0.");
        }

        [UnityTest]
        public IEnumerator Floor1_BootsWithEcologyDirector_RespectsEntityCap_AndGroundsVisuals()
        {
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.RoomArchetypesEnabled = true;
            GrayboxBootstrap.EcologyEnabled = true;
            GrayboxBootstrap.SeedOverride = 20261216UL;

            SceneManager.LoadScene("Graybox");
            yield return null;
            yield return null;
            yield return null;

            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsNotNull(game, "GrayboxGame should be initialized.");

            EcologyFloorDirector director = EcologyFloorDirector.Instance;
            Assert.IsNotNull(director, "EcologyFloorDirector should be active on Floor 1.");
            Assert.Greater(director.Agents.Count, 0, "Floor 1 should spawn at least one ecology agent.");
            Assert.LessOrEqual(
                game.Onis.Count + director.Agents.Count,
                EntityEcologyProfile.MaxActiveEntitiesPerFloor,
                "Total active Oni + ecology agents must not exceed MaxActiveEntitiesPerFloor (6).");

            Room spawnRoom = game.Map.Nearest(game.SpawnPosition);
            RoomId spawnId = RoomMap.ToId(spawnRoom);

            bool hasDivine = false;
            bool hasPatient = false;
            for (int i = 0; i < director.Agents.Count; i++)
            {
                EcologyEntityAgent agent = director.Agents[i];
                Assert.IsNotNull(agent);
                Assert.IsNotNull(agent.VisualRoot, $"Agent {agent.name} should have a VisualRoot.");
                Assert.AreNotEqual(spawnId, RoomMap.ToId(agent.HomeRoom), $"Agent {agent.name} should not spawn inside the player's spawn room.");

                if (agent.Faction == EntityFaction.DivineDegraded) hasDivine = true;
                if (agent.Faction == EntityFaction.DegradedPatient) hasPatient = true;

                Renderer[] renderers = agent.VisualRoot.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, $"Agent {agent.name} should have at least one Renderer.");

                float minY = float.MaxValue;
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r].enabled && renderers[r].bounds.size.sqrMagnitude > 0.0001f)
                    {
                        minY = Mathf.Min(minY, renderers[r].bounds.min.y);
                    }
                }

                Assert.That(
                    minY - agent.transform.position.y,
                    Is.InRange(-0.25f, 0.25f),
                    $"Agent {agent.name} visual should be grounded near y = 0 (minY={minY:F2}, rootY={agent.transform.position.y:F2}).");
            }

            Assert.IsTrue(hasDivine, "Floor 1 should spawn at least one DivineDegraded agent.");
            Assert.IsTrue(hasPatient, "Floor 1 should spawn at least one DegradedPatient agent.");
        }

        [UnityTest]
        public IEnumerator Floor4_DegradedPatient_IgnoresSilentPlayer_AndReactsToLoudNoise()
        {
            GameObject go = new GameObject("TestPatient_F4");
            go.transform.position = Vector3.zero;
            spawnedObjects.Add(go);

            EntityEcologyProfile profile = EntityEcologyProfile.For(EntityFaction.DegradedPatient, 4);
            EcologyEntityAgent agent = go.AddComponent<EcologyEntityAgent>();
            agent.Initialize(3001, EcologyCharacterId.HeavyMalePatient_v1, EntityFaction.DegradedPatient, profile, null, null);
            yield return null;

            RoomId room = new RoomId(1, 0);
            EcologyEntitySnapshot selfSnap = new EcologyEntitySnapshot(3001, EntityFaction.DegradedPatient, 0f, 0f, room, 0.05f, true);

            // Silent player nearby -> F4 DegradedPatient is nearly blind and should stay IdleOrPatrol.
            var silentOthers = new List<EcologyEntitySnapshot>
            {
                new EcologyEntitySnapshot(1000, EntityFaction.Survivor, 3.0f, 0f, room, 0.05f, true)
            };
            EcologyTargetDecision silentDecision = FactionTargetResolver.Resolve(selfSnap, profile, silentOthers, _ => true);
            Assert.AreEqual(
                EcologyDecisionKind.IdleOrPatrol,
                silentDecision.Kind,
                "F4 DegradedPatient should ignore a silent player.");

            // Loud player nearby -> F4 DegradedPatient reacts to sound.
            var loudOthers = new List<EcologyEntitySnapshot>
            {
                new EcologyEntitySnapshot(1000, EntityFaction.Survivor, 3.0f, 0f, room, 0.95f, true)
            };
            EcologyTargetDecision loudDecision = FactionTargetResolver.Resolve(selfSnap, profile, loudOthers, _ => true);
            Assert.IsTrue(loudDecision.IsSoundTriggered, "F4 DegradedPatient reaction to loud player should be sound-triggered.");
            Assert.IsTrue(
                loudDecision.Kind == EcologyDecisionKind.InvestigateSound || loudDecision.Kind == EcologyDecisionKind.ChaseAndAttack,
                $"Expected InvestigateSound or ChaseAndAttack, got {loudDecision.Kind}.");

            agent.ApplyDecision(loudDecision);
            Assert.IsTrue(agent.LastDecision.IsSoundTriggered, "Agent should retain the sound-triggered decision.");
        }

        [UnityTest]
        public IEnumerator Floor9_DivineDegraded_EntersInfightingClash_AgainstNearbyFacilityOni()
        {
            GameObject go = new GameObject("TestDivine_F9");
            go.transform.position = Vector3.zero;
            spawnedObjects.Add(go);

            EntityEcologyProfile profile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 9);
            EcologyEntityAgent agent = go.AddComponent<EcologyEntityAgent>();
            agent.Initialize(3002, EcologyCharacterId.DarkPriest_v1, EntityFaction.DivineDegraded, profile, null, null);
            yield return null;

            RoomId room = new RoomId(2, 1);
            EcologyEntitySnapshot selfSnap = new EcologyEntitySnapshot(3002, EntityFaction.DivineDegraded, 0f, 0f, room, 0.1f, true);
            var others = new List<EcologyEntitySnapshot>
            {
                new EcologyEntitySnapshot(2000, EntityFaction.FacilityOni, 1.2f, 0f, room, 0.5f, true)
            };

            EcologyTargetDecision decision = FactionTargetResolver.Resolve(selfSnap, profile, others, _ => true);
            Assert.AreEqual(EcologyDecisionKind.InfightingClash, decision.Kind, "F9 DivineDegraded should enter InfightingClash against nearby FacilityOni.");
            Assert.AreEqual(EntityFaction.FacilityOni, decision.TargetFaction, "InfightingClash target faction should be FacilityOni.");

            DoorNoiseLog noiseLog = new DoorNoiseLog();
            agent.ApplyDecision(decision, null, null, null, noiseLog);

            Assert.IsTrue(agent.IsInfighting, "Agent should report IsInfighting == true.");
            Assert.GreaterOrEqual(agent.InfightingClashCount, 1, "Agent at clash range should record an infighting clash.");
            Assert.GreaterOrEqual(noiseLog.TotalAdded, 1, "Infighting clash should emit loud noise into DoorNoiseLog.");
        }

        [UnityTest]
        public IEnumerator DistantAgent_OverTwoRoomsFromPlayer_ThrottlesTo4Hz_AndDisablesEyeLookAt()
        {
            GameObject go = new GameObject("TestDistantAgent");
            go.transform.position = Vector3.zero;
            spawnedObjects.Add(go);

            EntityEcologyProfile profile = EntityEcologyProfile.For(EntityFaction.DivineDegraded, 1);
            EcologyEntityAgent agent = go.AddComponent<EcologyEntityAgent>();
            agent.Initialize(3003, EcologyCharacterId.TallNun_v1, EntityFaction.DivineDegraded, profile, null, null);
            yield return null;

            // Ensure an EyeLookAtController exists even when running without the built catalog asset.
            EyeLookAtController eyeLookAt = agent.EyeLookAt;
            if (eyeLookAt == null)
            {
                eyeLookAt = agent.VisualRoot.AddComponent<EyeLookAtController>();
                // Re-bind via Initialize on a fresh agent or verify directly via helper
                Object.Destroy(go);
                yield return null;

                go = new GameObject("TestDistantAgentWithEyes");
                spawnedObjects.Add(go);
                GameObject fakePrefab = new GameObject("FakeEyePrefab");
                fakePrefab.AddComponent<EyeLookAtController>();
                spawnedObjects.Add(fakePrefab);

                EcologyCharacterCatalog tempCatalog = ScriptableObject.CreateInstance<EcologyCharacterCatalog>();
                tempCatalog.TallNun_v1 = fakePrefab;

                agent = go.AddComponent<EcologyEntityAgent>();
                agent.Initialize(3003, EcologyCharacterId.TallNun_v1, EntityFaction.DivineDegraded, profile, null, null, tempCatalog);
                yield return null;
                eyeLookAt = agent.EyeLookAt;
            }

            Assert.IsNotNull(eyeLookAt, "Agent should bind EyeLookAtController from its visual hierarchy.");

            // Near player (1 hop <= 2): normal think rate, EyeLookAt enabled.
            agent.SetPlayerRoomDistance(1, null);
            Assert.IsFalse(agent.IsDistantThrottled, "Agent 1 room away should not be distant-throttled.");
            Assert.AreEqual(EcologyEntityAgent.NearThinkIntervalSeconds, agent.CurrentThinkInterval, 0.0001f);
            Assert.IsTrue(eyeLookAt.enabled, "EyeLookAtController should be enabled within 2 rooms of player.");

            // Distant (> 2 hops): 4 Hz think interval (0.25s) and EyeLookAt disabled.
            agent.SetPlayerRoomDistance(EntityEcologyProfile.DistantRoomHopThreshold + 1, null);
            Assert.IsTrue(agent.IsDistantThrottled, "Agent > 2 rooms away should be distant-throttled.");
            Assert.AreEqual(EntityEcologyProfile.DistantThinkIntervalSeconds, agent.CurrentThinkInterval, 0.0001f);
            Assert.IsFalse(eyeLookAt.enabled, "EyeLookAtController should be disabled when > 2 rooms from player.");
        }
    }
}
