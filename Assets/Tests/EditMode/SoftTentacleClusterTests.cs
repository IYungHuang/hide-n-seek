using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SoftTentacleClusterTests
    {
        private static SpringVec3[] BuildFanRoots(int count)
        {
            var roots = new SpringVec3[count];
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) * 0.5f) * 0.35f;
                roots[i] = new SpringVec3(x, 1.4f, -0.15f);
            }

            return roots;
        }

        [Test]
        public void NoTarget_AllTentaclesStayIdleSlither()
        {
            var logic = new SoftTentacleClusterLogic(6, TentacleClusterConfig.Default);
            SpringVec3[] roots = BuildFanRoots(6);
            SpringVec3[] tips = BuildFanRoots(6);

            logic.Step(1f / 60f, roots, tips, null);

            for (int i = 0; i < 6; i++)
            {
                Assert.That(logic.GetState(i).Role, Is.EqualTo(TentacleRole.IdleSlither));
            }

            Assert.That(logic.TotalStrikesTriggered, Is.EqualTo(0));
        }

        [Test]
        public void TargetInReachRange_AssignsOnlyClosestUpToMaxSimultaneousReachers()
        {
            TentacleClusterConfig cfg = TentacleClusterConfig.Default;
            cfg.MaxSimultaneousReachers = 2;
            cfg.ReachRangeMeters = 3.0f;
            cfg.StrikeRangeMeters = 1.0f; // outside strike range
            var logic = new SoftTentacleClusterLogic(6, cfg);
            SpringVec3[] roots = BuildFanRoots(6);
            SpringVec3[] tips = BuildFanRoots(6);

            // Target is closest to indices 0 and 1 (far negative X)
            var target = new SpringVec3(-1.4f, 1.4f, -1.2f);
            logic.Step(1f / 60f, roots, tips, target, allowStrike: true);

            int reachCount = 0;
            for (int i = 0; i < 6; i++)
            {
                if (logic.GetState(i).Role == TentacleRole.ReachTrack)
                {
                    reachCount++;
                }
            }

            Assert.That(reachCount, Is.EqualTo(2));
            Assert.That(logic.GetState(0).Role, Is.EqualTo(TentacleRole.ReachTrack));
            Assert.That(logic.GetState(1).Role, Is.EqualTo(TentacleRole.ReachTrack));
            Assert.That(logic.GetState(5).Role, Is.EqualTo(TentacleRole.IdleSlither));
        }

        [Test]
        public void TargetInStrikeRange_AlternatesStrikesAcrossTentaclesRespectingCooldowns()
        {
            TentacleClusterConfig cfg = TentacleClusterConfig.Default;
            cfg.StrikeRangeMeters = 2.5f;
            cfg.StrikeCooldownSeconds = 0.5f;
            cfg.PerTentacleStrikeCooldownSeconds = 2.0f;
            cfg.StrikeDurationSeconds = 0.4f;
            var logic = new SoftTentacleClusterLogic(6, cfg);
            SpringVec3[] roots = BuildFanRoots(6);
            SpringVec3[] tips = BuildFanRoots(6);

            var target = new SpringVec3(-0.9f, 1.4f, -1.0f);
            logic.Step(1f / 60f, roots, tips, target);

            int firstStriker = -1;
            for (int i = 0; i < 6; i++)
            {
                if (logic.GetState(i).JustTriggeredStrike)
                {
                    firstStriker = i;
                    break;
                }
            }

            Assert.That(firstStriker, Is.GreaterThanOrEqualTo(0));
            Assert.That(logic.TotalStrikesTriggered, Is.EqualTo(1));

            // Advance past global cooldown (0.5s) while firstStriker is still on per-tentacle cooldown (2.0s)
            for (int s = 0; s < 35; s++)
            {
                logic.Step(1f / 60f, roots, tips, target);
            }

            Assert.That(logic.TotalStrikesTriggered, Is.EqualTo(2));
            int secondStriker = -1;
            for (int i = 0; i < 6; i++)
            {
                if (logic.GetState(i).Role == TentacleRole.StrikeCrack)
                {
                    secondStriker = i;
                    break;
                }
            }

            Assert.That(secondStriker, Is.GreaterThanOrEqualTo(0));
            Assert.That(secondStriker, Is.Not.EqualTo(firstStriker));
        }

        [Test]
        public void ActiveStrikeWindow_TipWithinHitRadius_RegistersSingleHit()
        {
            TentacleClusterConfig cfg = TentacleClusterConfig.Default;
            cfg.StrikeRangeMeters = 2.5f;
            cfg.StrikeDurationSeconds = 0.60f;
            cfg.HitRadiusMeters = 0.40f;
            var logic = new SoftTentacleClusterLogic(4, cfg);
            SpringVec3[] roots = BuildFanRoots(4);
            SpringVec3[] tips = BuildFanRoots(4);
            var target = new SpringVec3(-0.5f, 1.4f, -1.1f);

            logic.Step(0.02f, roots, tips, target);
            int striker = -1;
            for (int i = 0; i < 4; i++)
            {
                if (logic.GetState(i).JustTriggeredStrike)
                {
                    striker = i;
                    break;
                }
            }

            Assert.That(striker, Is.GreaterThanOrEqualTo(0));

            // Move tip onto target during active strike window (0.25..0.80 * 0.60s)
            tips[striker] = target + new SpringVec3(0.05f, 0f, 0f);
            for (int step = 0; step < 15; step++)
            {
                logic.Step(0.02f, roots, tips, target);
            }

            Assert.That(logic.TotalHitsRegistered, Is.EqualTo(1));
        }
    }
}
