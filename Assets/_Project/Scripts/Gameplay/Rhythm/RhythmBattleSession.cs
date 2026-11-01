using System;

namespace BeatCatch.Rhythm
{
    // Owns battle progress; input/audio/UI adapters never restore individual score fields.
    public sealed class RhythmBattleSession
    {
        public RhythmJudgementSession Judgement { get; }
        public RhythmSegment[] Segments { get; }
        public RhythmCaptureAttempt Capture { get; }
        public RhythmSegment CurrentSegment => Segments[segmentIndex];
        public bool IsPaused { get; private set; }
        public bool IsFinished => Capture.IsResolved;
        public string MonsterInstanceId { get; }
        public string MonsterDefinitionId { get; }
        public event Action<CaptureResult> Resolved;
        public event Action<int> RoundCleared;
        private readonly RhythmChart chart;
        private int clearedRounds;
        private int segmentIndex;
        private RhythmJudgementSnapshot snapshot;

        public RhythmBattleSession(RhythmChart chart, double secondsPerBeat, Func<double> random,
            string monsterInstanceId = "", string monsterDefinitionId = "")
        {
            this.chart = chart;
            MonsterInstanceId = monsterInstanceId;
            MonsterDefinitionId = monsterDefinitionId;
            Judgement = new RhythmJudgementSession(chart);
            Segments = RhythmTimeline.CreateSegments(chart, secondsPerBeat);
            int captures = 0;
            double captureTime = 0;
            foreach (var cue in chart.Cues)
                if (cue.IsCapture) { captures++; captureTime = cue.SongTime; }
            if (captures != 1) throw new ArgumentException("Exactly one final capture cue required.", nameof(chart));
            Capture = new RhythmCaptureAttempt(captureTime, random);
            Capture.Resolved += result => { CompleteRound(CurrentSegment.Round); Resolved?.Invoke(result); };
            snapshot = Judgement.CaptureSnapshot();
        }

        public void Advance(double correctedSongTime)
        {
            if (IsPaused || IsFinished || !RhythmChart.Finite(correctedSongTime)) return;
            while (segmentIndex + 1 < Segments.Length && correctedSongTime >= Segments[segmentIndex + 1].Start)
            {
                var previous = CurrentSegment;
                var next = Segments[++segmentIndex];
                Judgement.Advance(next.Start);
                if (previous.Round != next.Round) CompleteRound(previous.Round);
                // Ready has no scoring except the upcoming Response's early window.
                // Reuse its entry snapshot, captured before that window opened.
                bool responseAfterReady = next.Kind == RhythmPhaseKind.Response && previous.Kind == RhythmPhaseKind.Ready &&
                    previous.Round == next.Round && previous.Pair == next.Pair;
                if (!responseAfterReady) snapshot = Judgement.CaptureSnapshot();
            }
            Judgement.Advance(correctedSongTime);
            Capture.Advance(correctedSongTime, Judgement.Gauge);
        }

        private void CompleteRound(int round)
        {
            int flag = 1 << (round - 1);
            if ((clearedRounds & flag) != 0) return;
            bool hasNotes = false;
            foreach (var cue in chart.Cues)
            {
                if (cue.Round != round || cue.IsCapture) continue;
                hasNotes = true;
                var grade = Judgement.GetGrade(cue.Id);
                if (grade != RhythmGrade.Perfect && grade != RhythmGrade.Good) return;
            }
            if (!hasNotes) return;
            clearedRounds |= flag;
            RoundCleared?.Invoke(round);
        }

        public RhythmJudgementResult PressBeat(double correctedSongTime)
        {
            if (IsPaused || IsFinished) return new RhythmJudgementResult(RhythmResultKind.Ignored);
            Advance(correctedSongTime);
            return IsFinished ? new RhythmJudgementResult(RhythmResultKind.Ignored) : Judgement.Press(correctedSongTime);
        }

        public RhythmJudgementResult PressBeat(double correctedSongTime, int lane)
        {
            if (IsPaused || IsFinished) return new RhythmJudgementResult(RhythmResultKind.Ignored);
            Advance(correctedSongTime);
            if (IsFinished) return new RhythmJudgementResult(RhythmResultKind.Ignored);
            if (lane == 2 && Capture.TryPress(correctedSongTime, Judgement.Gauge))
                return new RhythmJudgementResult(RhythmResultKind.Ignored);
            return Judgement.Press(correctedSongTime, lane);
        }

        public bool PressCapture(double correctedSongTime)
        {
            if (IsPaused || IsFinished) return false;
            Advance(correctedSongTime); // settle preceding Z misses before freezing capture probability
            return !IsFinished && Capture.TryPress(correctedSongTime, Judgement.Gauge);
        }

        public bool Pause(double correctedSongTime)
        {
            if (IsPaused || IsFinished) return false;
            Advance(correctedSongTime);
            if (IsFinished) return false;
            IsPaused = true;
            return true;
        }

        public double Resume()
        {
            if (!IsPaused || IsFinished) throw new InvalidOperationException("No paused battle to resume.");
            Judgement.RestoreSnapshot(snapshot);
            IsPaused = false;
            return CurrentSegment.Start;
        }
    }
}
