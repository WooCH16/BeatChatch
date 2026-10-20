using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BeatCatch.Input
{
    public enum InputMode { Field, Rhythm, Transition, UI, Disabled }
    public enum InputClock { InputSystem, Realtime }

    public readonly struct InputTimestamp
    {
        public double Seconds { get; }
        public InputClock Clock { get; }
        public InputTimestamp(double seconds, InputClock clock) { Seconds = seconds; Clock = clock; }
    }

    [DefaultExecutionOrder(-200)]
    public sealed class GameInputReader : MonoBehaviour
    {
        public event Action<Vector2> MoveRequested;
        public event Action<InputTimestamp> InteractRequested;
        public event Action<InputTimestamp> BeatRequested;
        public event Action<InputTimestamp> CaptureRequested;
        public event Action PauseRequested;
        public event Action CancelRequested;

        private GameInputActions actions;
        private int modeChangedFrame = -1;
        private int escapeConsumedFrame = -1;
        private InputMode resumeMode = InputMode.Disabled;
        public GameInputActions Actions { get { EnsureActions(); return actions; } }
        public InputMode Mode { get; private set; } = InputMode.Disabled;

        private void EnsureActions()
        { if (actions == null || actions.asset == null) actions = new GameInputActions(); }
        private void Awake() { EnsureActions(); }

        private void OnEnable()
        {
            EnsureActions();
            actions.Field.Move.performed += OnMove;
            actions.Field.Move.canceled += OnMove;
            actions.Field.Interact.performed += OnInteract;
            actions.Rhythm.Beat.performed += OnBeat;
            actions.Rhythm.Capture.performed += OnCapture;
            actions.Common.Pause.performed += OnPause;
            actions.UI.Cancel.performed += OnCancel;
            if (resumeMode != InputMode.Disabled) ApplyMode(resumeMode);
        }

        private void OnDisable()
        {
            resumeMode = Mode;
            if (actions == null || actions.asset == null) return;
            actions.Field.Move.performed -= OnMove;
            actions.Field.Move.canceled -= OnMove;
            actions.Field.Interact.performed -= OnInteract;
            actions.Rhythm.Beat.performed -= OnBeat;
            actions.Rhythm.Capture.performed -= OnCapture;
            actions.Common.Pause.performed -= OnPause;
            actions.UI.Cancel.performed -= OnCancel;
            ApplyMode(InputMode.Disabled);
        }

        private void OnDestroy()
        {
            if (actions != null && actions.asset != null)
            {
                actions.Disable();
                if (Application.isPlaying) actions.Dispose();
                else DestroyImmediate(actions.asset);
            }
            actions = null;
        }

        public void ApplyMode(InputMode mode)
        {
            if (actions == null || actions.asset == null) { Mode = InputMode.Disabled; return; }
            Mode = mode;
            modeChangedFrame = Time.frameCount;
            actions.Field.Disable();
            actions.Rhythm.Disable();
            actions.Common.Disable();
            // UI stays enabled across playable modes so held Escape isn't reset during a menu transition.
            if (mode == InputMode.Disabled) actions.UI.Disable();
            else actions.UI.Enable();
            if (mode == InputMode.Field) actions.Field.Enable();
            if (mode == InputMode.Rhythm) actions.Rhythm.Enable();
            if (mode == InputMode.Field || mode == InputMode.Rhythm || mode == InputMode.Transition)
                actions.Common.Enable();
            MoveRequested?.Invoke(Vector2.zero);
        }

        private static InputTimestamp Timestamp(InputAction.CallbackContext context) =>
            new InputTimestamp(context.time, InputClock.InputSystem);

        private void OnMove(InputAction.CallbackContext context) =>
            MoveRequested?.Invoke(Mode == InputMode.Field ? context.ReadValue<Vector2>() : Vector2.zero);
        private void OnInteract(InputAction.CallbackContext context)
        { if (Mode == InputMode.Field) InteractRequested?.Invoke(Timestamp(context)); }
        private void OnBeat(InputAction.CallbackContext context)
        { if (Mode == InputMode.Rhythm) BeatRequested?.Invoke(Timestamp(context)); }
        private void OnCapture(InputAction.CallbackContext context)
        { if (Mode == InputMode.Rhythm) CaptureRequested?.Invoke(Timestamp(context)); }

        private bool ConsumeEscape()
        {
            if (Time.frameCount <= modeChangedFrame || escapeConsumedFrame == Time.frameCount) return false;
            escapeConsumedFrame = Time.frameCount;
            return true;
        }

        private void OnPause(InputAction.CallbackContext context)
        {
            if ((Mode == InputMode.Field || Mode == InputMode.Rhythm || Mode == InputMode.Transition) && ConsumeEscape())
                PauseRequested?.Invoke();
        }
        private void OnCancel(InputAction.CallbackContext context)
        { if (Mode == InputMode.UI && ConsumeEscape()) CancelRequested?.Invoke(); }

        public void RequestBeatFromUI()
        { if (Mode == InputMode.Rhythm) BeatRequested?.Invoke(new InputTimestamp(Time.realtimeSinceStartupAsDouble, InputClock.Realtime)); }
        public void RequestCaptureFromUI()
        { if (Mode == InputMode.Rhythm) CaptureRequested?.Invoke(new InputTimestamp(Time.realtimeSinceStartupAsDouble, InputClock.Realtime)); }
    }
}
