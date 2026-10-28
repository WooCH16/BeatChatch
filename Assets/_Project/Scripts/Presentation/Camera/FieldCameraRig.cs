using System;
using UnityEngine;

namespace BeatCatch.Presentation
{
    public sealed class FieldCameraRig : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0, 3.2f, -6);
        [SerializeField] private Vector3 fieldAngles = new Vector3(18, 0, 0);
        private Camera view;
        private bool battleOrthographic;
        private Vector3 velocity, startPosition, endPosition;
        private Quaternion startRotation, endRotation;
        private float elapsed;
        private bool following = true;
        private Action completed;
        private Vector3 shakeOffset;
        private double shakeStarted = double.NegativeInfinity;
        public bool Paused { get; set; }
        public bool IsTransitioning { get; private set; }
        public int CompletionCount { get; private set; }
        public Vector3 FieldPosition => target.position + offset;
        public Quaternion FieldRotation => Quaternion.Euler(fieldAngles);
        public void HoldPose()
        {
            ClearShake();
            following = false;
            IsTransitioning = false;
            completed = null;
            velocity = Vector3.zero;
        }
        public void ResumeFollowing() { following = true; velocity = Vector3.zero; }
        public void SetViewActive(bool active)
        {
            view.enabled = active;
            var listener = GetComponent<AudioListener>();
            if (listener != null) listener.enabled = active;
        }
        private void Awake()
        {
            view = GetComponent<Camera>();
            battleOrthographic = view.orthographic;
        }
        public void SnapField()
        {
            ClearShake();
            following = true;
            IsTransitioning = false;
            completed = null;
            velocity = Vector3.zero;
            view.orthographic = false;
            transform.SetPositionAndRotation(FieldPosition, FieldRotation);
        }
        public void TransitionTo(Vector3 position, Quaternion rotation, bool followAfter, Action callback)
        {
            if (IsTransitioning) throw new InvalidOperationException("Camera transition already active.");
            ClearShake();
            startPosition = transform.position; startRotation = transform.rotation;
            endPosition = position; endRotation = rotation;
            following = followAfter; elapsed = 0; completed = callback;
            velocity = Vector3.zero; IsTransitioning = true;
        }
        private void LateUpdate()
        {
            RemoveShakeOffset();
            if (Paused) return;
            if (IsTransitioning)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / .7f);
                float smooth = t * t * (3 - 2 * t);
                transform.SetPositionAndRotation(Vector3.Lerp(startPosition, endPosition, smooth), Quaternion.Slerp(startRotation, endRotation, smooth));
                if (t >= 1)
                {
                    IsTransitioning = false;
                    view.orthographic = following ? false : battleOrthographic;
                    var callback = completed; completed = null; CompletionCount++;
                    callback?.Invoke();
                }
            }
            else if (following)
            {
                transform.position = Vector3.SmoothDamp(transform.position, FieldPosition, ref velocity, .15f);
                transform.rotation = FieldRotation;
            }
            double age = Time.unscaledTimeAsDouble - shakeStarted;
            if (age >= 0 && age < .15)
            {
                float t = (float)age;
                float strength = .06f * (1f - t / .15f);
                shakeOffset = transform.right * (Mathf.Sin(t * 93f) * strength) +
                    transform.up * (Mathf.Cos(t * 71f) * strength);
                transform.position += shakeOffset;
            }
        }
        public void PlayClearShake() { shakeStarted = Time.unscaledTimeAsDouble; }
        public void ClearShake() { RemoveShakeOffset(); shakeStarted = double.NegativeInfinity; }
        private void RemoveShakeOffset() { transform.position -= shakeOffset; shakeOffset = Vector3.zero; }
        private void OnDisable() { ClearShake(); }
    }
}
