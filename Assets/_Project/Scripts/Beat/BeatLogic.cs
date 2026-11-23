using System;

namespace BeatCatch.Beat
{
    // Pure judgement rules ported from beat-melee/logic.js. No engine types, so EditMode tests can call it directly.
    public static class BeatLogic
    {
        private const double Eps = 1e-9;

        public readonly struct Beat
        {
            public Beat(int index, double time) { Index = index; Time = time; }
            public int Index { get; }
            public double Time { get; }
        }

        public readonly struct JudgeResult
        {
            public JudgeResult(bool ok, int? beatIndex, string reason) { Ok = ok; BeatIndex = beatIndex; Reason = reason; }
            public bool Ok { get; }
            public int? BeatIndex { get; }
            public string Reason { get; }
        }

        public static double BeatSec(double bpm) => 60.0 / bpm;

        // JS Math.round rounds halves upward; Math.Floor(x + 0.5) matches it (C# Math.Round would use banker's rounding).
        public static Beat NearestBeat(double t, double bpm, double offsetSec)
        {
            int index = (int)Math.Floor((t - offsetSec) / BeatSec(bpm) + 0.5);
            return new Beat(index, offsetSec + index * BeatSec(bpm));
        }

        public static int NextBeatIndex(double t, double bpm, double offsetSec) =>
            (int)Math.Floor((t - offsetSec) / BeatSec(bpm)) + 1;

        public const int NoLock = int.MinValue;

        public static JudgeResult JudgeInput(double t, double bpm, double offsetSec, double windowSec,
            int lastUsedBeatIndex, int lockedBeatIndex = NoLock)
        {
            Beat beat = NearestBeat(t, bpm, offsetSec);
            if (Math.Abs(t - beat.Time) > windowSec + Eps)
                return new JudgeResult(false, null, "off-beat");
            if (beat.Index == lockedBeatIndex)
                return new JudgeResult(false, beat.Index, "locked");
            if (beat.Index == lastUsedBeatIndex)
                return new JudgeResult(false, beat.Index, "beat-used");
            return new JudgeResult(true, beat.Index, null);
        }

        public const int CommandLength = 4;

        // A measure is two turns: the game drums the call (beats 0-3, same drum each beat), then the player
        // types the command back in silence (beats 4-7). Judged by ear only, nothing is shown on screen.
        public const int MeasureBeats = 8;

        // Position inside the measure. Floor-mod, because beat indexes are negative during the start lead-in.
        public static int MeasureBeat(int beatIndex)
        {
            int m = beatIndex % MeasureBeats;
            return m < 0 ? m + MeasureBeats : m;
        }

        public static bool IsInputTurn(int beatIndex) => MeasureBeat(beatIndex) >= CommandLength;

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

        // The run ends the road: once enough monsters are captured the party walks to a finish line.
        public static bool ShouldStartFinishRun(int monstersCaptured, int required) => monstersCaptured >= required;

        public static bool HasCrossedFinish(float playerX, float finishX) => playerX >= finishX;

        // Modes that walk the player back up to the monster after a push-back: advance, and melee (it needs to be close
        // to land). Ranged shoots from where it stands and defend holds its ground.
        public static bool WalksIn(CommandKind? mode) => mode == CommandKind.Advance || mode == CommandKind.Melee;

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

        public static bool IsInvulnerable(double beatTime, double now, double bpm, double windowSec) =>
            now >= beatTime - windowSec - Eps && now < beatTime + BeatSec(bpm) - Eps;

        public static double MonsterHitTime(double attackStartTime, double bpm, double telegraphBeats) =>
            attackStartTime + telegraphBeats * BeatSec(bpm);
    }
}
