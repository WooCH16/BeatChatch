using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Animator wrapper for one battle character (design §12, §11). Animation events arrive
    // through OnAnimEvent (same GameObject as the Animator) and are forwarded to the controller.
    [RequireComponent(typeof(Animator))]
    public sealed class BeatCharacter : MonoBehaviour
    {
        public event Action<BeatCharacter, string> AnimEvent;

        private Animator animator;
        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float flashLeft;
        private Color flashColor;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MovingId = Animator.StringToHash("Moving"); // Animator params hash differently from shader props
        private static readonly int WalkDirId = Animator.StringToHash("WalkDir");

        public Animator Animator { get { EnsureInit(); return animator; } }

        // How wide the body is for walking round things: its capsule (set up by the scene tools), scaled as drawn but
        // without the beat pop, or touching a rock would jolt it on every beat.
        public float BodyRadiusM => TryGetComponent<CapsuleCollider>(out var capsule)
            ? capsule.radius * Mathf.Abs(pulseLeft > 0f ? pulseBase.x : transform.localScale.x)
            : 0f;

        // The battle controller may run its Awake before this component's Awake (different GameObjects),
        // so every public entry point initialises lazily.
        private void EnsureInit()
        {
            // A domain reload during Play keeps the Animator and renderer references but not the
            // non-serializable property block, so check every cached field.
            if (animator != null && renderers != null && block != null && models != null) return;
            // Taken once: re-reading the rest positions mid-flinch would keep the offset for good.
            if (models == null)
            {
                models = new Transform[transform.childCount];
                modelRest = new Vector3[models.Length];
                for (int i = 0; i < models.Length; i++)
                {
                    models[i] = transform.GetChild(i);
                    modelRest[i] = models[i].localPosition;
                }
            }
            animator = GetComponent<Animator>();
            renderers = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
        }

        // Adds the hit-frame event once per clip. Runtime AddEvent is used because glTFast clips
        // have no editor-side event track; the time is tunable through the caller's config.
        public void AddHitEvent(string clipName, float timeSec, string key)
        {
            EnsureInit();
            if (animator.runtimeAnimatorController == null) return;
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                if (clip.name != clipName) continue;
                foreach (var e in clip.events)
                    if (e.stringParameter == key) return;
                if (timeSec <= 0f || timeSec >= clip.length)
                    throw new ArgumentOutOfRangeException(nameof(timeSec), $"{clipName} length {clip.length}");
                clip.AddEvent(new AnimationEvent { time = timeSec, functionName = nameof(OnAnimEvent), stringParameter = key });
                return;
            }
            Debug.LogError($"BeatCharacter: clip '{clipName}' not found on {name}", this);
        }

        public void OnAnimEvent(string key) => AnimEvent?.Invoke(this, key);

        // Back to a clean standing pose: the Death state has no way out and loops its clip, and a trigger fired while this
        // body was inactive stays set, so a restart or a new wild monster must clear both.
        public void ResetPose()
        {
            EnsureInit();
            flinchLeft = 0f;
            PlaceModels(Vector3.zero);
            if (!gameObject.activeInHierarchy || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(p.nameHash);
            animator.SetBool(MovingId, false);
            animator.speed = 1f;
            animator.Play("Idle", 0, 0f);
            animator.Update(0f);   // now, or the next Tick still sees Death and stops the animator again
        }

        // The imported death clips loop. The pose is held from here (the clip's lying frames) so a late frame can never
        // wrap it back to standing.
        private const float DeathHoldFrom = 0.9f;
        private const float DeathHeldAt = 0.99f;

        // `backward` plays the walk clip in reverse (Walk state speed x WalkDir), for stepping back while facing ahead;
        // `speed` scales the walk cycle (running plays it faster).
        public void SetMoving(bool moving, bool backward = false, float speed = 1f)
        {
            EnsureInit();
            animator.SetBool(MovingId, moving);
            animator.SetFloat(WalkDirId, (backward ? -1f : 1f) * speed);
        }
        public void Play(string trigger) { EnsureInit(); animator.SetTrigger(trigger); }
        public void ShowRenderers(bool visible)
        {
            EnsureInit();
            foreach (var r in renderers) r.enabled = visible;
        }

        // A short squash-and-pop on the beat (accepted command key). Driven by Tick, so it freezes while paused.
        private const float PulseSec = 0.14f;
        private float pulseLeft;
        private Vector3 pulseBase;
        private float pulseAmount = 0.18f;

        // `amount` is how much bigger it pops (0.18 = 18 %); fever uses a bigger jump.
        public void Pulse(float amount = 0.18f)
        {
            if (pulseLeft <= 0f) pulseBase = transform.localScale;
            pulseLeft = PulseSec;
            pulseAmount = amount;
        }

        public void Flash(Color color, float seconds)
        {
            flashColor = color;
            flashLeft = seconds;
        }

        // Being hit: the drawn model jerks `distanceM` away from the blow, wobbles sideways and settles. Only the body's
        // children move, because the body transform is the gameplay position.
        private const float FlinchSec = 0.25f;
        private float flinchLeft;
        private Vector3 flinchAway;      // world offset at full push
        private Transform[] models;
        private Vector3[] modelRest;

        public void Flinch(Vector3 away, float distanceM)
        {
            EnsureInit();
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
            flinchAway = away.normalized * distanceM;
            flinchLeft = FlinchSec;
        }

        private void TickFlinch(float gameDt)
        {
            if (flinchLeft <= 0f) return;
            flinchLeft -= gameDt;
            if (flinchLeft <= 0f) { PlaceModels(Vector3.zero); return; }
            float k = 1f - flinchLeft / FlinchSec;
            Vector3 side = Vector3.Cross(Vector3.up, flinchAway);
            PlaceModels(flinchAway * Mathf.Sin(Mathf.PI * Mathf.Sqrt(k)) + side * (0.35f * Mathf.Sin(6f * Mathf.PI * k) * (1f - k)));
        }

        // Moves the children by a world offset from where they rest; zero puts them back exactly.
        private void PlaceModels(Vector3 worldOffset)
        {
            Vector3 local = transform.InverseTransformVector(worldOffset);
            for (int i = 0; i < models.Length; i++) models[i].localPosition = modelRest[i] + local;
        }

        // Driven by the controller so flashes freeze while paused.
        public void Tick(float gameDt)
        {
            EnsureInit();
            // The imported die clip loops: hold its last pose instead of falling over and over.
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.speed > 0f && state.IsName("Death") && state.normalizedTime >= DeathHoldFrom && !animator.IsInTransition(0))
            {
                animator.Play(state.fullPathHash, 0, DeathHeldAt);
                animator.Update(0f);
                animator.speed = 0f;
            }
            if (pulseLeft > 0f)
            {
                pulseLeft -= gameDt;
                float k = pulseLeft > 0f ? Mathf.Sin(Mathf.PI * (1f - pulseLeft / PulseSec)) : 0f;
                transform.localScale = pulseBase * (1f + pulseAmount * k);
            }
            TickFlinch(gameDt);
            if (flashLeft > 0f) flashLeft -= gameDt;
            Color tint = flashLeft > 0f ? Color.Lerp(Color.white, flashColor, 0.85f) : Color.white;
            // The block keeps its value, so it is written only when the tint changes (not for every renderer every frame).
            if (tintWritten && tint == lastTint) return;
            foreach (var r in renderers)
            {
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(block);
            }
            lastTint = tint;
            tintWritten = true;
        }

        private Color lastTint;
        private bool tintWritten;
    }
}
