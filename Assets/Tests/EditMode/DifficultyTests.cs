using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class DifficultyTests
    {
        [Test]
        public void TheCatalogHoldsStandardThenHarshWithStableIds()
        {
            Assert.AreEqual(2, DifficultyCatalog.All.Count);
            Assert.AreSame(DifficultyCatalog.Standard, DifficultyCatalog.Default);
            Assert.AreSame(DifficultyCatalog.Harsh, DifficultyCatalog.Find("harsh"), "saves and unlocks refer to the id");
            Assert.AreSame(DifficultyCatalog.Standard, DifficultyCatalog.Find("standard"));
            Assert.IsNull(DifficultyCatalog.Find("nope"));
            Assert.AreSame(DifficultyCatalog.Harsh, DifficultyCatalog.Next(DifficultyCatalog.Standard));
            Assert.AreSame(DifficultyCatalog.Standard, DifficultyCatalog.Next(DifficultyCatalog.Harsh), "wraps round");
        }

        [Test]
        public void StandardStartsEveryFloorCleanAndHarshCarriesInjuries()
        {
            DifficultyDefinition standard = DifficultyCatalog.Standard;
            Assert.IsFalse(standard.InjuriesCarryOver);
            Assert.IsFalse(standard.IntermissionTreatment, "nothing to treat when the next floor clears it anyway");
            Assert.IsTrue(standard.RefillHealthEachFloor);

            DifficultyDefinition harsh = DifficultyCatalog.Harsh;
            Assert.IsTrue(harsh.InjuriesCarryOver);
            Assert.IsTrue(harsh.IntermissionTreatment);
            Assert.IsTrue(harsh.RefillHealthEachFloor, "HP still refills on Harsh; no refill is for a later difficulty");
        }

        [Test]
        public void TheDifficultyLocksWhenPlayBeginsAndANewRunUnlocksIt()
        {
            RunState run = new RunState(3UL);
            Assert.AreSame(DifficultyCatalog.Standard, run.Difficulty);
            Assert.IsTrue(run.SetDifficulty(DifficultyCatalog.Harsh));
            Assert.IsFalse(run.SetDifficulty(null));

            run.Begin();
            Assert.IsTrue(run.HasStarted);
            Assert.IsFalse(run.SetDifficulty(DifficultyCatalog.Standard), "locked once the run is under way");

            run.MarkDefeat();
            run.Reset(4UL);
            Assert.AreSame(DifficultyCatalog.Harsh, run.Difficulty, "a new run keeps the last choice");
            Assert.IsFalse(run.HasStarted);
            Assert.IsTrue(run.SetDifficulty(DifficultyCatalog.Standard), "and can change it before play begins");
        }

        [Test]
        public void InjuryRecordsRoundTripThroughModifiers()
        {
            StatModifiers modifiers = new StatModifiers();
            Injuries.Apply(modifiers, "spikes");
            Injuries.Apply(modifiers, "oni");
            List<InjuryRecord> records = InjuryRecords.Read(modifiers);
            Assert.AreEqual(2, records.Count, "one record per injury, not per modifier");
            Assert.AreEqual("spikes", records[0].Source);
            Assert.AreEqual("oni", records[1].Source);

            StatModifiers next = new StatModifiers();
            InjuryRecords.Apply(next, records);
            Assert.AreEqual(2, Injuries.Count(next));
            Assert.AreEqual(modifiers.Multiplier(StatId.MoveSpeed), next.Multiplier(StatId.MoveSpeed), 1e-6f);
        }

        private static RunState RunOn(DifficultyDefinition difficulty, params CardDefinition[] cards)
        {
            RunState run = new RunState(9UL);
            run.SetDifficulty(difficulty);
            run.ActiveCards.AddRange(cards);
            return run;
        }

        private static StatModifiers Injured(int count)
        {
            StatModifiers modifiers = new StatModifiers();
            for (int i = 0; i < count; i++)
            {
                Injuries.Apply(modifiers, "spikes");
            }

            return modifiers;
        }

        [Test]
        public void OnlyHarshCarriesInjuriesToTheNextFloor()
        {
            Assert.AreEqual(0, FloorStart.Carry(Injured(2), DifficultyCatalog.Standard).Count);
            Assert.AreEqual(2, FloorStart.Carry(Injured(2), DifficultyCatalog.Harsh).Count);
            Assert.AreEqual(0, FloorStart.Carry(null, DifficultyCatalog.Harsh).Count);
        }

        [Test]
        public void FloorStartReappliesCardsThenCarriedInjuries()
        {
            CardDefinition fast = new CardDefinition("Fast", "f", "", CardEffectKind.StatMultiplier, StatId.MoveSpeed, 1.2f);
            List<InjuryRecord> carried = FloorStart.Carry(Injured(1), DifficultyCatalog.Harsh);

            StatModifiers harsh = new StatModifiers();
            FloorStart.Apply(harsh, RunOn(DifficultyCatalog.Harsh, fast), carried);
            Assert.AreEqual(1, Injuries.Count(harsh));
            Assert.AreEqual(1.2f * Injuries.SpeedMultiplier, harsh.Multiplier(StatId.MoveSpeed), 1e-5f);

            StatModifiers standard = new StatModifiers();
            FloorStart.Apply(standard, RunOn(DifficultyCatalog.Standard, fast), carried);
            Assert.AreEqual(0, Injuries.Count(standard), "Standard ignores anything carried");
            Assert.AreEqual(1.2f, standard.Multiplier(StatId.MoveSpeed), 1e-5f, "the perk survives either way");
        }

        [Test]
        public void TheCleanseCardDropsCarriedInjuriesForGood()
        {
            CardDefinition cleanse = new CardDefinition("Cleanse", "c", "", CardEffectKind.CleanseInjuryOnFloorStart);
            List<InjuryRecord> carried = FloorStart.Carry(Injured(2), DifficultyCatalog.Harsh);
            StatModifiers modifiers = new StatModifiers();
            FloorStart.Apply(modifiers, RunOn(DifficultyCatalog.Harsh, cleanse), carried);
            Assert.AreEqual(0, Injuries.Count(modifiers));
            Assert.AreEqual(0, carried.Count, "a replay of the floor does not bring them back");
        }
    }
}
