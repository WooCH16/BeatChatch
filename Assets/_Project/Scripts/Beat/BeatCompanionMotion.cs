using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // How a companion moves while it belongs beside the player (design: 2026-12-01-companion-freedom). It keeps a
    // resting place of its own and only follows when the slot beside the player has drifted well away from it; idle, it
    // strolls a few steps or looks around. Randomness is injected and time comes from the caller, so it is tested in
    // Edit mode.
    public sealed class BeatCompanionMotion
    {
        public const float LeashM = 2.5f;          // the slot may drift this far before the unit follows
        public const float ArriveM = 0.6f;         // following ends this close to the slot
        public const float WanderM = 1.0f;         // idle strolls stay this close to the resting place
        public const float BackOffDistanceM = 0.6f;
        public const float TeleportM = 10f;        // further from the player than this, a unit that follows is brought to their side
        private const float FollowGain = 2.5f;     // speed per metre of gap: a walking player is trailed without stopping
        private const float MinFollowMps = 1.5f;
        private const float WanderMps = 1.2f;
        private const float LookDeg = 50f;
        private const double BackOffStepSec = 0.22;
        private const float StrollLimitSec = 2f;
        private const float PersonalSpaceM = 1.2f; // the player closer than this makes it step aside

        private enum State { Rest, Reacting, Following, Wandering }

        private readonly Func<float> random;
        private readonly float reactSec;           // this unit's delay before it sets off
        private readonly float maxMps;             // even the slowest outruns the running player (5.8 m/s)
        private State state;
        private Vector3? home;                     // the resting place
        private Vector3 wanderTo;
        private float timer;

        public BeatCompanionMotion(Func<float> random01)
        {
            random = random01;
            reactSec = Mathf.Lerp(0.2f, 0.6f, random());
            maxMps = Mathf.Lerp(6.5f, 7.5f, random());
            Reset();
        }

        // Resting or strolling near its place, not on the way somewhere: it may shoot from here.
        public bool Settled => state == State.Rest || state == State.Wandering;

        // Which way it is looking, in degrees off the monster, while it stands idle.
        public float LookOffsetDeg { get; private set; }

        // Forget the resting place (after fighting, guarding or falling): wherever it is next becomes the new one.
        public void Reset()
        {
            state = State.Rest;
            home = null;
            LookOffsetDeg = 0f;
            timer = IdlePause();
        }

        // The next position of a unit whose place beside the player is `slot`.
        public Vector3 Step(Vector3 position, Vector3 slot, float dt, Vector3? player = null)
        {
            home ??= position;
            // The player is walking into it: make way at once, back toward its own side.
            if (player.HasValue && Gap(position, player.Value) < PersonalSpaceM && Gap(position, slot) > ArriveM)
                state = State.Following;
            bool leftBehind = Gap(slot, home.Value) > LeashM;
            switch (state)
            {
                case State.Reacting:
                    if (!leftBehind) { state = State.Rest; return position; }
                    timer -= dt;
                    if (timer <= 0f) state = State.Following;
                    return position;

                case State.Following:
                    home = slot;
                    float gap = Gap(position, slot);
                    if (gap <= ArriveM)
                    {
                        state = State.Rest;
                        timer = IdlePause();
                        return position;
                    }
                    float speed = Mathf.Clamp(gap * FollowGain, MinFollowMps, maxMps);
                    return Vector3.MoveTowards(position, slot, speed * dt);
            }

            if (leftBehind)
            {
                state = State.Reacting;
                timer = reactSec;
                LookOffsetDeg = 0f;
                return position;
            }
            if (state == State.Wandering)
            {
                Vector3 next = Vector3.MoveTowards(position, wanderTo, WanderMps * dt);
                timer -= dt;   // a spot it cannot reach (in a wall or a tree) is given up on
                if (Gap(next, wanderTo) < 0.05f || timer <= 0f) { state = State.Rest; timer = IdlePause(); }
                return next;
            }
            timer -= dt;
            if (timer > 0f) return position;
            timer = IdlePause();
            if (random() < 0.5f)
            {
                float angle = random() * Mathf.PI * 2f;
                float reach = Mathf.Lerp(0.3f, 1f, random()) * WanderM;
                wanderTo = home.Value + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                state = State.Wandering;
                timer = StrollLimitSec;
                LookOffsetDeg = 0f;
            }
            else LookOffsetDeg = (random() * 2f - 1f) * LookDeg;
            return position;
        }

        // Melee: how far back from its spot a unit stands right now. It steps out once its swing has ended and is back
        // by the time the next one starts.
        public static float BackOffM(double now, double swingUntil, double nextSwingStart)
        {
            if (swingUntil < 0 || now < swingUntil) return 0f;
            double stepOut = (now - swingUntil) / BackOffStepSec;
            double stepIn = (nextSwingStart - now) / BackOffStepSec;
            return BackOffDistanceM * Mathf.Clamp01((float)Math.Min(stepOut, stepIn));
        }

        // Left so far behind (flat distance) that it is stuck rather than slow: nothing outruns the player for that long.
        public static bool IsLostBehind(Vector3 unit, Vector3 player) => Gap(unit, player) > TeleportM;

        // A unit stands still through its own swing or shot, except a melee unit whose blow has not landed yet: knocked
        // back mid-swing, it closes in again instead of missing.
        public static bool HoldsStill(bool swinging, bool blowPending, bool engaged) => swinging && !(engaged && blowPending);

        private float IdlePause() => random == null ? 3f : Mathf.Lerp(2f, 5f, random());

        private static float Gap(Vector3 a, Vector3 b) => BeatMonster.DistFlat(a, b);
    }
}
