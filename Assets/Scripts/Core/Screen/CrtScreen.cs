using System;

namespace HideNSeek.Core
{
    /// <summary>Where the tube is in its power cycle. Look only: no rule reads it (D-039).</summary>
    public enum CrtPowerPhase
    {
        Off,
        WarmUp,
        On,
        Collapse,
        Afterglow
    }

    /// <summary>What the image effect needs from the power cycle this frame.</summary>
    public struct CrtPowerFrame
    {
        /// <summary>Brightness of the electron beam, 0..1; above 1 during the warm-up overshoot.</summary>
        public float Beam;

        /// <summary>How far the picture has squeezed into one horizontal line, 0..1.</summary>
        public float Collapse;

        /// <summary>Phosphor glow left after the beam stops, 0..1 (only during a collapse, never while on).</summary>
        public float Afterglow;

        /// <summary>Height of the collapsed line, 0..1.</summary>
        public float LineY;
    }

    /// <summary>Durations for the power cycle. Look only: no rule reads it (D-039).</summary>
    public sealed class CrtScreenTuning
    {
        /// <summary>Beam opens from a line to the full picture.</summary>
        public float WarmUpSeconds = 0.45f;

        /// <summary>Brightness pushed past 1 mid warm-up, the way a cold tube flares.</summary>
        public float WarmUpOvershoot = 0.35f;

        /// <summary>Picture squeezes to a line and dims.</summary>
        public float CollapseSeconds = 0.32f;

        /// <summary>Cold phosphor glow after the beam stops.</summary>
        public float AfterglowSeconds = 0.35f;

        /// <summary>How long a source switch reads as lost sync.</summary>
        public float SwitchLossSeconds = 0.12f;

        /// <summary>"Simplified" (and the reduce-motion setting) multiplies every duration by this.</summary>
        public float SimplifiedScale = 0.33f;

        /// <summary>Largest step one tick may advance, so a long frame cannot skip a whole transition.</summary>
        public float MaxFrameStep = 0.1f;

        /// <summary>The power-on self-test text: whole run, from the first line to the end of the fade.</summary>
        public float PostSeconds = 0.9f;

        /// <summary>One self-test line appears this long after the one before it.</summary>
        public float PostLineSeconds = 0.2f;

        /// <summary>The last part of the self-test, spent fading out under the normal HUD.</summary>
        public float PostFadeSeconds = 0.1f;

        /// <summary>Dark beat between the map and the first-person view when a match starts.</summary>
        public float StartBlackSeconds = 0.10f;
    }

    /// <summary>
    /// What the HUD's device chrome shows: the timecode, the blinking REC dot, the self-test lines. Pure, so the
    /// numbers are testable without drawing. Look only: no rule reads it (D-039).
    /// </summary>
    public static class CrtHudRules
    {
        public const int PostLineCount = 3;

        /// <summary>Signal strength is fixed at full in phase one; it joins gameplay in phase two.</summary>
        public const int SignalBars = 4;

        public const float FramesPerSecond = 30f;

        public const string IdleTimecode = "--:--:--:--";

        /// <summary>Hours, minutes, seconds, frames of play time, as a tape counter would show it.</summary>
        public static string Timecode(float seconds)
        {
            if (!(seconds > 0f) || float.IsInfinity(seconds))
            {
                seconds = 0f;
            }

            int whole = (int)seconds;
            int frames = (int)((seconds - whole) * FramesPerSecond);
            if (frames >= (int)FramesPerSecond)
            {
                frames = (int)FramesPerSecond - 1;
            }

            return string.Format("{0:00}:{1:00}:{2:00}:{3:00}", whole / 3600, whole / 60 % 60, whole % 60, frames);
        }

        /// <summary>The REC dot is lit for the first half of every second.</summary>
        public static bool RecLit(float time)
        {
            return time - (float)Math.Floor(time) < 0.5f;
        }

        /// <summary>Self-test lines visible this far into the floor. None in simplified mode or once the test is over.</summary>
        public static int PostLines(float elapsed, bool simplified, CrtScreenTuning tuning)
        {
            if (simplified || !(elapsed >= 0f) || elapsed >= tuning.PostSeconds)
            {
                return 0;
            }

            int lines = (int)(elapsed / tuning.PostLineSeconds) + 1;
            return lines > PostLineCount ? PostLineCount : lines;
        }

        /// <summary>1 while the self-test is up, falling to 0 over its last <see cref="CrtScreenTuning.PostFadeSeconds"/>.</summary>
        public static float PostAlpha(float elapsed, bool simplified, CrtScreenTuning tuning)
        {
            if (simplified || !(elapsed >= 0f) || elapsed >= tuning.PostSeconds)
            {
                return 0f;
            }

            float fadeStart = tuning.PostSeconds - tuning.PostFadeSeconds;
            if (elapsed <= fadeStart || tuning.PostFadeSeconds <= 0f)
            {
                return 1f;
            }

            return 1f - (elapsed - fadeStart) / tuning.PostFadeSeconds;
        }
    }

