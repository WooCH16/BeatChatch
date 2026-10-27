using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeatCatch.Validation
{
    // Temporary manual input fixture; no encounter, rhythm judging, scoring, or capture implementation.
    public sealed class InputValidationPreview : MonoBehaviour
    {
        [SerializeField] private GameInputReader reader;
        [SerializeField] private InputModeController modes;
        [SerializeField] private CharacterController player;
        [SerializeField] private Camera fieldCamera;
        [SerializeField] private Text status;
        [SerializeField] private GameObject resumeButton;
        [SerializeField] private RhythmJudgementController judgement;
        private Vector2 move;
        private float verticalSpeed;
        private int interactions, beats, captures;
        private string latest = "Waiting for input";
        private InputMode returnMode = InputMode.Field;

        private void OnEnable()
        {
            reader.MoveRequested += OnMove;
            reader.InteractRequested += OnInteract;
            reader.BeatRequested += OnBeat;
            reader.CaptureRequested += OnCapture;
            reader.PauseRequested += OpenMenu;
            reader.CancelRequested += Resume;
            modes.ModeChanged += OnModeChanged;
        }
        private void OnDisable()
        {
            reader.MoveRequested -= OnMove;
            reader.InteractRequested -= OnInteract;
            reader.BeatRequested -= OnBeat;
            reader.CaptureRequested -= OnCapture;
            reader.PauseRequested -= OpenMenu;
            reader.CancelRequested -= Resume;
            modes.ModeChanged -= OnModeChanged;
            move = Vector2.zero;
        }
        private void OnMove(Vector2 value) { move = value; }
        private void OnInteract(InputTimestamp time) { interactions++; latest = $"Interact: {time.Seconds:F4} ({time.Clock})"; }
        private void OnBeat(InputTimestamp time) { beats++; latest = $"Beat: {time.Seconds:F4} ({time.Clock})"; }
        private void OnCapture(InputTimestamp time) { captures++; latest = $"Capture request only: {time.Seconds:F4} ({time.Clock})"; }
        public void SelectField() { modes.RequestMode(InputMode.Field); }
        public void SelectRhythm() { modes.RequestMode(InputMode.Rhythm); }
        public void OpenMenu()
        {
            if (modes.CurrentMode == InputMode.Rhythm && judgement != null && judgement.Battle != null && judgement.Battle.IsFinished) return;
            if (judgement != null) judgement.Pause();
            if (modes.CurrentMode != InputMode.UI) returnMode = modes.CurrentMode;
            modes.RequestMode(InputMode.UI);
        }
        public void Resume() { if (modes.CurrentMode == InputMode.UI) modes.RequestMode(returnMode); }
        private void OnModeChanged(InputMode mode)
        {
            move = Vector2.zero;
            if (mode == InputMode.UI) EventSystem.current.SetSelectedGameObject(resumeButton);
        }
        private void Update()
        {
            if (modes.CurrentMode == InputMode.Field)
            {
                var forward = Vector3.ProjectOnPlane(fieldCamera.transform.forward, Vector3.up).normalized;
                var right = Vector3.ProjectOnPlane(fieldCamera.transform.right, Vector3.up).normalized;
                var direction = Vector3.ClampMagnitude(forward * move.y + right * move.x, 1f);
                verticalSpeed = player.isGrounded ? -2f : verticalSpeed + Physics.gravity.y * Time.deltaTime;
                player.Move((direction * 4f + Vector3.up * verticalSpeed) * Time.deltaTime);
                if (direction.sqrMagnitude > 0.001f) player.transform.rotation = Quaternion.LookRotation(direction);
            }
            var a = reader.Actions;
            status.text = $"Mode: {modes.CurrentMode}\nField {a.Field.enabled} / Rhythm {a.Rhythm.enabled} / Common {a.Common.enabled} / UI {a.UI.enabled}\nMove: {move}\nE: {interactions}    Z: {beats}    X: {captures}\n{latest}";
        }
    }
}
