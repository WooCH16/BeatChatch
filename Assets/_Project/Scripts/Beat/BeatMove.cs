using UnityEngine;

namespace BeatCatch.Beat
{
    // WASD movement rules. W/S walk along the line to the monster (the player keeps facing it), A/D step sideways,
    // Shift runs. The road clamp keeps the player on the floor tiles.
    public static class BeatMove
    {
        // `input` is the Move action (x = A/D, y = W/S); `toMonster` points from the player to the monster.
        public static Vector3 Step(Vector2 input, Vector3 toMonster, bool run, float walkMps, float runMps, float dt)
        {
            Vector3 forward = BeatMonster.Flat(toMonster);
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.right;   // the road runs along +X
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 dir = Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
            return dir * ((run ? runMps : walkMps) * dt);
        }

        // The ground speed the player's walk clip is made for; its playback is scaled so the planted foot does not slide.
        public const float WalkClipMps = 2.9f;

        public static float WalkAnimSpeed(float mps) => mps / WalkClipMps;

        // Stepping back plays the walk clip in reverse, so the player still faces the monster.
        public static bool IsBackward(Vector2 input) => input.y < -0.1f;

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

        public static Vector3 ClampToRoad(Vector3 p, float minX, float maxX, float halfWidth) =>
            new(Mathf.Clamp(p.x, minX, maxX), p.y, Mathf.Clamp(p.z, -halfWidth, halfWidth));
    }
}
