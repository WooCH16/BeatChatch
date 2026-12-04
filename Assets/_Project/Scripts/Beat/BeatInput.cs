using System;
using BeatCatch.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeatCatch.Beat
{
    // The battle's input, from the Beat action map: keyboard and mouse or a gamepad (bindings in GameInputActions).
    // Command keys are queued with the time their event happened, so a slow frame does not push a press off the beat.
    public sealed class BeatInput : IDisposable
    {
        // Right stick, full tilt, turns the camera about as fast as moving the mouse this many pixels per second.
        private const float StickPixelsPerSec = 600f;

        private readonly GameInputActions actions = new();
        private readonly InputAction[] commands;
        private readonly Action<InputAction.CallbackContext>[] handlers = new Action<InputAction.CallbackContext>[4];
        private int pendingKey = -1;
        private double pendingTime;
        // Skips the first-fight tutorial: Enter, or the gamepad's left shoulder (south is the ↓ command). Built here
        // rather than in GameInputActions so it works without regenerating the wrapper; it can move there later.
        private readonly InputAction skipTutorial = new("SkipTutorial", InputActionType.Button);
        // Left click or the gamepad's right trigger: the shot that opens a fight (the capture ball is Throw, E). Built here
        // like skipTutorial.
        private readonly InputAction fire = new("Fire", InputActionType.Button);
        // Talks to the guide at the camp and turns the pages of what they say: F, or pressing the right stick. Built here
        // like the two above.
        private readonly InputAction interact = new("Interact", InputActionType.Button);

        public BeatInput()
        {
            var b = actions.Beat;
            commands = new[] { b.CmdLeft, b.CmdUp, b.CmdRight, b.CmdDown };
            for (int i = 0; i < commands.Length; i++)
            {
                int key = i;
                // Only the first command key of a frame counts; a second one on the same beat would be rejected anyway.
                handlers[i] = ctx => { if (pendingKey < 0) { pendingKey = key; pendingTime = ctx.time; } };
                commands[i].performed += handlers[i];
            }
            skipTutorial.AddBinding("<Keyboard>/enter");
            skipTutorial.AddBinding("<Gamepad>/leftShoulder");
            fire.AddBinding("<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");
            interact.AddBinding("<Keyboard>/f");
            interact.AddBinding("<Gamepad>/rightStickPress");
        }

        public void Enable() { actions.Beat.Enable(); skipTutorial.Enable(); fire.Enable(); interact.Enable(); }
        public void Disable() { actions.Beat.Disable(); skipTutorial.Disable(); fire.Disable(); interact.Disable(); }

        // The command key (0..3 = left, up, right, down) pressed since the last EndFrame, or -1; `inputTime` is its
        // event time on the InputState clock.
        public int TakeCommand(out double inputTime)
        {
            int key = pendingKey;
            inputTime = pendingTime;
            pendingKey = -1;
            return key;
        }

        public void EndFrame() => pendingKey = -1;

        public bool Throw => actions.Beat.Throw.WasPressedThisFrame();
        public bool Fire => fire.WasPressedThisFrame();
        public bool Pause => actions.Beat.Pause.WasPressedThisFrame();
        public bool Escape => actions.Beat.Dex.WasPressedThisFrame();   // ESC (the action keeps its old name)
        public bool Title => actions.Beat.Title.WasPressedThisFrame();
        public bool StartGame => actions.Beat.StartGame.WasPressedThisFrame();
        public bool SkipTutorial => skipTutorial.WasPressedThisFrame();
        public bool Interact => interact.WasPressedThisFrame();

        // WASD or the left stick: x = sideways (A/D), y = forward / back along the camera (W/S). Shift held runs.
        public Vector2 Move => actions.Beat.Move.ReadValue<Vector2>();
        public bool Run => actions.Beat.Run.IsPressed();

        // Mouse movement this frame in pixels, plus the right stick converted to the same scale.
        public Vector2 LookDelta => actions.Beat.Look.ReadValue<Vector2>()
            + actions.Beat.LookStick.ReadValue<Vector2>() * (StickPixelsPerSec * Time.unscaledDeltaTime);

        public void Dispose()
        {
            for (int i = 0; i < commands.Length; i++) commands[i].performed -= handlers[i];
            actions.Dispose();
            skipTutorial.Dispose();
            fire.Dispose();
            interact.Dispose();
        }
    }
}
