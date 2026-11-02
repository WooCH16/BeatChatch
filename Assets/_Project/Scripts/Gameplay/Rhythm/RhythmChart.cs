using System;

namespace BeatCatch.Rhythm
{
    public readonly struct RhythmCue
    {
        public int Id { get; }
        public double SongTime { get; }
        public int Round { get; }
        public int Pair { get; }
        public bool IsCapture { get; }
        public int Lane { get; }
        public RhythmCue(int id, double songTime, int round, int pair, bool isCapture = false, int lane = 0)
        { Id = id; SongTime = songTime; Round = round; Pair = pair; IsCapture = isCapture; Lane = lane; }
    }

    public readonly struct RhythmPhrase
    {
        public double Start { get; }
        public double End { get; }
        public int Round { get; }
        public int Pair { get; }
        public RhythmPhrase(double start, double end, int round, int pair)
        { Start = start; End = end; Round = round; Pair = pair; }
    }

    // Response cues only; Call demonstrations never award points.
    public sealed class RhythmChart
    {
        public RhythmCue[] Cues { get; }
        public RhythmPhrase[] Phrases { get; }
        public double DurationSeconds { get; }

        public RhythmChart(RhythmCue[] cues, RhythmPhrase[] phrases, double duration)
        {
            if (cues == null || phrases == null || !Finite(duration) || duration <= 0)
                throw new ArgumentException("Valid cues, phrases and duration required.");
            Cues = (RhythmCue[])cues.Clone();
            Phrases = (RhythmPhrase[])phrases.Clone();
            DurationSeconds = duration;
            for (int i = 0; i < Cues.Length; i++)
                if (Cues[i].Id != i || Cues[i].Lane < 0 || Cues[i].Lane > 2 || !Finite(Cues[i].SongTime) || Cues[i].SongTime < 0 ||
                    Cues[i].SongTime >= duration || (i > 0 && Cues[i].SongTime <= Cues[i - 1].SongTime))
                    throw new ArgumentException("Cue IDs must be consecutive and times strictly increasing.");
            for (int i = 0; i < Phrases.Length; i++)
                if (!Finite(Phrases[i].Start) || !Finite(Phrases[i].End) || Phrases[i].Start < 0 ||
                    Phrases[i].End <= Phrases[i].Start || Phrases[i].End > duration ||
                    (i > 0 && Phrases[i].Start < Phrases[i - 1].End))
                    throw new ArgumentException("Response phrases must be ordered and non-overlapping.");
        }

        public static RhythmChart CreateDefault(double secondsPerBeat)
        {
            if (!Finite(secondsPerBeat) || secondsPerBeat <= 0)
                throw new ArgumentOutOfRangeException(nameof(secondsPerBeat));
            int[][] patterns = {
                new[] { 0,4,8,12,16,20,24,28 },
                new[] { 0,4,6,8,12,14,16,18,20,24,26,28 },
                new[] { 0,2,4,5,6,8,12,14,16,17,18,20,24,26,28,30 }
            };
            var cues = new RhythmCue[72];
            var phrases = new RhythmPhrase[6];
            int cueIndex = 0, phraseIndex = 0;
            // Phrase start = beat + 12, so beat 8 puts the first phrase at beat 20: 4 beats InitialReady + 16 beats
            // of Call lead. Each later pair starts 24 beats after the previous one (12 Call + 4 Ready + 8 Response).
            double beat = 8;
            for (int round = 1; round <= 3; round++)
                for (int pair = 1; pair <= 2; pair++)
                {
                    double start = (beat + 12) * secondsPerBeat;
                    phrases[phraseIndex++] = new RhythmPhrase(start, start + 8 * secondsPerBeat, round, pair);
                    int noteIndex = 0;
                    foreach (int slot in patterns[round - 1])
                    {
                        bool capture = round == 3 && pair == 2 && slot == 30;
                        int lane = capture ? 2 : noteIndex % 3;
                        cues[cueIndex] = new RhythmCue(cueIndex, start + slot * secondsPerBeat / 4, round, pair, capture, lane);
                        cueIndex++;
                        noteIndex++;
                    }
                    beat += 24;
                }
            return new RhythmChart(cues, phrases, phrases[phrases.Length - 1].End);
        }

        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
