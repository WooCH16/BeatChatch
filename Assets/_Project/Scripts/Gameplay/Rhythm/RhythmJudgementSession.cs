using System;

namespace BeatCatch.Rhythm
{
    public enum RhythmGrade { Pending, Perfect, Good, Miss }
    public enum RhythmResultKind { Ignored, Perfect, Good, Miss, EmptyGrace, EmptyPenalty, EmptyCooldown }

    public readonly struct RhythmJudgementResult
    {
        public RhythmResultKind Kind { get; }
        public int CueId { get; }
        public double ErrorSeconds { get; }
        public int Lane { get; }
        public RhythmJudgementResult(RhythmResultKind kind, int cueId = -1, double errorSeconds = 0, int lane = -1)
        { Kind = kind; CueId = cueId; ErrorSeconds = errorSeconds; Lane = lane; }
    }

    public sealed class RhythmJudgementSnapshot
    {
        internal RhythmJudgementSession Owner;
        internal RhythmGrade[] Grades;
        internal int[] EmptyPerPhrase;
        internal double[] LastEmptyPerPhrase;
        internal double Gauge, AdvancedTo;
        internal int Combo, FeverPoints, FeverRemaining, Perfect, Good, Miss, Empty, Penalty;
    }

    // All times are song seconds AFTER the same user offset has been subtracted.
    // Input callbacks run before their input update's Advance; no Unity/key APIs in this layer.
    public sealed class RhythmJudgementSession
    {
        public const double PerfectWindow = .070;
        public const double GoodWindow = .120;
        public const double EmptyCooldown = .200;
        private const double Epsilon = 1e-9; // floating point subtraction, not an extra playable window
        private readonly RhythmChart chart;
        private readonly RhythmGrade[] grades;
        private readonly int[] emptyPerPhrase;
        private readonly double[] lastEmptyPerPhrase;
        private readonly double emptyPenaltyMultiplier;
        private double advancedTo = double.NegativeInfinity;
        public event Action<RhythmJudgementResult> Judged;
        public double BaseScore { get; }
        public double Gauge { get; private set; }
        public int Combo { get; private set; }
        public int FeverPoints { get; private set; }
        public int FeverRemaining { get; private set; }
        public int PerfectCount { get; private set; }
        public int GoodCount { get; private set; }
        public int MissCount { get; private set; }
        public int EmptyCount { get; private set; }
        public int PenaltyCount { get; private set; }
        public int ConsumedCount => PerfectCount + GoodCount + MissCount;

        public RhythmJudgementSession(RhythmChart chart, double emptyPenaltyMultiplier = 2d)
        {
            this.chart = chart ?? throw new ArgumentNullException(nameof(chart));
            if (!RhythmChart.Finite(emptyPenaltyMultiplier) || emptyPenaltyMultiplier < 0)
                throw new ArgumentOutOfRangeException(nameof(emptyPenaltyMultiplier));
            this.emptyPenaltyMultiplier = emptyPenaltyMultiplier;
            grades = new RhythmGrade[chart.Cues.Length];
            emptyPerPhrase = new int[chart.Phrases.Length];
            lastEmptyPerPhrase = new double[chart.Phrases.Length];
            for (int i = 0; i < lastEmptyPerPhrase.Length; i++) lastEmptyPerPhrase[i] = double.NegativeInfinity;
            int count = 0;
            foreach (var cue in chart.Cues) if (!cue.IsCapture) count++;
            if (count == 0) throw new ArgumentException("At least one Z cue required.", nameof(chart));
            BaseScore = 130d / count;
        }

        public RhythmGrade GetGrade(int cueId) => grades[cueId];

        public RhythmJudgementSnapshot CaptureSnapshot() => new RhythmJudgementSnapshot
        {
            Owner = this, Grades = (RhythmGrade[])grades.Clone(),
            EmptyPerPhrase = (int[])emptyPerPhrase.Clone(), LastEmptyPerPhrase = (double[])lastEmptyPerPhrase.Clone(),
            Gauge = Gauge, AdvancedTo = advancedTo, Combo = Combo, FeverPoints = FeverPoints,
            FeverRemaining = FeverRemaining, Perfect = PerfectCount, Good = GoodCount, Miss = MissCount,
            Empty = EmptyCount, Penalty = PenaltyCount
        };

        public void RestoreSnapshot(RhythmJudgementSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Owner != this)
                throw new ArgumentException("Snapshot belongs to a different judgement session.", nameof(snapshot));
            Array.Copy(snapshot.Grades, grades, grades.Length);
            Array.Copy(snapshot.EmptyPerPhrase, emptyPerPhrase, emptyPerPhrase.Length);
            Array.Copy(snapshot.LastEmptyPerPhrase, lastEmptyPerPhrase, lastEmptyPerPhrase.Length);
            Gauge = snapshot.Gauge; advancedTo = snapshot.AdvancedTo; Combo = snapshot.Combo;
            FeverPoints = snapshot.FeverPoints; FeverRemaining = snapshot.FeverRemaining;
            PerfectCount = snapshot.Perfect; GoodCount = snapshot.Good; MissCount = snapshot.Miss;
            EmptyCount = snapshot.Empty; PenaltyCount = snapshot.Penalty;
        }

