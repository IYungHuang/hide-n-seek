using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class GamepadBindingsTests
    {
        [Test]
        public void DefaultsToDualSenseLabels()
        {
            var profile = new GamepadBindingProfile();
            Assert.AreEqual(GamepadGlyphStyle.DualSense, profile.GlyphStyle);
            Assert.AreEqual("[✕]", profile.ActionLabel(GameAction.Jump, true));
            Assert.AreEqual("[○]", profile.ActionLabel(GameAction.Crouch, true));
            Assert.AreEqual("[□]", profile.ActionLabel(GameAction.PeekInteract, true));
            Assert.AreEqual("[△]", profile.ActionLabel(GameAction.MapStatus, true));
            Assert.AreEqual("[L3]", profile.ActionLabel(GameAction.Sprint, true));
            Assert.AreEqual("[R3]", profile.ActionLabel(GameAction.WallHug, true));
            Assert.AreEqual("[L1]", profile.ActionLabel(GameAction.LeanLeft, true));
            Assert.AreEqual("[R1]", profile.ActionLabel(GameAction.LeanRight, true));
            Assert.AreEqual("[↓]", profile.ActionLabel(GameAction.Walk, true));
            Assert.AreEqual("[R2]", profile.ActionLabel(GameAction.UseItem, true));
            Assert.AreEqual("[L2]", profile.ActionLabel(GameAction.Grip, true));
            Assert.AreEqual("[V]", profile.ActionLabel(GameAction.WallHug, false));
        }

        [Test]
        public void SupportsXboxAndSwitchGlyphStyles()
        {
            Assert.AreEqual("[A]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.South, GamepadGlyphStyle.Xbox));
            Assert.AreEqual("[LB]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.LeftShoulder, GamepadGlyphStyle.Xbox));
            Assert.AreEqual("[LS]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.LeftStick, GamepadGlyphStyle.Xbox));

            Assert.AreEqual("[B]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.South, GamepadGlyphStyle.Switch));
            Assert.AreEqual("[ZL]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.LeftTrigger, GamepadGlyphStyle.Switch));
            Assert.AreEqual("[+]", GamepadBindingProfile.ButtonLabel(GamepadButtonId.Start, GamepadGlyphStyle.Switch));
        }

        [Test]
        public void SettingConflictSwapsButtons()
        {
            var profile = new GamepadBindingProfile();
            Assert.AreEqual(GamepadButtonId.South, profile.Get(GameAction.Jump));
            Assert.AreEqual(GamepadButtonId.East, profile.Get(GameAction.Crouch));

            profile.Set(GameAction.Jump, GamepadButtonId.East);

            Assert.AreEqual(GamepadButtonId.East, profile.Get(GameAction.Jump));
            Assert.AreEqual(GamepadButtonId.South, profile.Get(GameAction.Crouch));
        }

        [Test]
        public void ResetAndSerializeRoundtrip()
        {
            var profile = new GamepadBindingProfile();
            profile.GlyphStyle = GamepadGlyphStyle.Xbox;
            profile.Set(GameAction.WallHug, GamepadButtonId.DpadUp);
            string serialized = profile.Serialize();

            var loaded = new GamepadBindingProfile();
            loaded.Deserialize(serialized);

            Assert.AreEqual(GamepadGlyphStyle.Xbox, loaded.GlyphStyle);
            Assert.AreEqual(GamepadButtonId.DpadUp, loaded.Get(GameAction.WallHug));
            Assert.AreEqual("[↑]", loaded.ActionLabel(GameAction.WallHug, true));

            loaded.ResetDefaults();
            Assert.AreEqual(GamepadButtonId.RightStick, loaded.Get(GameAction.WallHug));
            Assert.AreEqual(GamepadButtonId.LeftStick, loaded.Get(GameAction.Sprint));
        }
    }
}
