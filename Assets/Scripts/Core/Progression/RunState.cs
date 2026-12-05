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

        /// <summary>An oni has grabbed someone in this run; the first grab is a safe tutorial one (spec 6.7).</summary>
        public bool HasBeenGrabbed { get; private set; }

        public void MarkGrabbed() => HasBeenGrabbed = true;

        /// <summary>
        /// The tactical utility belt / 4-slot backpack is awarded upon clearing Floor 1, so it is already there in the
        /// intermission after it (before the floor number moves on).
        /// </summary>
        public bool HasTacticalBackpack => CurrentFloor >= 2 || EscapesCount >= 1;

        /// <summary>Draft card picked in the intermission but not confirmed yet; -1 for none.</summary>
        public int PendingDraftIndex { get; private set; } = -1;

        public bool HasPendingDraft => InCardDraft && PendingDraftIndex >= 0 && PendingDraftIndex < CurrentDraft.Count;

        /// <summary>Picked on the menu before the run; kept when a new run starts after a defeat.</summary>
        public DifficultyDefinition Difficulty { get; private set; } = DifficultyCatalog.Default;

        /// <summary>Play has begun on this run's first floor; the difficulty is locked from then on.</summary>
        public bool HasStarted { get; private set; }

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
            PendingDraftIndex = -1;
            HasStarted = false;
            IsRunOver = false;
            HasBeenGrabbed = false;
            Rerolls = 0;
            ActiveCards.Clear();
            CurrentDraft.Clear();
            Intel.Reset();
            CurrentFloorState = new FloorState(1, MasterSeed);
        }

        /// <summary>Floors thrown away and laid out again because a player fell (each gets its own seed).</summary>
        public int Rerolls { get; private set; }

        /// <summary>
        /// The same floor number on a new map: the current floor is replaced by one built from <paramref name="seed"/>. Cards, difficulty,
        /// the escape count and the floor number stay (a fall is not a defeat and not a clear).
        /// </summary>
        public void RerollFloor(ulong seed)
        {
            Rerolls++;
            CurrentFloorState = new FloorState(CurrentFloor, seed);
        }

        /// <summary>Starts the run on this floor instead of the first (tutorial floor 0, test hook and debug starts); only before play has begun.</summary>
        public bool StartAtFloor(int floor)
        {
            if (HasStarted || floor < 0)
            {
                return false;
            }

            CurrentFloor = floor;
            HighestFloor = Math.Max(HighestFloor, floor);
            CurrentFloorState = new FloorState(floor, MasterSeed);
            return true;
        }

        /// <summary>Advances from Floor 0 calibration tutorial into Floor 1 without granting a Floor-1 escape count or card draft.</summary>
        public void CompleteTutorial()
        {
            if (CurrentFloor != 0)
            {
                return;
            }

            CurrentFloor = 1;
            HighestFloor = Math.Max(HighestFloor, 1);
            InCardDraft = false;
            PendingDraftIndex = -1;
            CurrentDraft.Clear();
            CurrentFloorState = new FloorState(1, MasterSeed);
        }

        /// <summary>Changes the difficulty; only before the run's play has begun.</summary>
        public bool SetDifficulty(DifficultyDefinition difficulty)
        {
            if (HasStarted || difficulty == null)
            {
                return false;
            }

            Difficulty = difficulty;
            return true;
        }

        /// <summary>Marks the run as begun (play started on its first floor), which locks the difficulty.</summary>
        public void Begin()
        {
            HasStarted = true;
        }

        public void TriggerFloorClear(IRandom random)
        {
            EscapesCount++;
            InCardDraft = true;
            PendingDraftIndex = -1;
            CurrentDraft = CardDraft.Deal(random, 3, ActiveCards);
        }

        /// <summary>Marks a draft card as the one to take (changeable until <see cref="ConfirmPendingDraft"/>).</summary>
        public bool PickDraftCard(int draftIndex)
        {
            if (!InCardDraft || draftIndex < 0 || draftIndex >= CurrentDraft.Count)
            {
                return false;
            }

            PendingDraftIndex = draftIndex;
            return true;
        }

        /// <summary>Takes the picked card and moves to the next floor; nothing happens without a pick.</summary>
        public CardDefinition ConfirmPendingDraft()
        {
            if (!HasPendingDraft)
            {
                return null;
            }

            CardDefinition card = CurrentDraft[PendingDraftIndex];
            SelectDraftCard(PendingDraftIndex);
            return card;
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
            PendingDraftIndex = -1;

            CurrentFloor++;
            if (CurrentFloor > HighestFloor)
            {
                HighestFloor = CurrentFloor;
            }

            CurrentFloorState = new FloorState(CurrentFloor, MasterSeed);
        }

        /// <summary>Drops the open draft without taking a card (the floor is replayed instead of left).</summary>
        public void CancelDraft()
        {
            InCardDraft = false;
            PendingDraftIndex = -1;
            CurrentDraft.Clear();
        }

        public void MarkDefeat()
        {
            IsRunOver = true;
            InCardDraft = false;
            PendingDraftIndex = -1;
            CurrentDraft.Clear();
        }
    }
}
