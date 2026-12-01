using UnityEngine;

namespace BeatCatch.Beat
{
    // Third-person camera behind the player, looking past it toward the monster; look input turns and raises it.
    public sealed class BeatFollowCamera
    {
        private double shakeUntil = -1;

        public float Yaw { get; private set; }
        public float Height { get; private set; } = 3.2f;

        public void Apply(Transform cam, Vector3 player, Vector3 monster, Vector2 lookDelta, float sens)
        {
            Yaw += lookDelta.x * 0.006f * sens * Mathf.Rad2Deg;
            Height = Mathf.Clamp(Height - lookDelta.y * 0.02f * sens, 0.8f, 8f);
            Vector3 toMonster = BeatMonster.Flat(monster - player).normalized;
            if (toMonster.sqrMagnitude < 0.0001f) toMonster = Vector3.right;
            Vector3 f = Quaternion.Euler(0f, Yaw, 0f) * toMonster;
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
