using UnityEngine;

namespace BeatCatch.Beat
{
    // The capture ball: one throw at a time along an arc, then a roll; a failed roll starts a cooldown.
    public sealed class BeatCapture
    {
        private readonly float flightSec;
        private readonly float cooldownSec;
        private Vector3 from, to;
        private double start;
        private double cooldownUntil = -1;

        public BeatCapture(float flightSec, float cooldownSec) { this.flightSec = flightSec; this.cooldownSec = cooldownSec; }

        public bool Active { get; private set; }
        public bool Landed { get; private set; }   // true only on the Tick the ball arrives

        public static float Chance(float min, float max, int hp, int maxHp) => Mathf.Lerp(min, max, 1f - hp / (float)maxHp);

        public bool TryThrow(double now, Vector3 throwFrom, Vector3 throwTo)
        {
            if (Active || now < cooldownUntil) return false;
            Active = true;
            from = throwFrom; to = throwTo; start = now;
            return true;
        }

        // True while the ball flies (with its position); false otherwise. The arc peaks 1.5 m above the straight line.
        public bool Tick(double now, out Vector3 ballPos)
        {
            ballPos = default;
            Landed = false;
            if (!Active) return false;
            double k = (now - start) / flightSec;
            if (k < 1)
            {
                ballPos = Vector3.Lerp(from, to, (float)k);
                ballPos.y += 1.5f * Mathf.Sin(Mathf.PI * (float)k);
                return true;
            }
            Active = false;
            Landed = true;
            return false;
        }

        public void Fail(double now) => cooldownUntil = now + cooldownSec;

        public void Reset()
        {
            Active = false;
            Landed = false;
            cooldownUntil = -1;
        }
    }
}