    /// <summary>
    /// The pure shape of a CRT picture tube turning on and off: a line opens into the picture, the picture squeezes
    /// back into a line, and the phosphor cools for a moment afterwards. No engine types, so it is testable headless.
    /// </summary>
    public static class CrtPowerCurve
    {
        /// <summary>Picture on and steady.</summary>
        public static CrtPowerFrame Steady => new CrtPowerFrame { Beam = 1f, Collapse = 0f, Afterglow = 0f, LineY = 0.5f };

        /// <summary>Tube dark, picture held as a single line.</summary>
        public static CrtPowerFrame Dark => new CrtPowerFrame { Beam = 0f, Collapse = 1f, Afterglow = 0f, LineY = 0.5f };

        /// <summary>
        /// Cold start: the collapsed line opens into the picture over <paramref name="seconds"/>, with the brightness
        /// flaring past 1 before it settles.
        /// </summary>
        public static CrtPowerFrame WarmUp(float elapsed, float seconds, float overshoot)
        {
            float t = Progress(elapsed, seconds);
            float open = Smooth(t, 0.55f);
            float flare = (float)Math.Sin(Math.PI * Unlerp(0.55f, 1f, t));
            return new CrtPowerFrame
            {
                Beam = open + Math.Max(0f, overshoot) * flare,
                Collapse = 1f - Smooth(t, 0.5f),
                Afterglow = 0f,
                LineY = 0.5f
            };
        }

        /// <summary>The picture squeezes into a line and dims; the glow starts only once the beam is gone.</summary>
        public static CrtPowerFrame Collapse(float elapsed, float seconds)
        {
            float t = Progress(elapsed, seconds);
            return new CrtPowerFrame
            {
                Beam = 1f - Smooth(t, 1f),
                Collapse = Smooth(t, 0.75f),
                Afterglow = 0f,
                LineY = 0.5f
            };
        }

        /// <summary>Cold phosphor cooling off on the collapsed line.</summary>
        public static CrtPowerFrame Afterglow(float elapsed, float seconds)
        {
            float t = Progress(elapsed, seconds);
            return new CrtPowerFrame
            {
                Beam = 0f,
                Collapse = 1f,
                Afterglow = 1f - Smooth(t, 1f),
                LineY = 0.5f
            };
        }

        /// <summary>0 before the start, 1 from <paramref name="seconds"/> on; a zero or negative length is instant.</summary>
        private static float Progress(float elapsed, float seconds)
        {
            if (!(seconds > 0f))
            {
                return 1f;
            }

            return Clamp01(elapsed / seconds);
        }

        /// <summary>Smoothstep from 0 to 1 over 0..<paramref name="end"/>.</summary>
        private static float Smooth(float t, float end)
        {
            float x = Unlerp(0f, end, t);
            return x * x * (3f - 2f * x);
        }

        private static float Unlerp(float from, float to, float value)
        {
            if (!(to > from))
            {
                return value >= to ? 1f : 0f;
            }

            return Clamp01((value - from) / (to - from));
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }

    /// <summary>
    /// One screen's power and signal state: off, warming up, on, collapsing, cooling. It is shared by the image effect
    /// (which reads it every frame) and the HUD (which fades its own overlay with it), so the two can never disagree.
    /// Look only: no rule reads it (D-039).
    /// </summary>
    public sealed class CrtScreen
    {
        /// <summary>Off for PlayMode tests that check the picture exactly (set in <c>PlayModeSetUp</c>).</summary>
        public static bool Enabled = true;

        /// <summary>The pause screen's screen-effect option: shorter transitions, and the HUD keeps only the frame and REC.</summary>
        public static bool SimplifiedFx;

        private readonly CrtScreenTuning tuning;
        private float elapsed;
        private float syncLossRaw;
        private float warmUpDelay;

        public CrtScreen(CrtScreenTuning tuning = null)
        {
            this.tuning = tuning ?? new CrtScreenTuning();
            Phase = CrtPowerPhase.On;
            Frame = CrtPowerCurve.Steady;
        }

        public CrtScreenTuning Tuning => tuning;

        public CrtPowerPhase Phase { get; private set; }

        public CrtPowerFrame Frame { get; private set; }

        /// <summary>0 locked, 1 fully lost (the picture has rolled off the vertical hold).</summary>
        public float SyncLoss => Reduced ? syncLossRaw * 0.5f : syncLossRaw;

        /// <summary>Camera pitch in degrees; the glass glare slides with it so the reflection is not a sticker.</summary>
        public float ViewPitch;

