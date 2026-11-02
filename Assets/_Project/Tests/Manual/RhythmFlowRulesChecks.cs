using System;
using System.Globalization;
using System.Text;
using BeatCatch.Rhythm;

namespace BeatCatch.Tests.Manual
{
    public static class RhythmFlowRulesChecks
    {
        private static int checks;
        private const double Beat = 60d / 128d;

        public static string RunAll()
        {
            checks = 0;
            SnapshotRollback();
            SnapshotCooldownAndClock();
            Timeline();
            CaptureWindowsAndProbability();
            BattleFlowAndRollback();
            RoundClearEvents();
            return checks + " flow checks passed (snapshot, timeline, capture, battle rollback).";
        }

        private static void RoundClearEvents()
        {
            var chart = RhythmChart.CreateDefault(Beat);
            var battle = new RhythmBattleSession(chart, Beat, () => 1d);
            var rounds = new System.Collections.Generic.List<int>();
            battle.RoundCleared += rounds.Add;
            foreach (var cue in chart.Cues)
            {
                if (cue.IsCapture) continue;
                battle.PressBeat(cue.SongTime - (cue.Id % 2 == 0 ? 0 : .09));
                if (cue.Id == 7) Equal(rounds.Count, 0, "first response alone does not clear a round");
                if (cue.Id == 15) Equal(rounds.Count, 0, "last note waits for round end");
            }
            Equal(rounds.Count, 2, "first two rounds clear at their boundaries");
            Equal(rounds[0], 1, "round one emits once");
            Equal(rounds[1], 2, "round two emits once");
            battle.Advance(chart.DurationSeconds + 1);
            Equal(rounds.Count, 3, "last round clears even when final X is missed");
            Equal(rounds[2], 3, "last round is reported");
            battle.Advance(chart.DurationSeconds + 2);
            Equal(rounds.Count, 3, "finished battle never repeats clear");

            battle = new RhythmBattleSession(chart, Beat, () => 1d);
            int emitted = 0;
            battle.RoundCleared += _ => emitted++;
            foreach (var cue in chart.Cues)
                if (cue.Round == 1 && cue.Id != 0) battle.PressBeat(cue.SongTime);
            battle.Advance(chart.Phrases[1].End);
            Equal(emitted, 0, "one Miss blocks the round clear");

            battle = new RhythmBattleSession(chart, Beat, () => 1d);
            emitted = 0;
            battle.RoundCleared += _ => emitted++;
            foreach (var cue in chart.Cues)
                if (cue.Round == 1) battle.PressBeat(cue.SongTime);
            double boundary = chart.Phrases[1].End;
            battle.Advance(boundary);
            Equal(emitted, 1, "round boundary emits clear");
            Check(battle.Pause(boundary + .1), "pause after clear");
            double restart = battle.Resume();
            battle.Advance(restart);
            Equal(emitted, 1, "pause resume never repeats a cleared round");

            battle = new RhythmBattleSession(chart, Beat, () => 1d);
            emitted = 0;
            bool clearBeforeCaptureResult = false;
            battle.RoundCleared += _ => emitted++;
            battle.Resolved += _ => clearBeforeCaptureResult = emitted == 3;
            foreach (var cue in chart.Cues)
                if (!cue.IsCapture) battle.PressBeat(cue.SongTime);
            Check(battle.PressCapture(chart.Cues[chart.Cues.Length - 1].SongTime - .09), "early final X accepted");
            Check(clearBeforeCaptureResult, "last round clear precedes capture result");
            Equal(emitted, 3, "early X still clears exactly three rounds");
        }