        public void Advance(double correctedSongTime)
        {
            if (!RhythmChart.Finite(correctedSongTime)) return;
            if (correctedSongTime < advancedTo) return;
            advancedTo = correctedSongTime;
            foreach (var cue in chart.Cues)
                if (!cue.IsCapture && grades[cue.Id] == RhythmGrade.Pending &&
                    correctedSongTime - cue.SongTime > GoodWindow + Epsilon)
                    Judge(cue, RhythmGrade.Miss, correctedSongTime - cue.SongTime);
        }

        public RhythmJudgementResult Press(double correctedSongTime) => PressInternal(correctedSongTime, -1);

        public RhythmJudgementResult Press(double correctedSongTime, int lane)
        {
            if (lane < 0 || lane > 2) return new RhythmJudgementResult(RhythmResultKind.Ignored);
            return PressInternal(correctedSongTime, lane);
        }

        private RhythmJudgementResult PressInternal(double correctedSongTime, int lane)
        {
            if (!RhythmChart.Finite(correctedSongTime))
                return new RhythmJudgementResult(RhythmResultKind.Ignored);
            Advance(correctedSongTime);
            int candidate = -1;
            double closest = double.PositiveInfinity;
            foreach (var cue in chart.Cues)
            {
                if (cue.IsCapture || grades[cue.Id] != RhythmGrade.Pending) continue;
                if (lane >= 0 && cue.Lane != lane) continue;
                double distance = Math.Abs(correctedSongTime - cue.SongTime);
                if (distance <= GoodWindow + Epsilon && distance < closest - Epsilon)
                { candidate = cue.Id; closest = distance; }
            }
            if (candidate >= 0)
            {
                var cue = chart.Cues[candidate];
                return Judge(cue, closest <= PerfectWindow + Epsilon ? RhythmGrade.Perfect : RhythmGrade.Good,
                    correctedSongTime - cue.SongTime);
            }

            int phrase = FindPhrase(correctedSongTime);
            if (phrase < 0) return new RhythmJudgementResult(RhythmResultKind.Ignored);
            if (correctedSongTime - lastEmptyPerPhrase[phrase] < EmptyCooldown - Epsilon)
                return new RhythmJudgementResult(RhythmResultKind.EmptyCooldown, lane: lane);
            lastEmptyPerPhrase[phrase] = correctedSongTime;
            EmptyCount++;
            bool penalty = ++emptyPerPhrase[phrase] > 2;
            if (penalty)
            {
                PenaltyCount++;
                Gauge = Math.Max(0, Gauge - emptyPenaltyMultiplier * BaseScore);
                ResetComboAndFever();
            }
            var result = new RhythmJudgementResult(penalty ? RhythmResultKind.EmptyPenalty : RhythmResultKind.EmptyGrace, lane: lane);
            Judged?.Invoke(result);
            return result;
        }

        private int FindPhrase(double time)
        {
            // Include the early window of a phrase's first note consistently with all other cues.
            for (int i = 0; i < chart.Phrases.Length; i++)
                if (time >= chart.Phrases[i].Start - GoodWindow - Epsilon && time < chart.Phrases[i].End)
                    return i;
            return -1;
        }

        private RhythmJudgementResult Judge(RhythmCue cue, RhythmGrade grade, double error)
        {
            grades[cue.Id] = grade;
            RhythmResultKind kind;
            if (grade == RhythmGrade.Miss)
            {
                kind = RhythmResultKind.Miss;
                MissCount++;
                Gauge = Math.Max(0, Gauge - BaseScore);
                ResetComboAndFever();
            }
            else
            {
                bool perfect = grade == RhythmGrade.Perfect;
                kind = perfect ? RhythmResultKind.Perfect : RhythmResultKind.Good;
                if (perfect) PerfectCount++; else GoodCount++;
                Gauge += BaseScore * (perfect ? 1 : .5) * (FeverRemaining > 0 ? 1.5 : 1);
                Combo++;
                if (FeverRemaining > 0) FeverRemaining--;
                else
                {
                    FeverPoints += perfect ? 2 : 1;
                    if (FeverPoints >= 12) { FeverPoints = 0; FeverRemaining = 8; }
                }
            }
            var result = new RhythmJudgementResult(kind, cue.Id, error, cue.Lane);
            Judged?.Invoke(result);
            return result;
        }

        private void ResetComboAndFever() { Combo = 0; FeverPoints = 0; FeverRemaining = 0; }
    }
}