        /// <summary>Shortened transitions: the pause screen's screen-effect option, and reduce-motion.</summary>
        public bool Simplified;

        /// <summary>Reduce motion: no brightness flare and a gentler loss of sync.</summary>
        public bool Reduced;

        /// <summary>True once the tube has settled after a warm-up.</summary>
        public bool IsOn => Phase == CrtPowerPhase.On;

        /// <summary>Start the cold start from the collapsed line, after <paramref name="delaySeconds"/> of dark.</summary>
        public void WarmUp(float delaySeconds = 0f)
        {
            elapsed = 0f;
            Frame = CrtPowerCurve.Dark;
            if (delaySeconds > 0f)
            {
                Phase = CrtPowerPhase.Off;
                warmUpDelay = delaySeconds;
                return;
            }

            warmUpDelay = 0f;
            Phase = CrtPowerPhase.WarmUp;
        }

        /// <summary>Squeeze the picture into a line, then cool off and stay dark.</summary>
        public void BeginCollapse()
        {
            warmUpDelay = 0f;
            Phase = CrtPowerPhase.Collapse;
            elapsed = 0f;
        }

        /// <summary>A new source came in (menu to map to player): the picture loses sync and locks again.</summary>
        public void SwitchIn()
        {
            syncLossRaw = 1f;
        }

        /// <summary>Snap to a steady picture; used on reset and by tests.</summary>
        public void Clear()
        {
            Phase = CrtPowerPhase.On;
            Frame = CrtPowerCurve.Steady;
            elapsed = 0f;
            warmUpDelay = 0f;
            syncLossRaw = 0f;
        }

        public void Tick(float dt)
        {
            if (!Enabled)
            {
                Phase = CrtPowerPhase.On;
                Frame = CrtPowerCurve.Steady;
                syncLossRaw = 0f;
                return;
            }

            if (!(dt > 0f) || float.IsInfinity(dt))
            {
                return;
            }

            if (dt > tuning.MaxFrameStep)
            {
                dt = tuning.MaxFrameStep;
            }

            float lossSeconds = Duration(tuning.SwitchLossSeconds);
            if (syncLossRaw > 0f && lossSeconds > 0f)
            {
                syncLossRaw = Math.Max(0f, syncLossRaw - dt / lossSeconds);
            }

            if (Phase == CrtPowerPhase.Off && warmUpDelay > 0f)
            {
                warmUpDelay -= dt;
                if (warmUpDelay <= 0f)
                {
                    warmUpDelay = 0f;
                    Phase = CrtPowerPhase.WarmUp;
                    elapsed = 0f;
                }

                return;
            }

            if (Phase == CrtPowerPhase.On || Phase == CrtPowerPhase.Off)
            {
                Frame = Phase == CrtPowerPhase.On ? CrtPowerCurve.Steady : CrtPowerCurve.Dark;
                return;
            }

            elapsed += dt;
            switch (Phase)
            {
                case CrtPowerPhase.WarmUp:
                {
                    float seconds = Duration(tuning.WarmUpSeconds);
                    Frame = CrtPowerCurve.WarmUp(elapsed, seconds, tuning.WarmUpOvershoot);
                    if (elapsed >= seconds)
                    {
                        Phase = CrtPowerPhase.On;
                        Frame = CrtPowerCurve.Steady;
                    }

                    break;
                }

                case CrtPowerPhase.Collapse:
                {
                    float seconds = Duration(tuning.CollapseSeconds);
                    Frame = CrtPowerCurve.Collapse(elapsed, seconds);
                    if (elapsed >= seconds)
                    {
                        Phase = CrtPowerPhase.Afterglow;
                        elapsed = 0f;
                        Frame = CrtPowerCurve.Afterglow(0f, Duration(tuning.AfterglowSeconds));
                    }

                    break;
                }

                case CrtPowerPhase.Afterglow:
                {
                    float seconds = Duration(tuning.AfterglowSeconds);
                    Frame = CrtPowerCurve.Afterglow(elapsed, seconds);
                    if (elapsed >= seconds)
                    {
                        Phase = CrtPowerPhase.Off;
                        Frame = CrtPowerCurve.Dark;
                    }

                    break;
                }
            }

            if (Reduced)
            {
                // No cold flare and a gentler roll: the same story, told quietly.
                CrtPowerFrame frame = Frame;
                frame.Beam = Math.Min(frame.Beam, 1f);
                frame.Afterglow *= 0.5f;
                Frame = frame;
            }
        }

        /// <summary>How long this transition lasts, after the simplified and reduce-motion shortcuts.</summary>
        private float Duration(float seconds)
        {
            return Simplified || Reduced ? seconds * tuning.SimplifiedScale : seconds;
        }
    }
}
