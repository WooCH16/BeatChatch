using System;

namespace BeatCatch.Beat
{
    public enum CommandKind { Melee, Ranged, Defend }

    public enum PressResult { Rejected, Accepted, Completed }

    // Internally each arrow is one letter slot: Q = left, W = up, E = right, R = down.
    public readonly struct BeatCommand
    {
        public BeatCommand(string keys, CommandKind kind, int damage, string name) { Keys = keys; Kind = kind; Damage = damage; Name = name; }
        public string Keys { get; }
        public CommandKind Kind { get; }
        public int Damage { get; }
        public string Name { get; }

        // Q W E R slots shown as the arrow keys the player presses.
        public static string ToArrows(string keys) => keys.Replace('Q', '←').Replace('W', '↑').Replace('E', '→').Replace('R', '↓');

        public static readonly BeatCommand[] All =
        {
            new BeatCommand("QWER", CommandKind.Melee, 5, "근접 공격"),
            new BeatCommand("WWEE", CommandKind.Ranged, 3, "원거리 공격"),
            new BeatCommand("EERR", CommandKind.Defend, 0, "방어"),
        };
    }

    public readonly struct BeatTiming
    {
        public BeatTiming(double bpm, double offsetSec, double windowSec, double perfectWindowSec)
        {
            Bpm = bpm; OffsetSec = offsetSec; WindowSec = windowSec; PerfectWindowSec = perfectWindowSec;
        }
        public double Bpm { get; }
        public double OffsetSec { get; }
        public double WindowSec { get; }
        public double PerfectWindowSec { get; }
        public double BeatSec => 60.0 / Bpm;
        public double TimeOf(int beat) => OffsetSec + beat * BeatSec;
        public int BeatAt(double t) => (int)Math.Floor((t - OffsetSec) / BeatSec);
    }

    // The typed command: keys one per beat, starting on the first beat after the game's call. A completed command
    // runs on the beat of its 4th key and sets the party's mode until the next one. Combo / fever: completed commands
    // in a row; a skipped input turn or a missed beat breaks it. No Unity dependency, so it is tested in Edit mode.
    public sealed class BeatCommandRunner
    {
        private static readonly string[] Patterns = Array.ConvertAll(BeatCommand.All, c => c.Keys);

        private readonly BeatTiming timing;
        private int commandStartBeat;
        private int typedPerfect;     // perfect keys in the command being typed
        private int comboMeasure;     // measure whose input turn finished the last command
        private BeatCommand queued;
        private int queuedBeat;
        private int queuedPerfect;
        private string queuedToast;

        public BeatCommandRunner(BeatTiming timing) { this.timing = timing; }

        public event Action<int, bool> KeyAccepted;      // key index 0..3, perfect
        public event Action KeyRejected;
        public event Action BeatMissed;
        public event Action<bool> ComboBroken;           // was in fever
        public event Action<BeatCommand, int, string> CommandExecuted;   // command, beat it runs on, toast

        public string Buffer { get; private set; } = "";
        public int Combo { get; private set; }
        public bool Fever => BeatLogic.IsFever(Combo);
        public CommandKind? Mode { get; private set; }
        public int ModeDamage { get; private set; }
        public int ModePerfect { get; private set; }
        public bool HasQueued { get; private set; }
        public string QueuedName => HasQueued ? queued.Name : "";
        public string ModeName => Mode == CommandKind.Melee ? "근접 공격 중"
            : Mode == CommandKind.Ranged ? "원거리 공격 중" : Mode == CommandKind.Defend ? "방어 중" : "대기";

        // Combo expiry and a dropped chain. `blocked` (monster down, ball in flight): input is ignored, so the combo waits.
        public void Tick(double now, bool blocked)
        {
            int beatNow = timing.BeatAt(now);
            if (blocked)
            {
                comboMeasure = Math.Max(comboMeasure, BeatLogic.MeasureIndex(beatNow));
                return;
            }
            // An input turn passed without a command: the combo (and fever) is lost, the mode keeps running.
            if (Combo > 0 && beatNow >= BeatLogic.ComboExpiresAtBeat(comboMeasure)) BreakCombo();

            // A chain whose next beat passed with no key is dropped; the party's current mode keeps running.
            if (Buffer.Length > 0 && BeatLogic.MissedBeat(now, timing.Bpm, timing.OffsetSec, timing.WindowSec, commandStartBeat + Buffer.Length))
            {
                Buffer = "";
                typedPerfect = 0;
                BeatMissed?.Invoke();
                BreakCombo();
            }
        }

