using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace BeatCatch.Input
{
    [DefaultExecutionOrder(-100)]
    public sealed class InputModeController : MonoBehaviour
    {
        [SerializeField] private GameInputReader reader;
        [SerializeField] private InputSystemUIInputModule uiModule;
        [SerializeField] private InputMode initialMode = InputMode.Field;
        public event Action<InputMode> ModeChanged;
        public InputMode CurrentMode => reader.Mode;
        private InputMode pendingMode;
        private bool hasPendingMode;
        [NonSerialized] private InputActionReference[] uiReferences;
        private InputMode lastAppliedMode;
        private bool initialized;

        private void OnEnable()
        {
            uiModule.enabled = false;
            var actions = reader.Actions;
            uiModule.actionsAsset = actions.asset;
            uiModule.deselectOnBackgroundClick = false;
            if (!ReferencesMatch(actions.asset))
            {
                ReleaseReferences();
                uiReferences = new[] {
                    InputActionReference.Create(actions.UI.Navigate), InputActionReference.Create(actions.UI.Submit),
                    InputActionReference.Create(actions.UI.Cancel), InputActionReference.Create(actions.UI.Point),
                    InputActionReference.Create(actions.UI.Click), InputActionReference.Create(actions.UI.ScrollWheel)
                };
            }
            uiModule.move = uiReferences[0];
            uiModule.submit = uiReferences[1];
            uiModule.cancel = uiReferences[2];
            uiModule.point = uiReferences[3];
            uiModule.leftClick = uiReferences[4];
            uiModule.scrollWheel = uiReferences[5];
            uiModule.rightClick = null;
            uiModule.middleClick = null;
            uiModule.trackedDevicePosition = null;
            uiModule.trackedDeviceOrientation = null;
            uiModule.enabled = true;
            if (!initialized) { lastAppliedMode = initialMode; initialized = true; }
            reader.ApplyMode(lastAppliedMode);
        }

        // Apply after input callbacks and UI processing, so one Escape cannot open and close a menu.
        public void RequestMode(InputMode mode) { pendingMode = mode; hasPendingMode = true; }
        private void LateUpdate()
        {
            if (!hasPendingMode) return;
            hasPendingMode = false;
            lastAppliedMode = pendingMode;
            reader.ApplyMode(pendingMode);
            ModeChanged?.Invoke(pendingMode);
        }
        private void OnDisable()
        {
            hasPendingMode = false;
            if (uiModule != null) uiModule.enabled = false;
            if (reader != null) reader.ApplyMode(InputMode.Disabled);
        }
        private bool ReferencesMatch(InputActionAsset asset)
        {
            if (uiReferences == null || uiReferences.Length != 6) return false;
            foreach (var reference in uiReferences)
                if (reference == null || reference.action == null || reference.action.actionMap.asset != asset) return false;
            return true;
        }
        private void ReleaseReferences()
        {
            if (uiReferences == null) return;
            foreach (var reference in uiReferences)
                if (reference != null)
                {
                    if (Application.isPlaying) Destroy(reference);
                    else DestroyImmediate(reference);
                }
            uiReferences = null;
        }
        private void OnDestroy() { ReleaseReferences(); }
    }
}
