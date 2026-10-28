using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>
    /// Pure C# model managing an entire endless run session across floors.
    /// Resets only when the run ends (all players caught).
    /// </summary>
    public sealed class RunState
    {
        public ulong MasterSeed { get; private set; }
        public int CurrentFloor { get; private set; } = 1;
        public int HighestFloor { get; private set; } = 1;
        public int EscapesCount { get; private set; }
        public bool InCardDraft { get; private set; }
        public bool IsRunOver { get; private set; }

        /// <summary>The tactical utility belt / 4-slot backpack is awarded upon clearing Floor 1.</summary>
        public bool HasTacticalBackpack => CurrentFloor >= 2;

        public List<CardDefinition> ActiveCards { get; } = new List<CardDefinition>();
        public List<CardDefinition> CurrentDraft { get; private set; } = new List<CardDefinition>();
        public FloorState CurrentFloorState { get; private set; }
        public MapIntel Intel { get; } = new MapIntel();

        public RunState(ulong masterSeed)
        {
            Reset(masterSeed);
        }

        public void Reset(ulong newSeed)
        {
            MasterSeed = newSeed;
            CurrentFloor = 1;
            EscapesCount = 0;
            InCardDraft = false;
            IsRunOver = false;
            ActiveCards.Clear();
            CurrentDraft.Clear();
            Intel.Reset();
            CurrentFloorState = new FloorState(1, MasterSeed);
        }

        public void TriggerFloorClear(IRandom random)
        {
            EscapesCount++;
            InCardDraft = true;
            CurrentDraft = CardDraft.Deal(random, 3, ActiveCards);
        }

        public void SelectDraftCard(int draftIndex)
        {
            if (!InCardDraft || draftIndex < 0 || draftIndex >= CurrentDraft.Count)
            {
                return;
            }

            CardDefinition selected = CurrentDraft[draftIndex];
            ActiveCards.Add(selected);
            Intel.ApplyCard(selected);
            CurrentDraft.Clear();
            InCardDraft = false;

            CurrentFloor++;
            if (CurrentFloor > HighestFloor)
            {
                HighestFloor = CurrentFloor;
            }

            CurrentFloorState = new FloorState(CurrentFloor, MasterSeed);
        }

        public void MarkDefeat()
        {
            IsRunOver = true;
            InCardDraft = false;
            CurrentDraft.Clear();
        }
    }
}