        private static void SnapshotRollback()
        {
            var chart = RhythmChart.CreateDefault(Beat);
            var session = new RhythmJudgementSession(chart);
            var phrase = chart.Phrases[0];
            for (int i = 0; i < 8; i++) session.Press(chart.Cues[i].SongTime);
            session.Advance(phrase.End);
            var snapshot = session.CaptureSnapshot();
            string original = State(session, chart);
            int events = 0;
            session.Judged += delegate { events++; };
            MutateSecondPhrase(session, chart);
            string replayExpected = State(session, chart);
            int beforeRestore = events;
            session.RestoreSnapshot(snapshot);
            Equal(events, beforeRestore, "restore emits no judgement events");
            Equal(State(session, chart), original, "restore all state and grades");
            for (int i = 0; i < 8; i++) Equal(session.GetGrade(i), RhythmGrade.Perfect, "previous phrase retained");
            for (int i = 8; i < 16; i++) Equal(session.GetGrade(i), RhythmGrade.Pending, "current phrase reset");
            MutateSecondPhrase(session, chart);
            Equal(State(session, chart), replayExpected, "replay after restore deterministic");
            session.RestoreSnapshot(snapshot);
            session.RestoreSnapshot(snapshot);
            Equal(State(session, chart), original, "snapshot immutable across repeated restore");
            bool rejected = false;
            try { new RhythmJudgementSession(chart).RestoreSnapshot(snapshot); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "foreign session snapshot rejected");
        }

        private static void MutateSecondPhrase(RhythmJudgementSession session, RhythmChart chart)
        {
            session.Press(chart.Cues[8].SongTime);
            session.Press(chart.Cues[9].SongTime + .1);
            session.Advance(chart.Cues[10].SongTime + .121);
            double empty = chart.Cues[10].SongTime + .200;
            session.Press(empty);
            session.Press(empty + .2);
            session.Press(empty + .4);
            session.Advance(chart.Phrases[1].End + .001);
        }

        private static void SnapshotCooldownAndClock()
        {
            var chart = new RhythmChart(new[] { new RhythmCue(0, 5, 1, 1), new RhythmCue(1, 10, 1, 2) },
                new[] { new RhythmPhrase(0, 7, 1, 1), new RhythmPhrase(7, 12, 1, 2) }, 12);
            var session = new RhythmJudgementSession(chart);
            session.Press(1);
            session.Press(1.2);
            var snapshot = session.CaptureSnapshot();
            session.Press(1.4);
            session.Advance(11);
            session.RestoreSnapshot(snapshot);
            Equal(session.Press(1.399999).Kind, RhythmResultKind.EmptyCooldown, "restored empty cooldown");
            Equal(session.Press(1.4).Kind, RhythmResultKind.EmptyPenalty, "restored third-empty grace count");
            session.Advance(5.121);
            Equal(session.GetGrade(0), RhythmGrade.Miss, "restored Advance horizon can advance again");
            Equal(session.GetGrade(1), RhythmGrade.Pending, "future grade restored pending");
        }

        private static void Timeline()
        {
            var chart = RhythmChart.CreateDefault(Beat);
            var segments = RhythmTimeline.CreateSegments(chart, Beat);
            Equal(segments.Length, 19, "19 timeline segments");
            Equal(segments[0].Kind, RhythmPhaseKind.InitialReady, "initial ready");
            Near(segments[0].Start, 0, "timeline starts zero");
            Near(segments[0].End, 4 * Beat, "initial four beats");
            for (int i = 1; i < segments.Length; i++)
            {
                Near(segments[i].Start, segments[i - 1].End, "contiguous timeline");
                int phase = (i - 1) % 3;
                Equal(segments[i].Kind, phase == 0 ? RhythmPhaseKind.Call : phase == 1 ? RhythmPhaseKind.Ready : RhythmPhaseKind.Response, "Call Ready Response order");
                Near(segments[i].End - segments[i].Start, (phase == 0 ? 12 : phase == 1 ? 4 : 8) * Beat, "phase length");
                Equal(segments[i].Round, (i - 1) / 6 + 1, "phase round");
                Equal(segments[i].Pair, ((i - 1) / 3) % 2 + 1, "phase pair");
            }
            Near(segments[18].End, 148 * Beat, "three rounds total duration");
            // Each monster demonstration note falls from the top (1.5 s) inside its own Call segment.
            const double FallSeconds = 1.5; // (HitY - TopY) / NoteSpeed in RhythmGameplayHud
            for (int k = 0; k < 6; k++)
            {
                var call = segments[1 + 3 * k];
                double firstDemo = chart.Phrases[k].Start - 12 * Beat;
                Equal(call.Kind, RhythmPhaseKind.Call, "Call segment for phrase " + k);
                Check(call.Start <= firstDemo - FallSeconds + 1e-7, "phrase " + k + " Call starts before first note enters the top");
            }
        }

