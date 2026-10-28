using System;

namespace HideNSeek.Core
{
    public enum ExtractionStage
    {
        Locked = 0,
        Lockpicking = 1,
        Opening = 2,
        Escaping = 3
    }

    /// <summary>
    /// Pure C# model managing the extraction security gate, lockpicking process,
    /// emergency alarm countdown, and escape readiness.
    /// </summary>
    public sealed class ExtractionState
    {
        public ExtractionStage Stage { get; private set; } = ExtractionStage.Locked;

        public float PickProgress { get; private set; } = 0f;
        public float BaseLockpickSeconds { get; set; } = 4.0f;
        public float ToolkitLockpickSeconds { get; set; } = 1.5f;
        public float GateCountdownSeconds { get; set; } = 10.0f;
        public float RemainingGateSeconds { get; private set; } = 10.0f;
        public float GateOpenRatio { get; private set; } = 0f;

        public bool IsLocked => Stage == ExtractionStage.Locked || Stage == ExtractionStage.Lockpicking;
        public bool IsAlarmActive => Stage == ExtractionStage.Opening;
        public bool IsGateFullyOpen => Stage == ExtractionStage.Escaping;

        public bool CanStartLockpicking(int hairpinCount, bool hasToolkit)
        {
            if (Stage != ExtractionStage.Locked && Stage != ExtractionStage.Lockpicking)
            {
                return false;
            }

            return hasToolkit || hairpinCount > 0;
        }

        public void UpdateLockpicking(float deltaTime, bool isInteracting, bool hasToolkit, ref int hairpinCount, out bool justUnlocked)
        {
            justUnlocked = false;

            if (Stage != ExtractionStage.Locked && Stage != ExtractionStage.Lockpicking)
            {
                return;
            }

            if (!hasToolkit && hairpinCount <= 0)
            {
                // Cannot pick without pins or toolkit; decay any existing progress
                Stage = ExtractionStage.Locked;
                PickProgress = Math.Max(0f, PickProgress - 0.5f * deltaTime);
                return;
            }

            if (isInteracting)
            {
                Stage = ExtractionStage.Lockpicking;
                float duration = hasToolkit ? ToolkitLockpickSeconds : BaseLockpickSeconds;
                float rate = duration > 0.001f ? (1.0f / duration) : 100f;
                PickProgress += rate * deltaTime;

                if (PickProgress >= 1.0f)
                {
                    PickProgress = 1.0f;
                    if (!hasToolkit)
                    {
                        hairpinCount = Math.Max(0, hairpinCount - 1);
                    }

                    Stage = ExtractionStage.Opening;
                    RemainingGateSeconds = GateCountdownSeconds;
                    GateOpenRatio = 0f;
                    justUnlocked = true;
                }
            }
            else
            {
                // Player let go or moved away: gradual decay so brief adjustments don't wipe progress completely
                PickProgress = Math.Max(0f, PickProgress - 0.25f * deltaTime);
                if (PickProgress <= 0.001f)
                {
                    PickProgress = 0f;
                    Stage = ExtractionStage.Locked;
                }
            }
        }

        public void UpdateGate(float deltaTime, out bool justOpened)
        {
            justOpened = false;

            if (Stage != ExtractionStage.Opening)
            {
                return;
            }

            RemainingGateSeconds -= deltaTime;
            if (RemainingGateSeconds <= 0f)
            {
                RemainingGateSeconds = 0f;
                GateOpenRatio = 1.0f;
                Stage = ExtractionStage.Escaping;
                justOpened = true;
            }
            else
            {
                GateOpenRatio = Math.Min(1.0f, Math.Max(0f, 1.0f - (RemainingGateSeconds / GateCountdownSeconds)));
            }
        }

        public void ForceUnlockAndOpen()
        {
            Stage = ExtractionStage.Escaping;
            PickProgress = 1.0f;
            RemainingGateSeconds = 0f;
            GateOpenRatio = 1.0f;
        }

        public void Reset()
        {
            Stage = ExtractionStage.Locked;
            PickProgress = 0f;
            RemainingGateSeconds = GateCountdownSeconds;
            GateOpenRatio = 0f;
        }
    }
}
