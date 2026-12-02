using UnityEngine;

namespace BeatCatch.Beat
{
    // WASD movement rules. W/S walk along where the camera looks, A/D step sideways, Shift runs. Where the player may
    // stand is BeatWalkGrid's business.
    public static class BeatMove
    {
        // `input` is the Move action (x = A/D, y = W/S); `ahead` is the direction the camera looks (any length, heights ignored).
        public static Vector3 Step(Vector2 input, Vector3 ahead, bool run, float walkMps, float runMps, float dt)
        {
            Vector3 forward = BeatMonster.Flat(ahead);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.right;   // no direction: +X
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 dir = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
            return dir * ((run ? runMps : walkMps) * dt);
        }

        // The ground speed the player's walk clip is made for; its playback is scaled so the planted foot does not slide.
        public const float WalkClipMps = 2.9f;

        public static float WalkAnimSpeed(float mps) => mps / WalkClipMps;

        // The body turns toward `dir` (heights ignored) by at most `degPerSec` over `dt`; no direction leaves it as it is.
        public static Quaternion TurnToward(Quaternion from, Vector3 dir, float degPerSec, float dt)
        {
            Vector3 flat = BeatMonster.Flat(dir);
            if (flat.sqrMagnitude < 0.0001f) return from;
            return Quaternion.RotateTowards(from, Quaternion.LookRotation(flat), degPerSec * dt);
        }

        // A body moved against its facing (a push) plays the walk clip in reverse; sideways does not count.
        public static bool IsBackward(Vector3 facing, Vector3 moved) => Vector3.Dot(BeatMonster.Flat(facing), BeatMonster.Flat(moved)) < -0.0001f;

        // A blow throws the target by `shove`, but not past `limitM` from the monster: shoved out of shooting range, a
        // player standing still would stop firing. One already further out is neither pushed on nor pulled back.
        public static Vector3 Shove(Vector3 from, Vector3 shove, Vector3 monsterPos, float limitM)
        {
            Vector3 to = from + shove;
            Vector3 away = BeatMonster.Flat(to - monsterPos);
            float cap = Mathf.Max(limitM, BeatMonster.DistFlat(from, monsterPos));
            if (away.magnitude <= cap) return to;
            Vector3 held = monsterPos + away.normalized * cap;
            return new Vector3(held.x, to.y, held.z);
        }
    }
}
