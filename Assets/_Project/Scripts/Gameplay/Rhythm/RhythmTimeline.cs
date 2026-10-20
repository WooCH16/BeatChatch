using System;
using System.Collections.Generic;

namespace BeatCatch.Rhythm
{
    public enum RhythmPhaseKind { InitialReady, Call, Ready, Response }

    public readonly struct RhythmSegment
    {
        public RhythmPhaseKind Kind { get; }
        public double Start { get; }
        public double End { get; }
        public int Round { get; }
        public int Pair { get; }
        public RhythmSegment(RhythmPhaseKind kind, double start, double end, int round, int pair)
        { Kind = kind; Start = start; End = end; Round = round; Pair = pair; }
    }

    public static class RhythmTimeline
    {
        public static RhythmSegment[] CreateSegments(RhythmChart chart, double secondsPerBeat)
        {
            if (chart == null || chart.Phrases.Length == 0 || !RhythmChart.Finite(secondsPerBeat) || secondsPerBeat <= 0)
                throw new ArgumentException("Chart phrases and positive beat duration required.");
            var segments = new List<RhythmSegment>();
            double initialEnd = chart.Phrases[0].Start - 12 * secondsPerBeat;
            if (initialEnd < 0) throw new ArgumentException("Chart has no Call/Ready lead-in.", nameof(chart));
            if (initialEnd > 0) segments.Add(new RhythmSegment(RhythmPhaseKind.InitialReady, 0, initialEnd, 1, 1));
            foreach (var phrase in chart.Phrases)
            {
                segments.Add(new RhythmSegment(RhythmPhaseKind.Call, phrase.Start - 12 * secondsPerBeat,
                    phrase.Start - 4 * secondsPerBeat, phrase.Round, phrase.Pair));
                segments.Add(new RhythmSegment(RhythmPhaseKind.Ready, phrase.Start - 4 * secondsPerBeat,
                    phrase.Start, phrase.Round, phrase.Pair));
                segments.Add(new RhythmSegment(RhythmPhaseKind.Response, phrase.Start, phrase.End, phrase.Round, phrase.Pair));
            }
            return segments.ToArray();
        }
    }
}