        // `pressTime` is game time of the key going down. Off-beat, a second press on the same beat and a wrong key are
        // ignored (the chain keeps waiting, so a wrong key can be corrected inside the same beat window).
        public PressResult Press(int keyIndex, double pressTime)
        {
            char key = "QWER"[keyIndex];
            var beat = BeatLogic.NearestBeat(pressTime, timing.Bpm, timing.OffsetSec);
            bool starting = Buffer.Length == 0;
            if (starting)
            {
                // A command may only start on the first beat after the game's call.
                if (Math.Abs(pressTime - beat.Time) > timing.WindowSec || BeatLogic.MeasureBeat(beat.Index) != BeatLogic.CommandLength)
                    return Reject();
            }
            else if (!BeatLogic.HitsExpectedBeat(pressTime, timing.Bpm, timing.OffsetSec, timing.WindowSec, commandStartBeat + Buffer.Length))
                return Reject();

            string typed = Buffer + key;
            if (!BeatLogic.IsCommandPrefix(typed, Patterns)) return Reject();

            if (starting) { commandStartBeat = beat.Index; typedPerfect = 0; }
            bool perfect = BeatLogic.IsPerfect(pressTime, timing.TimeOf(commandStartBeat + Buffer.Length), timing.PerfectWindowSec);
            if (perfect) typedPerfect++;
            Buffer = typed;
            KeyAccepted?.Invoke(keyIndex, perfect);
            if (Buffer.Length < BeatLogic.CommandLength) return PressResult.Accepted;

            foreach (var c in BeatCommand.All)
            {
                if (c.Keys != Buffer) continue;
                Buffer = "";
                // The party acts on the beat of the 4th key (a slightly early press waits for that beat).
                queued = c;
                queuedBeat = commandStartBeat + BeatLogic.CommandLength - 1;
                queuedPerfect = typedPerfect;
                HasQueued = true;
                bool wasFever = Fever;
                Combo = BeatLogic.NextCombo(Combo, typedPerfect);
                comboMeasure = BeatLogic.MeasureIndex(commandStartBeat);
                string grade = typedPerfect >= BeatLogic.CommandLength ? " 정확!" : "";
                queuedToast = !wasFever && Fever ? "피버! " + c.Name : c.Name + grade;
                return PressResult.Completed;
            }
            return PressResult.Accepted;   // unreachable: a full-length prefix is a pattern
        }

        // Runs the queued command once its beat has come (time-based, so pause and clock restarts stay correct).
        public void ExecuteDue(double now)
        {
            if (!HasQueued || now < timing.TimeOf(queuedBeat)) return;
            HasQueued = false;
            Mode = queued.Kind;
            ModeDamage = queued.Damage;
            ModePerfect = queuedPerfect;
            CommandExecuted?.Invoke(queued, queuedBeat, queuedToast ?? queued.Name);
            queuedToast = null;
        }

        public void CancelQueued() => HasQueued = false;
        public void ClearBuffer() => Buffer = "";
        public void ClearMode() => Mode = null;

        public void Reset()
        {
            Buffer = "";
            HasQueued = false;
            Mode = null;
            ModeDamage = 0;
            Combo = 0; comboMeasure = 0; typedPerfect = 0; queuedPerfect = 0; ModePerfect = 0; queuedToast = null;
        }

        private PressResult Reject()
        {
            KeyRejected?.Invoke();
            return PressResult.Rejected;
        }

        private void BreakCombo()
        {
            if (Combo == 0) return;
            bool wasFever = Fever;
            Combo = 0;
            ComboBroken?.Invoke(wasFever);
        }
    }
}
