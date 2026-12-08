using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class GamepadInputTests
    {
        private Gamepad pad;
        private InputSettings.BackgroundBehavior savedBackground;
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;

        [SetUp]
        public void SetUp()
        {
            // Batch mode has no focused game view; without this the virtual pad's events are dropped.
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            pad = InputSystem.AddDevice<Gamepad>();
        }

        [TearDown]
        public void TearDown()
        {
            if (pad != null && pad.added)
            {
                InputSystem.RemoveDevice(pad);
            }

            pad = null;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
        }

        private static void Push(Gamepad target, GamepadState state)
        {
            InputSystem.QueueStateEvent(target, state);
            InputSystem.Update();
        }

        [Test]
        public void TheLeftStickMoves()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState { leftStick = new Vector2(0.6f, 0.8f) });

            PlayerInputFrame frame = input.Read();
            Assert.AreEqual(0.6f, frame.MoveX, 0.02f);
            Assert.AreEqual(0.8f, frame.MoveY, 0.02f);
        }

        [Test]
        public void TheRightStickLooksRightAndUp()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState { rightStick = new Vector2(1f, 0f) });
            Assert.Greater(input.Read().LookX, 0f);

            Push(pad, new GamepadState { rightStick = new Vector2(0f, 1f) });
            Assert.Greater(input.Read().LookY, 0f, "stick up looks up, like the mouse");
        }

        [Test]
        public void ShouldersSprintAndWalk()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.LeftStick));
            PlayerInputFrame frame = input.Read();
            Assert.IsTrue(frame.Sprint);
            Assert.IsFalse(frame.Walk);

            Push(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.DpadDown));
            frame = input.Read();
            Assert.IsTrue(frame.Walk);
            Assert.IsFalse(frame.Sprint);
        }

        [Test]
        public void CrossJumpsOnlyOnThePressFrame()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState().WithButton(GamepadButton.South));
            Assert.IsTrue(input.Read().Jump);

            Push(pad, new GamepadState().WithButton(GamepadButton.South));
            Assert.IsFalse(input.Read().Jump, "held, not pressed again");
        }

        [Test]
        public void CircleTogglesCrouchOnlyOnThePressFrame()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState().WithButton(GamepadButton.East));
            Assert.IsTrue(input.Read().Crouch);

            Push(pad, new GamepadState().WithButton(GamepadButton.East));
            Assert.IsFalse(input.Read().Crouch, "held, not pressed again");
        }

        [Test]
        public void DpadLeansWhileHeld()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState().WithButton(GamepadButton.RightShoulder));
            PlayerInputFrame frame = input.Read();
            Assert.IsTrue(frame.LeanRight);
            Assert.IsFalse(frame.LeanLeft);

            Push(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder));
            frame = input.Read();
            Assert.IsTrue(frame.LeanLeft);
            Assert.IsFalse(frame.LeanRight);
        }

        [Test]
        public void SquarePeeksWhileHeld()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState().WithButton(GamepadButton.West));
            Assert.IsTrue(input.Read().Peek);
            Push(pad, new GamepadState().WithButton(GamepadButton.West));
            Assert.IsTrue(input.Read().Peek);
            Push(pad, new GamepadState());
            Assert.IsFalse(input.Read().Peek);
        }

        [Test]
        public void ReadyPauseAndToggleAreEdgeTriggered()
        {
            GamepadInput input = new GamepadInput(pad);

            Push(pad, new GamepadState().WithButton(GamepadButton.South));
            Assert.IsTrue(input.ReadyPressed());
            Push(pad, new GamepadState().WithButton(GamepadButton.South));
            Assert.IsFalse(input.ReadyPressed());

            Push(pad, new GamepadState().WithButton(GamepadButton.Start));
            Assert.IsTrue(input.PausePressed());
            Push(pad, new GamepadState().WithButton(GamepadButton.Start));
            Assert.IsFalse(input.PausePressed());

            Push(pad, new GamepadState().WithButton(GamepadButton.North));
            Assert.IsTrue(input.ToggleViewPressed());
            Push(pad, new GamepadState().WithButton(GamepadButton.North));
            Assert.IsFalse(input.ToggleViewPressed());
        }

        [Test]
        public void FirstAvailableFindsThePadAndIsNullWithout()
        {
            GamepadInput found = GamepadInput.FirstAvailable();
            Assert.IsNotNull(found);
            Assert.IsTrue(found.Matches(pad));

            InputSystem.RemoveDevice(pad);
            Assert.IsNull(GamepadInput.FirstAvailable());
        }

        [Test]
        public void ARemovedPadReadsAsNoInput()
        {
            GamepadInput input = new GamepadInput(pad);
            Push(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.RightShoulder));
            Assert.IsTrue(input.IsConnected);

            InputSystem.RemoveDevice(pad);
            Assert.IsFalse(input.IsConnected);
            PlayerInputFrame frame = input.Read();
            Assert.AreEqual(0f, frame.MoveX);
            Assert.AreEqual(0f, frame.MoveY);
            Assert.IsFalse(frame.Sprint);
            Assert.IsFalse(input.ReadyPressed());
        }
    }
}
