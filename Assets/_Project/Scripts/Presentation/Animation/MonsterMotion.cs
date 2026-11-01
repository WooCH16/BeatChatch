using System;
using UnityEngine;

namespace BeatCatch.Presentation
{
    // Attach to the actor root and assign child transforms; physics and score stay untouched.
    public sealed class MonsterMotion : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private LineRenderer ring;
        [SerializeField] private Animator animator;
        [SerializeField, Min(0f)] private float smallJumpHeight = .3f;
        [SerializeField, Min(.01f)] private float smallJumpDuration = .25f;
        [SerializeField, Min(0f)] private float bigJumpHeight = 1.2f;
        [SerializeField, Min(.01f)] private float resultDuration = .7f;

        public int CallCount { get; private set; }
        public int SmallJumpCount { get; private set; }
        public int BigJumpCount { get; private set; }
        public int SuccessCount { get; private set; }
        public bool IsResultAnimating { get; private set; }

        private Transform cachedVisual;
        private Transform cachedRing;
        private Vector3 basePosition, baseScale, baseRingScale;
        private Quaternion baseRotation;
        private bool battleActive, paused, resultLocked, resultSuccess;
        private bool smallJumpActive, callActive;
        private float motionElapsed, callElapsed;
        private Action completed;
        private Vector3 previousPosition;
        private static readonly int Walking = Animator.StringToHash("Walking");
        private const float CallDuration = .15f;
        private Color callColor = Color.white;
        public void SetCallColor(Color color) { callColor = color; }

        private void Awake() { CacheTransforms(); }
        private void OnEnable()
        {
            previousPosition = transform.position;
            CacheTransforms();
            if (ring != null) ring.enabled = battleActive && !resultLocked;
        }
        private void OnDisable()
        {
            CancelMotion();
            RestoreVisual();
            RestoreRing();
            if (ring != null) ring.enabled = false;
        }

        private void CacheTransforms()
        {
            // Refuse to animate the component's root or an unrelated actor transform.
            if (visual != null && visual != transform && visual.IsChildOf(transform) && visual != cachedVisual)
            {
                cachedVisual = visual;
                basePosition = visual.localPosition;
                baseRotation = visual.localRotation;
                baseScale = visual.localScale;
            }
            if (ring != null && ring.transform != transform && ring.transform.IsChildOf(transform) && ring.transform != cachedRing)
            {
                cachedRing = ring.transform;
                baseRingScale = cachedRing.localScale;
            }
        }

        public void TickBeat(double beatFraction)
        {
            if (paused || !battleActive || resultLocked || double.IsNaN(beatFraction) || double.IsInfinity(beatFraction)) return;
            CacheTransforms();
            if (cachedRing != null)
                cachedRing.localScale = baseRingScale * Mathf.Lerp(1f, .2f, Mathf.Clamp01((float)beatFraction));
        }

        public void PulseCall()
        {
            if (paused || !battleActive || resultLocked) return;
            CacheTransforms();
            CallCount++;
            callElapsed = 0;
            callActive = true;
            if (ring != null) { ring.startColor = callColor; ring.endColor = callColor; }
        }

        public void SmallJump()
        {
            if (paused || !battleActive || resultLocked) return;
            CacheTransforms();
            SmallJumpCount++;
            motionElapsed = 0;
            smallJumpActive = true;
        }

        public void PlayResult(bool success, Action completed)
        {
            if (resultLocked) return;
            CacheTransforms();
            CancelMotion();
            RestoreVisual();
            resultLocked = true;
            resultSuccess = success;
            IsResultAnimating = true;
            this.completed = completed;
            if (success) SuccessCount++; else BigJumpCount++;
            if (ring != null) ring.enabled = false;
        }

        public void SetPaused(bool value) { paused = value; }

        public void SetBattleActive(bool value)
        {
            CacheTransforms();
            battleActive = value;
            if (ring != null) ring.enabled = value && !resultLocked;
            if (!value && !IsResultAnimating)
            {
                smallJumpActive = callActive = false;
                RestoreVisual();
                RestoreRing();
            }
        }

        public void ResetPresentation()
        {
            CacheTransforms();
            CancelMotion();
            resultLocked = false;
            paused = false;
            RestoreVisual();
            RestoreRing();
            if (ring != null) ring.enabled = battleActive;
        }

        private void CancelMotion()
        {
            smallJumpActive = callActive = IsResultAnimating = false;
            motionElapsed = callElapsed = 0;
            completed = null;
        }

        private void Update()
        {
            if (paused) return;
            float delta = Time.unscaledDeltaTime;
            if (IsResultAnimating)
            {
                motionElapsed += delta;
                float progress = Mathf.Clamp01(motionElapsed / Mathf.Max(.001f, resultDuration));
                if (cachedVisual != null)
                {
                    float pulse = Mathf.Sin(progress * Mathf.PI);
                    cachedVisual.localPosition = basePosition + (resultSuccess ? Vector3.zero : Vector3.up * bigJumpHeight * pulse);
                    cachedVisual.localScale = baseScale * (resultSuccess ? 1f + .25f * pulse : 1f);
                    cachedVisual.localRotation = resultSuccess
                        ? baseRotation * Quaternion.Euler(0, 360f * progress, 0) : baseRotation;
                }
                if (progress >= 1f)
                {
                    IsResultAnimating = false;
                    RestoreVisual();
                    var callback = completed;
                    completed = null;
                    callback?.Invoke();
                }
                return;
            }
            if (!smallJumpActive && !callActive) return;
            if (smallJumpActive) motionElapsed += delta;
            if (callActive) callElapsed += delta;
            float jump = smallJumpActive ? Mathf.Clamp01(motionElapsed / Mathf.Max(.001f, smallJumpDuration)) : 0;
            float call = callActive ? Mathf.Clamp01(callElapsed / CallDuration) : 0;
            if (cachedVisual != null)
            {
                cachedVisual.localPosition = basePosition + Vector3.up * (smallJumpHeight * Mathf.Sin(jump * Mathf.PI) + .12f * Mathf.Sin(call * Mathf.PI));
                cachedVisual.localScale = baseScale * (1f + .12f * Mathf.Sin(call * Mathf.PI));
                cachedVisual.localRotation = baseRotation;
            }
            if (jump >= 1f) smallJumpActive = false;
            if (call >= 1f) callActive = false;
            if (!smallJumpActive && !callActive) RestoreVisual();
        }

        private void LateUpdate()
        {
            Vector3 delta = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up);
            previousPosition = transform.position;
            if (animator == null) return;
            animator.speed = paused ? 0 : 1;
            animator.SetBool(Walking, !paused && !battleActive && delta.sqrMagnitude > .000001f);
        }

        private void RestoreVisual()
        {
            if (cachedVisual == null) return;
            cachedVisual.localPosition = basePosition;
            cachedVisual.localRotation = baseRotation;
            cachedVisual.localScale = baseScale;
        }
        private void RestoreRing()
        {
            if (cachedRing != null) cachedRing.localScale = baseRingScale;
        }
    }
}