        private static void CaptureWindowsAndProbability()
        {
            foreach (double offset in new[] { -.100, 0d, .100 })
            {
                int draws = 0;
                var attempt = new RhythmCaptureAttempt(10, delegate { draws++; return .2; });
                Check(attempt.TryPress(10 + offset, 30), "inclusive X boundary");
                Equal(attempt.Result.Status, CaptureStatus.Captured, "30 percent capture below threshold");
                Equal(draws, 1, "valid X one RNG draw");
            }
            var early = new RhythmCaptureAttempt(10, delegate { throw new Exception("Early X drew RNG"); });
            Check(!early.TryPress(9.899999, 100), "early X ignored");
            Check(!early.IsResolved, "early X remains pending");
            Check(!early.TryPress(double.NaN, 100), "NaN X ignored");
            Check(!early.TryPress(double.PositiveInfinity, 100), "infinite X ignored");
            early.Advance(double.NaN, 100);
            Check(!early.IsResolved, "invalid Advance ignored");
            early.Advance(10.1, 100);
            Check(!early.IsResolved, "inclusive X end not prematurely missed");
            early.Advance(10.100001, 100);
            Equal(early.Result.Status, CaptureStatus.Missed, "past X end missed");
            Equal(early.Result.Message, "놓쳤습니다.", "missing X exact message");
            Equal(early.DrawCount, 0, "missing X no RNG draw");
            Check(!early.TryPress(10, 100), "missed X cannot reroll");
            var late = new RhythmCaptureAttempt(10, delegate { throw new Exception("Late X drew RNG"); });
            Check(!late.TryPress(10.100001, 100), "late X invalid");
            Equal(late.Result.Status, CaptureStatus.Missed, "late X resolves missed");

            double[] gauges = { -1, 0, 30, 30, 34.8, 34.8, 99.9, 99.9, 100, 130 };
            double[] rolls = { 0, 0, .299999, .3, .347999, 34.8 / 100, .998999, 99.9 / 100, 1, 1 };
            bool[] captured = { false, false, true, false, true, false, true, false, true, true };
            for (int i = 0; i < gauges.Length; i++)
            {
                double roll = rolls[i];
                var attempt = new RhythmCaptureAttempt(10, delegate { return roll; });
                int resolved = 0;
                attempt.Resolved += delegate(CaptureResult result)
                {
                    resolved++;
                    Check(!attempt.TryPress(10, 100), "reentrant resolved callback cannot reroll");
                };
                Check(attempt.TryPress(10, gauges[i]), "gauge-independent X acceptance");
                Equal(attempt.Result.Status, captured[i] ? CaptureStatus.Captured : CaptureStatus.Failed, "probability threshold " + gauges[i]);
                Near(attempt.Result.ChancePercent, Math.Max(0, Math.Min(100, gauges[i])), "one gauge point one percent");
                Near(attempt.Result.Gauge, gauges[i], "capture preserves supplied gauge");
                attempt.Advance(99, 100);
                Check(!attempt.TryPress(10, 100), "resolved attempt ignores repeats");
                Equal(attempt.DrawCount, 1, "0 and 100 percent also exactly one draw");
                Equal(resolved, 1, "resolution callback only once");
            }
        }

