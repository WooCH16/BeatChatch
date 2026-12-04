using UnityEngine;

namespace BeatCatch.Beat
{
    // Third-person camera behind the player, along its own heading; look input (or Face) turns it and look-down raises
    // it. Given a lock-on point (a fight is open) it looks at that point instead and ignores sideways look.
    public sealed class BeatFollowCamera
    {
        private double shakeUntil = -1;

        public float Yaw { get; private set; }   // degrees about the vertical axis, 0 = looking along +Z
        public float Height { get; private set; } = 3.2f;

        // The horizontal direction the camera looks (and W walks).
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

        // Turns the heading to look along `dir` (heights ignored); a flat zero direction leaves it.
        public void Face(Vector3 dir)
        {
            Vector3 flat = BeatMonster.Flat(dir);
            if (flat.sqrMagnitude > 0.0001f) Yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
        }

        public void Apply(Transform cam, Vector3 player, Vector2 lookDelta, float sens, Vector3? lockOn = null)
        {
            if (lockOn.HasValue) Face(lockOn.Value - player);
            else Yaw += lookDelta.x * 0.006f * sens * Mathf.Rad2Deg;
            Height = Mathf.Clamp(Height - lookDelta.y * 0.02f * sens, 0.8f, 8f);
            Vector3 f = Forward;
            cam.position = player - f * 6f + Vector3.up * Height;
            cam.LookAt(player + f * 2f + Vector3.up * 1.3f);
            if (cam.TryGetComponent<Camera>(out var c)) c.fieldOfView = 42f;
        }

        public void Shake(double now, double seconds) => shakeUntil = now + seconds;

        // Additive and frame-local: Apply sets the base pose again every frame.
        public void ApplyShake(Transform cam, double now)
        {
            if (now < shakeUntil) cam.position += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * 0.125f;
        }

        public void Reset() => shakeUntil = -1;
    }
}
