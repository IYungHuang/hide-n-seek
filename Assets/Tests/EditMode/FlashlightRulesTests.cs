using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    /// <summary>The flashlight's button and the light it throws (B-037, the user's picks 2026-11-09).</summary>
    public class FlashlightRulesTests
    {
        [Test]
        public void ATapTogglesAHoldStrobes()
        {
            // Released under the tap time: the lamp toggles.
            Assert.AreEqual(FlashlightAction.Toggle, FlashlightRules.Press(false, true, 0.1f, false));
            // Still down and under the tap time: nothing yet.
            Assert.AreEqual(FlashlightAction.None, FlashlightRules.Press(true, true, 0.1f, false));
            // Down for the tap time: the strobe goes off while the button is still held.
            Assert.AreEqual(FlashlightAction.Strobe, FlashlightRules.Press(true, true, FlashlightRules.TapSeconds, false));
            // Nothing is happening with the button up.
            Assert.AreEqual(FlashlightAction.None, FlashlightRules.Press(false, false, 0f, false));
            // A long press whose strobe was never seen while it was held (one very long frame) still strobes on release, never toggles.
            Assert.AreEqual(FlashlightAction.Strobe, FlashlightRules.Press(false, true, 0.5f, false));
        }

        [Test]
        public void HoldingDoesNotStrobeAgain()
        {
            Assert.AreEqual(FlashlightAction.None, FlashlightRules.Press(true, true, 1.5f, true), "still held after the strobe");
            Assert.AreEqual(FlashlightAction.None, FlashlightRules.Press(false, true, 1.5f, true), "and nothing on the release");
            Assert.AreEqual(FlashlightAction.None, FlashlightRules.Press(false, true, 0.05f, true), "a press that strobed never toggles");
        }

        [Test]
        public void TheTapTimeIsTheThrowsTapTime()
        {
            Assert.AreEqual(new ThrowTuning().TapSeconds, FlashlightRules.TapSeconds, "the same 0.2 s the use button already means");
        }

        [Test]
        public void LightFallsWithTheSquareOfDistance()
        {
            float near = FlashlightRules.Illuminance(1f, 2f, 0f, 40f, 0f);
            float far = FlashlightRules.Illuminance(1f, 4f, 0f, 40f, 0f);
            Assert.AreEqual(0.25f, near, 1e-5f);
            Assert.AreEqual(near / 4f, far, 1e-6f, "twice as far, a quarter as bright");
            Assert.AreEqual(near * 6f, FlashlightRules.Illuminance(FlashlightRules.StrobeIntensity, 2f, 0f, 40f, 0f), 1e-5f, "the strobe is six times the lamp");
            Assert.AreEqual(1f / (0.3f * 0.3f), FlashlightRules.Illuminance(1f, 0f, 0f, 40f, 0f), 1e-3f, "closer than 0.3 m counts as 0.3 m, not infinity");
        }

        [Test]
        public void OutsideTheBeamIsDark()
        {
            Assert.AreEqual(0f, FlashlightRules.Illuminance(1f, 3f, 20f, 40f, 0f), "on the edge of the cone");
            Assert.AreEqual(0f, FlashlightRules.Illuminance(1f, 3f, 90f, 40f, 0f));
            float axis = FlashlightRules.Illuminance(1f, 3f, 0f, 40f, 0f);
            float half = FlashlightRules.Illuminance(1f, 3f, 10f, 40f, 0f);
            float rim = FlashlightRules.Illuminance(1f, 3f, 19f, 40f, 0f);
            Assert.Greater(axis, half);
            Assert.Greater(half, rim);
            Assert.AreEqual(axis * 0.5f, half, 1e-5f, "halfway to the rim it has lost half");
            Assert.Greater(rim, 0f);
        }

        [Test]
        public void SmokeDimsTheLight()
        {
            float clear = FlashlightRules.Illuminance(1f, 3f, 0f, 40f, 0f);
            float smoky = FlashlightRules.Illuminance(1f, 3f, 0f, 40f, 2f);
            Assert.AreEqual(clear * (float)System.Math.Exp(-2.0), smoky, 1e-6f, "optical depth 2 leaves e^-2");
            Assert.AreEqual(clear, FlashlightRules.Illuminance(1f, 3f, 0f, 40f, -1f), 1e-6f, "no negative depth brightens it");
        }

        [Test]
        public void AStrobeDazzlesAtSixMetresNotAtTen()
        {
            float six = FlashlightRules.Illuminance(FlashlightRules.StrobeIntensity, 6f, 0f, FlashlightRules.StrobeAngle, 0f);
            float ten = FlashlightRules.Illuminance(FlashlightRules.StrobeIntensity, 10f, 0f, FlashlightRules.StrobeAngle, 0f);
            Assert.GreaterOrEqual(six, FlashlightRules.DazzleLux);
            Assert.Less(ten, FlashlightRules.DazzleLux);
        }

        [Test]
        public void TheNormalLampLightsAWallToAboutSevenMetresAndIsSeenFurtherThanThat()
        {
            Assert.GreaterOrEqual(FlashlightRules.Illuminance(FlashlightRules.NormalIntensity, 6.9f, 0f, FlashlightRules.BeamAngle, 0f), FlashlightRules.SpotNoticeLux);
            Assert.Less(FlashlightRules.Illuminance(FlashlightRules.NormalIntensity, 7.5f, 0f, FlashlightRules.BeamAngle, 0f), FlashlightRules.SpotNoticeLux);
            Assert.GreaterOrEqual(FlashlightRules.Illuminance(FlashlightRules.NormalIntensity, 13f, 0f, FlashlightRules.BeamAngle, 0f), FlashlightRules.LampNoticeLux,
                "looking at the lamp is more sensitive than looking at what it lights");
            Assert.Less(FlashlightRules.LampNoticeLux, FlashlightRules.SpotNoticeLux);
            Assert.Less(FlashlightRules.SpotNoticeLux, FlashlightRules.DazzleLux);
        }
    }

    /// <summary>What the brain does with a lit spot an oni saw (B-037).</summary>
    public class OniBrainLightTests
    {
        private const float Dt = 0.1f;
        private readonly HoneycombLayout layout = new HoneycombLayout(4, 4);

        private OniBrain NewBrain(RoomId start)
        {
            OniBrain brain = new OniBrain(layout, new SeededRandom(3), new OniTuning());
            brain.Reset(start);
            return brain;
        }

        private static readonly List<PlayerObservation> Nobody = new List<PlayerObservation>();

        [Test]
        public void ALitSpotSendsTheOniToLookAtItsRoom()
        {
            OniBrain brain = NewBrain(new RoomId(0, 0));
            RoomId spot = new RoomId(2, 0);
            brain.SeeLight(spot);
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), Nobody);
            Assert.AreEqual(OniState.Investigate, intent.State);
            Assert.AreEqual(new RoomId(1, 0), intent.NextRoom, "the first step toward it");

            // It keeps looking after the glimpse is gone (a search, like for a heard door).
            intent = brain.Tick(Dt, new RoomId(0, 0), Nobody);
            Assert.AreEqual(OniState.Investigate, intent.State);
        }

        [Test]
        public void ASeenPlayerOutranksALitSpot()
        {
            OniBrain brain = NewBrain(new RoomId(0, 0));
            brain.SeeLight(new RoomId(2, 0));
            PlayerObservation seen = new PlayerObservation { PlayerId = 0, Room = new RoomId(0, 1), Distance = 5f, Visible = true, NoiseLevel = 0.05f };
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation> { seen });
            Assert.AreEqual(OniState.Chase, intent.State);
        }

        [Test]
        public void AFreshChaseMemoryOnlyHearsALightWhereThePlayerWasLast()
        {
            OniBrain brain = NewBrain(new RoomId(0, 0));
            PlayerObservation seen = new PlayerObservation { PlayerId = 0, Room = new RoomId(0, 1), Distance = 5f, Visible = true, NoiseLevel = 0.05f };
            brain.Tick(Dt, new RoomId(0, 0), new List<PlayerObservation> { seen });
            brain.SeeLight(new RoomId(3, 0));
            OniIntent intent = brain.Tick(Dt, new RoomId(0, 0), Nobody);
            Assert.AreEqual(OniState.Chase, intent.State, "it goes on after the player it saw, not after a light elsewhere");
            Assert.AreEqual(new RoomId(0, 1), intent.NextRoom);
        }

        [Test]
        public void ALightIsAGlimpseNotAMemoryOfTheNextFrames()
        {
            OniBrain brain = NewBrain(new RoomId(0, 0));
            brain.SeeLight(new RoomId(1, 0));
            brain.Tick(Dt, new RoomId(0, 0), Nobody);
            OniBrain other = NewBrain(new RoomId(0, 0));
            OniIntent plain = other.Tick(Dt, new RoomId(0, 0), Nobody);
            Assert.AreEqual(OniState.Patrol, plain.State, "no light, no search");
        }
    }
}
