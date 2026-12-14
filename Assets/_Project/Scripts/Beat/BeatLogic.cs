using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    public enum CompanionStance { Beside, Engage, Hold }

    // Pure judgement rules ported from beat-melee/logic.js. No engine types, so EditMode tests can call it directly.
    // What one press of ESC does.
    public enum EscapeAction { CancelQuit, CloseWindow, CloseDex, AskQuit }

    public static class BeatLogic
    {
        private const double Eps = 1e-9;

        public readonly struct Beat
        {
            public Beat(int index, double time) { Index = index; Time = time; }
            public int Index { get; }
            public double Time { get; }
        }

        public static double BeatSec(double bpm) => 60.0 / bpm;

        // JS Math.round rounds halves upward; Math.Floor(x + 0.5) matches it (C# Math.Round would use banker's rounding).
        public static Beat NearestBeat(double t, double bpm, double offsetSec)
        {
            int index = (int)Math.Floor((t - offsetSec) / BeatSec(bpm) + 0.5);
            return new Beat(index, offsetSec + index * BeatSec(bpm));
        }

        public const int CommandLength = 4;

        // A measure is two turns: the game drums the call (beats 0-3, same drum each beat), then the player
        // types the command back in silence (beats 4-7). The beat grid on screen (BeatMeasureGrid) lights the current beat.
        public const int MeasureBeats = 8;

        // Position inside the measure. Floor-mod, because beat indexes are negative during the start lead-in.
        public static int MeasureBeat(int beatIndex)
        {
            int m = beatIndex % MeasureBeats;
            return m < 0 ? m + MeasureBeats : m;
        }

        // The beat grid on screen: the beat of the measure (0-7) nearest to time `t`, and how strongly it is struck right
        // now: 1 on the beat itself, 0 half a beat away (where the next beat takes over).
        public static int CellAt(double t, double bpm, double offsetSec, out float pulse)
        {
            Beat beat = NearestBeat(t, bpm, offsetSec);
            pulse = (float)Math.Max(0.0, 1.0 - Math.Abs(t - beat.Time) / (BeatSec(bpm) / 2.0));
            return MeasureBeat(beat.Index);
        }

        // The game's call drums the first four beats of the measure.
        public static bool IsCallBeat(int beatIndex) => MeasureBeat(beatIndex) < CommandLength;

        public static int NextMeasureStart(int beatIndex) => beatIndex - MeasureBeat(beatIndex) + MeasureBeats;

        public static int MeasureIndex(int beatIndex) => (beatIndex - MeasureBeat(beatIndex)) / MeasureBeats;

        // A monster telegraph may start only with the first call drum (measure beat 0), and only in even measures:
        // the player hears and sees it before their input turn, and the hit lands on the next measure's beat 0,
        // one beat after a defend typed in that input turn takes effect. The following measure is a rest measure.
        public static bool CanStartMonsterAttack(int beatIndex) =>
            MeasureBeat(beatIndex) == 0 && (MeasureIndex(beatIndex) & 1) == 0;

        public static int MonsterHitBeat(int startBeatIndex) => startBeatIndex + MeasureBeats;

        // Attack mode swings on measure beats 0 and 4 (the call's first beat and the input turn's first beat): the first
        // such beat from the one the command runs on.
        public static int FirstSwingBeat(int execBeat)
        {
            int m = ((execBeat % CommandLength) + CommandLength) % CommandLength;
            return m == 0 ? execBeat : execBeat + (CommandLength - m);
        }

        // Two-tier judgement: a key inside the (narrow) perfect window is "정확", otherwise "보통".
        public static bool IsPerfect(double pressTime, double beatTime, double perfectWindowSec) =>
            Math.Abs(pressTime - beatTime) <= perfectWindowSec;

        // Combo: +1 per completed command, +2 when all four keys were perfect. Fever from FeverCombo on.
        public const int FeverCombo = 6;

        public static int NextCombo(int combo, int perfectKeys) => combo + (perfectKeys >= CommandLength ? 2 : 1);

        public static bool IsFever(int combo) => combo >= FeverCombo;

        // A command finished in measure M keeps the combo alive through the next input turn (measure M+1);
        // if that turn passes with no command, the combo breaks when measure M+2 starts.
        public static int ComboExpiresAtBeat(int lastCommandMeasure) => (lastCommandMeasure + 2) * MeasureBeats;

        // Damage of one blow: each perfect key of the current command adds 10 %, fever doubles it.
        public static int ScaledDamage(int baseDamage, int combo, int perfectKeys)
        {
            double mult = (1.0 + 0.1 * perfectKeys) * (IsFever(combo) ? 2.0 : 1.0);
            return (int)Math.Round(baseDamage * mult, MidpointRounding.AwayFromZero);
        }

        // The run ends at the portal: once enough monsters are captured the party walks there.
        public static bool ShouldStartFinishRun(int monstersCaptured, int required) => monstersCaptured >= required;

        // Whether a body at `p` has come within `radiusM` of `target` on the ground (heights do not count).
        public static bool HasReached(Vector3 p, Vector3 target, float radiusM)
        {
            float dx = p.x - target.x, dz = p.z - target.z;
            return dx * dx + dz * dz <= radiusM * radiusM;
        }

        // A companion swings every `interval` beats starting at `scheduledBeat`: the first scheduled beat after `currentBeat`.
        // Missed slots are skipped, so a late frame never makes it swing twice.
        public static int NextScheduledBeat(int currentBeat, int scheduledBeat, int interval)
        {
            if (currentBeat < scheduledBeat) return scheduledBeat;
            return scheduledBeat + ((currentBeat - scheduledBeat) / interval + 1) * interval;
        }

        // A press counts for a command chain only if it is closest to the chain's next expected beat and inside its window.
        public static bool HitsExpectedBeat(double t, double bpm, double offsetSec, double windowSec, int expectedBeatIndex)
        {
            Beat beat = NearestBeat(t, bpm, offsetSec);
            return beat.Index == expectedBeatIndex && Math.Abs(t - beat.Time) <= windowSec + Eps;
        }

        // The chain is broken once its expected beat's window has closed with no key.
        public static bool MissedBeat(double now, double bpm, double offsetSec, double windowSec, int expectedBeatIndex) =>
            now > offsetSec + expectedBeatIndex * BeatSec(bpm) + windowSec + Eps;

        // True while the typed keys can still become one of the patterns (one key per beat).
        public static bool IsCommandPrefix(string typed, System.Collections.Generic.IEnumerable<string> patterns)
        {
            foreach (var p in patterns)
                if (p.StartsWith(typed, StringComparison.Ordinal)) return true;
            return false;
        }

        // ---------- Auto fire and the animals (docs/superpowers/specs/2026-12-01-starter-animals-design.md) ----------

        public const int PlayerShotDamage = 3;       // the player's shot, whatever the party's mode

        // ESC takes away what is on top (the quit question, the Tab window, the dex); with nothing open it asks to quit.
        public static EscapeAction Escape(bool quitOpen, bool windowOpen, bool dexOpen) =>
            quitOpen ? EscapeAction.CancelQuit
            : windowOpen ? EscapeAction.CloseWindow
            : dexOpen ? EscapeAction.CloseDex
            : EscapeAction.AskQuit;

        // The dex lists one row per animal: 44 px apart when they fit in `availableHeight`, closer when they do not.
        public static float DexRowPitch(int count, float availableHeight) =>
            System.Math.Min(44f, availableHeight / System.Math.Max(1, count));
        private const double MaxSwingLateSec = 0.1;  // a slot found later than this is skipped, not fired off the beat

        // True when the swing for `swingBeat` should start now (`leadSec` before its beat). The schedule always moves
        // past the current time, so a blocked or late slot is never fired afterwards.
        public static bool SwingDue(double now, ref int swingBeat, double beatSec, double offsetSec, double leadSec)
        {
            double start = offsetSec + swingBeat * beatSec - leadSec;
            if (now < start) return false;
            bool onTime = now - start <= MaxSwingLateSec;
            while (now >= offsetSec + swingBeat * beatSec - leadSec) swingBeat += CommandLength;
            return onTime;
        }

        public static bool PlayerShoots(CommandKind? mode) => mode != CommandKind.Defend;

        // A click opens the fight on a monster that is still unprovoked, alive and standing, once it is within shooting range.
        public static bool CanOpenFire(bool battleStarted, bool groggy, bool finishRun, float distanceM, float rangeM) =>
            !battleStarted && !groggy && !finishRun && distanceM <= rangeM;

        // Where the animals stand: guarding holds the spot, a melee order closes in, anything else stays by the player.
        public static CompanionStance StanceFor(CommandKind? mode, bool canFight) =>
            mode == CommandKind.Defend ? CompanionStance.Hold
            : mode == CommandKind.Melee && canFight ? CompanionStance.Engage
            : CompanionStance.Beside;

        public static bool CompanionsAttack(CommandKind? mode, bool canFight) =>
            canFight && (mode == CommandKind.Melee || mode == CommandKind.Ranged);

        // An animal settled beside the player (not on its way back) shoots whenever the player could, or when its own
        // reach covers the monster.
        private const float ReachSlackM = 0.5f;

        public static bool CompanionCanShoot(float unitDist, float ownReach, float playerDist, float playerRange, bool settled) =>
            settled && (unitDist <= ownReach + ReachSlackM || playerDist <= playerRange);

        // How much of a push-back may still be walked before the player reaches `limitM` from the monster.
        public static float ClampPush(float push, float distM, float limitM) => Math.Max(0f, Math.Min(push, limitM - distM));
    }
}