        private static void BattleFlowAndRollback()
        {
            var chart = RhythmChart.CreateDefault(Beat);
            var battle = new RhythmBattleSession(chart, Beat, delegate { return .5; });
            foreach (var segment in battle.Segments)
            {
                battle.Advance((segment.Start + segment.End) / 2);
                Equal(battle.CurrentSegment.Kind, segment.Kind, "full battle phase progression");
                Equal(battle.CurrentSegment.Round, segment.Round, "full battle round progression");
            }
            battle.Advance(chart.DurationSeconds + .001);
            Check(battle.IsFinished, "missing final X ends battle");
            Equal(battle.Capture.Result.Status, CaptureStatus.Missed, "battle missing X result");
            Equal(battle.Capture.DrawCount, 0, "battle missing X does not draw");
            Check(!battle.Pause(chart.DurationSeconds), "finished battle cannot pause");

            for (int index = 1; index <= 2; index++)
            {
                var restart = new RhythmBattleSession(chart, Beat, delegate { return .5; });
                var segment = restart.Segments[index];
                Check(restart.Pause(segment.Start + .2), "Call or Ready pauses");
                Check(restart.IsPaused, "paused flag set");
                Near(restart.Resume(), segment.Start, "Call or Ready restarts own segment");
                Check(!restart.IsPaused, "resume clears pause flag");
            }
            var early = new RhythmBattleSession(chart, Beat, delegate { return .5; });
            double first = chart.Cues[0].SongTime;
            early.Advance(first - .5);
            early.PressBeat(first - .07);
            Equal(early.Judgement.PerfectCount, 1, "early first note scored");
            Check(early.Pause(first - .06), "pause early first-note window");
            early.Resume();
            Near(early.Judgement.Gauge, 0, "early first-note reward rolled back");
            Equal(early.Judgement.ConsumedCount, 0, "early first-note cue restored");
            early.PressBeat(first);
            Near(early.Judgement.Gauge, early.Judgement.BaseScore, "early rollback cannot farm gauge");

            var response = new RhythmBattleSession(chart, Beat, delegate { return .5; });
            for (int i = 0; i < 8; i++) response.PressBeat(chart.Cues[i].SongTime);
            double previousGauge = response.Judgement.Gauge;
            int previousFever = response.Judgement.FeverRemaining;
            response.Advance(chart.Phrases[1].Start - .3);
            response.PressBeat(chart.Cues[8].SongTime - .07);
            Check(response.Pause(chart.Phrases[1].Start + .01), "Response pause");
            Near(response.Resume(), chart.Phrases[1].Start, "Response seeks nominal start");
            Near(response.Judgement.Gauge, previousGauge, "Response preserves previous phrase gauge");
            Equal(response.Judgement.FeverRemaining, previousFever, "Response preserves previous phrase fever");
            Equal(response.Judgement.GetGrade(7), RhythmGrade.Perfect, "previous phrase grade retained");
            Equal(response.Judgement.GetGrade(8), RhythmGrade.Pending, "early current phrase grade rolled back");

            int draws = 0;
            var capture = new RhythmBattleSession(chart, Beat, delegate { draws++; return .5; });
            for (int i = 0; i < 70; i++) capture.PressBeat(chart.Cues[i].SongTime);
            double beforeMiss = capture.Judgement.Gauge;
            double x = chart.Cues[71].SongTime;
            Check(capture.PressCapture(x), "valid final X accepted");
            Equal(capture.Judgement.MissCount, 1, "preceding Z miss settled before X");
            Near(capture.Capture.Result.Gauge, beforeMiss - capture.Judgement.BaseScore, "capture uses post-Miss gauge");
            Check(capture.IsFinished, "valid X finishes battle");
            Check(!capture.PressCapture(x), "finished battle no reroll");
            Equal(draws, 1, "battle captures one RNG draw");
            var low = new RhythmBattleSession(chart, Beat, delegate { return 0; });
            Check(low.PressCapture(x), "zero gauge still accepts valid final X");
            Equal(low.Capture.Result.Status, CaptureStatus.Failed, "zero gauge cannot capture even roll zero");
            Equal(low.Capture.DrawCount, 1, "zero gauge still draws once");
        }

        private static string State(RhythmJudgementSession session, RhythmChart chart)
        {
            var text = new StringBuilder();
            text.Append(session.Gauge.ToString("R", CultureInfo.InvariantCulture)).Append('|').Append(session.Combo).Append('|')
                .Append(session.FeverPoints).Append('|').Append(session.FeverRemaining).Append('|').Append(session.PerfectCount).Append('|')
                .Append(session.GoodCount).Append('|').Append(session.MissCount).Append('|').Append(session.EmptyCount).Append('|').Append(session.PenaltyCount);
            foreach (var cue in chart.Cues) text.Append('|').Append(session.GetGrade(cue.Id));
            return text.ToString();
        }

        private static void Near(double actual, double expected, string name) { Check(Math.Abs(actual - expected) < 1e-7, name + ": expected " + expected + ", actual " + actual); }
        private static void Equal<T>(T actual, T expected, string name) { Check(object.Equals(actual, expected), name + ": expected " + expected + ", actual " + actual); }
        private static void Check(bool passed, string name)
        {
            if (!passed) throw new InvalidOperationException("Rhythm flow check failed: " + name);
            checks++;
        }
    }
}
