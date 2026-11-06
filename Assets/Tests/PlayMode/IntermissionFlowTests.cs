using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class IntermissionFlowTests
    {
        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            Time.captureFramerate = 0;
        }

        private static IEnumerator Load(int players, DifficultyDefinition difficulty = null)
        {
            GrayboxBootstrap.PlayerCount = players;
            GrayboxBootstrap.StartDifficulty = difficulty ?? DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static int StatCardIndex(RunState run)
        {
            for (int i = 0; i < run.CurrentDraft.Count; i++)
            {
                if (run.CurrentDraft[i].EffectKind == CardEffectKind.StatMultiplier)
                {
                    return i;
                }
            }

            return 0;
        }

        [UnityTest]
        public IEnumerator EscapingOpensTheIntermissionInsteadOfTheNextFloor()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            Time.captureFramerate = 60;
            yield return Frames(30);
            Assert.Greater(game.Stats.Seconds, 0.3f, "play time is counted");

            game.Win();
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);
            Assert.IsTrue(game.IsInIntermission);
            Assert.IsFalse(game.IsSimulationRunning, "the maze is frozen behind the intermission");
            Assert.AreEqual(1, game.Run.CurrentFloor, "still floor 1 until the elevator leaves");
            Assert.AreEqual(3, game.Run.CurrentDraft.Count);

            float seconds = game.Stats.Seconds;
            yield return Frames(30);
            Assert.AreEqual(seconds, game.Stats.Seconds, 1e-4f, "the clock stops in the intermission");
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase, "nothing leaves by itself");
        }

        [UnityTest]
        public IEnumerator ReadyNeedsAPerkThenAdvancesToFloorTwoWithTheSameBeltOrder()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Inventory.Slots[0] = PickupType.SmokeGrenade;

            game.Win();
            Assert.AreEqual(PlayerInventory.SlotCount, rig.Inventory.UnlockedSlots, "the belt opens in the first intermission");
            rig.Inventory.Slots[2] = PickupType.LockpickKit;
            Assert.IsTrue(game.SwapSlots(rig, 0, 2));
            Assert.IsTrue(game.MoveSelectedSlot(rig, 1), "the item in hands moves one slot right");
            Assert.AreEqual(1, rig.Inventory.SelectedIndex);
            PickupType[] order = (PickupType[])rig.Inventory.Slots.Clone();

            Assert.IsFalse(game.AdvanceFromIntermission(), "no perk picked yet");
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);

            int pick = StatCardIndex(game.Run);
            CardDefinition card = game.Run.CurrentDraft[pick];
            Assert.IsTrue(game.PickPerk(pick));
            Assert.IsTrue(game.AdvanceFromIntermission());
            yield return null;

            Assert.AreEqual(2, game.Run.CurrentFloor);
            Assert.Contains(card, game.Run.ActiveCards);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase, "tests skip the preview; it starts the next floor");
            Assert.IsTrue(game.IsSimulationRunning);
            CollectionAssert.AreEqual(order, rig.Inventory.Slots, "the next floor starts with the belt as arranged");
            Assert.AreEqual(1, rig.Inventory.SelectedIndex);
            Assert.AreEqual(0f, game.Stats.Seconds, 0.1f, "a new floor starts a new debrief");

            if (card.EffectKind == CardEffectKind.StatMultiplier)
            {
                Assert.AreEqual(card.Multiplier, rig.Stamina.Modifiers.Multiplier(card.TargetStat), 1e-4f,
                    "the perk survives the new floor's reset");
            }
        }

        [UnityTest]
        public IEnumerator TheNextFloorStillAllowsSixteenSecondsInARoom()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            Assert.AreEqual(16f, rig.Pressure.SafeSeconds, "the floor the game opens on");

            game.Win();
            Assert.IsTrue(game.PickPerk(StatCardIndex(game.Run)));
            Assert.IsTrue(game.AdvanceFromIntermission());
            yield return null;

            Assert.AreEqual(2, game.Run.CurrentFloor);
            Assert.AreEqual(16f, rig.Pressure.SafeSeconds, 1e-4f, "a rebuilt floor allows the same (D-041)");
        }

        [UnityTest]
        public IEnumerator CoopSuccessAlsoGoesThroughTheIntermission()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.PlayerEscaped(game.Players[0]);
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual(MatchPhase.Intermission, game.Flow.Phase);

            game.PickPerk(0);
            Assert.IsTrue(game.AdvanceFromIntermission());
            yield return null;
            Assert.AreEqual(2, game.Run.CurrentFloor);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.AreEqual(2, game.Round.AliveCount, "both players are back in for floor 2");
        }

        [UnityTest]
        public IEnumerator DebriefCountsSpikeHitsAndChasesFromTheGame()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            game.Stats.AddSpikeHit();
            game.Stats.AddChase();
            game.Win();
            Assert.AreEqual(1, game.Stats.SpikeHits);
            Assert.AreEqual(1, game.Stats.Chases);
            Assert.AreNotEqual(DebriefGrade.S, Debrief.Grade(game.Stats));

            game.ResetRound();
            Assert.AreEqual(0, game.Stats.SpikeHits, "replaying the floor clears the debrief");
            Assert.AreEqual(1, game.Run.CurrentFloor, "and takes no perk");
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
        }

        private static int CleanseIndex(RunState run)
        {
            for (int i = 0; i < run.CurrentDraft.Count; i++)
            {
                if (run.CurrentDraft[i].EffectKind == CardEffectKind.CleanseInjuryOnFloorStart)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int NonCleanseIndex(RunState run)
        {
            for (int i = 0; i < run.CurrentDraft.Count; i++)
            {
                if (run.CurrentDraft[i].EffectKind != CardEffectKind.CleanseInjuryOnFloorStart)
                {
                    return i;
                }
            }

            return 0;
        }

        [UnityTest]
        public IEnumerator StandardClearsInjuriesAtTheNextFloor()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Stamina.ApplyInjury("spikes");
            game.Win();
            rig.Inventory.Slots[0] = PickupType.MedicalInjector;
            Assert.IsFalse(game.TreatInjuries(rig), "no bandaging on Standard: the injector would be wasted");
            Assert.AreEqual(PickupType.MedicalInjector, rig.Inventory.Slots[0]);

            game.PickPerk(0);
            game.AdvanceFromIntermission();
            yield return null;
            Assert.AreEqual(0, rig.Stamina.InjuryCount);
        }

        [UnityTest]
        public IEnumerator HarshCarriesInjuriesAcrossFloorsAndThroughAReplay()
        {
            yield return Load(1, DifficultyCatalog.Harsh);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.AreSame(DifficultyCatalog.Harsh, game.Run.Difficulty);
            PlayerRig rig = game.Players[0];
            rig.Stamina.ApplyInjury("spikes");
            rig.Stamina.ApplyInjury("spikes");

            game.Win();
            yield return ClearFloorWithoutCleanse(game);
            Assert.AreEqual(2, game.Run.CurrentFloor);
            Assert.AreEqual(2, rig.Stamina.InjuryCount, "Harsh: injuries follow to floor 2");
            Assert.AreEqual(rig.Health.MaxHealth, rig.Health.CurrentHealth, "HP still refills");

            rig.Stamina.ApplyInjury("spikes");
            game.ResetRound();
            yield return null;
            Assert.AreEqual(2, rig.Stamina.InjuryCount, "replaying the floor goes back to what it started with");

            game.Run.MarkDefeat();
            game.ResetRound();
            yield return null;
            Assert.AreEqual(1, game.Run.CurrentFloor);
            Assert.AreEqual(0, rig.Stamina.InjuryCount, "a new run starts clean");
            Assert.AreSame(DifficultyCatalog.Harsh, game.Run.Difficulty);
        }

        private static IEnumerator ClearFloorWithoutCleanse(GrayboxGame game)
        {
            game.PickPerk(NonCleanseIndex(game.Run));
            Assert.IsTrue(game.AdvanceFromIntermission());
            yield return null;
        }

        [UnityTest]
        public IEnumerator HarshBandagingInTheIntermissionUsesAnInjector()
        {
            yield return Load(1, DifficultyCatalog.Harsh);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];
            rig.Stamina.ApplyInjury("spikes");
            rig.Health.InvulnerabilitySeconds = 0f;
            rig.Health.TakeDamage(50, "test");

            Assert.IsFalse(game.TreatInjuries(rig), "only in the intermission");
            game.Win();
            Assert.IsFalse(game.TreatInjuries(rig), "no injector on the belt");
            rig.Inventory.Slots[3] = PickupType.MedicalInjector;
            int hp = rig.Health.CurrentHealth;
            Assert.IsTrue(game.TreatInjuries(rig));
            Assert.AreEqual(0, rig.Stamina.InjuryCount);
            Assert.AreEqual(hp + ItemTuning.MedicalInjectorHeal, rig.Health.CurrentHealth, "same as using it in the maze: +35 HP");
            Assert.AreEqual(PickupType.None, rig.Inventory.Slots[3], "the injector is used up");
            Assert.IsFalse(game.TreatInjuries(rig), "nothing left to treat");

            yield return ClearFloorWithoutCleanse(game);
            Assert.AreEqual(0, rig.Stamina.InjuryCount, "treated injuries stay gone on the next floor");
        }

        [UnityTest]
        public IEnumerator TheCleanseCardDropsCarriedInjuriesOnHarsh()
        {
            yield return Load(1, DifficultyCatalog.Harsh);
            GrayboxGame game = GrayboxGame.Instance;
            PlayerRig rig = game.Players[0];

            // Clear floors until the cleanse card is offered (the draft is random).
            int cleanse = -1;
            for (int floor = 0; floor < 12 && cleanse < 0; floor++)
            {
                rig.Stamina.ApplyInjury("spikes");
                game.Win();
                cleanse = CleanseIndex(game.Run);
                if (cleanse < 0)
                {
                    yield return ClearFloorWithoutCleanse(game);
                }
            }

            if (cleanse < 0)
            {
                Assert.Inconclusive("the cleanse card was never dealt");
            }

            Assert.Greater(rig.Stamina.InjuryCount, 0);
            game.PickPerk(cleanse);
            game.AdvanceFromIntermission();
            yield return null;
            Assert.AreEqual(0, rig.Stamina.InjuryCount, "the cleanse card clears carried injuries at the floor start");
            Assert.AreEqual(0, rig.CarriedInjuries.Count);
        }

        [UnityTest]
        public IEnumerator TheDifficultyIsLockedOncePlayBeginsAndFreeAgainBackOnTheMenu()
        {
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            Assert.IsTrue(game.Run.HasStarted, "tests start in play");
            Assert.IsFalse(game.SetDifficulty(DifficultyCatalog.Harsh), "locked during the run");

            game.OnPlayerDown("test");
            yield return null;
            Assert.IsFalse(game.Run.SetDifficulty(DifficultyCatalog.Harsh), "still the same run after a catch");
        }

        [UnityTest]
        public IEnumerator BackToTheMenuPastFloorOneStartsANewRun()
        {
            yield return Load(2);
            GrayboxGame game = GrayboxGame.Instance;
            game.PlayerEscaped(game.Players[0]);
            game.PlayerEscaped(game.Players[1]);
            game.PickPerk(0);
            game.AdvanceFromIntermission();
            yield return null;
            Assert.AreEqual(2, game.Run.CurrentFloor);

            game.OnPlayerDown(game.Players[0], "test");
            game.OnPlayerDown(game.Players[1], "test");
            Assert.AreEqual(MatchPhase.Over, game.Flow.Phase);
            game.BackToMenu();
            yield return null;

            Assert.AreEqual(MatchPhase.ModeSelect, game.Flow.Phase);
            Assert.AreEqual(1, game.Run.CurrentFloor, "a new run from floor 1");
            Assert.AreEqual(0, game.Run.ActiveCards.Count);
            Assert.IsFalse(game.Run.HasStarted);
            Assert.IsTrue(game.SetDifficulty(DifficultyCatalog.Harsh), "the menu can choose again");
            Assert.AreEqual(0, Object.FindObjectsOfType<OniController>().Length, "onis come with the next match");

            game.SelectPlayers(1);
            game.SetReady(0, true);
            Assert.AreEqual(MatchPhase.Playing, game.Flow.Phase);
            Assert.IsTrue(game.Run.HasStarted);
            Assert.AreEqual(2, Object.FindObjectsOfType<OniController>().Length, "floor 1's pair, not more");
        }
    }
}
