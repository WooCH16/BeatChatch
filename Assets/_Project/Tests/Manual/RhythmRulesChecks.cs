using System;
using System.Globalization;
using System.Text;
using BeatCatch.Rhythm;

namespace BeatCatch.Tests.Manual
{
    // Uses the production rules directly; callable without Unity or a test package.
    public static class RhythmRulesChecks
    {
        private static int checks;

        public static string RunAll()
        {
            checks = 0;
            ChartContract();
            BoundariesAndConsumption();
            ScoringAndFever();
            EmptyInputPolicy();
            OffsetConsistency();
            LaneTargeting();
            ResultLanes();
            string sweep = SpamComparison();
            return checks + " checks passed. " + sweep;
        }

        private static RhythmChart Fixture(int count, double spacing = .5)
        {
            var cues = new RhythmCue[count];
            for (int i = 0; i < count; i++)
                cues[i] = new RhythmCue(i, 1 + i * spacing, i < 6 ? 1 : i < 14 ? 2 : 3, 1);
            return new RhythmChart(cues, new[] { new RhythmPhrase(0, count * spacing + 3, 1, 1) }, count * spacing + 3);
        }

        private static void ChartContract()
        {
            var chart = RhythmChart.CreateDefault(60d / 128d);
            Equal(chart.Cues.Length, 72, "default 72 response cues");
            Equal(chart.Phrases.Length, 6, "default six response phrases");
            Near(chart.DurationSeconds, 148 * 60d / 128d, "148 beat duration");
            Near(chart.Phrases[0].Start, 20 * 60d / 128d, "first phrase starts at beat 20");
            Near(chart.Phrases[1].Start - chart.Phrases[0].Start, 24 * 60d / 128d, "phrases 24 beats apart");
            int capture = 0, z = 0;
            for (int i = 0; i < chart.Cues.Length; i++)
            {
                Equal(chart.Cues[i].Id, i, "stable cue ID");
                if (chart.Cues[i].IsCapture) capture++; else z++;
                if (i > 0) Check(chart.Cues[i].SongTime > chart.Cues[i - 1].SongTime, "chronological cues");
            }
            Equal(z, 71, "71 scoring Z cues");
            Equal(capture, 1, "single capture cue");
            Check(chart.Cues[71].IsCapture && chart.Cues[71].Round == 3 && chart.Cues[71].Pair == 2, "last cue is final X");
            Near(new RhythmJudgementSession(chart).BaseScore, 130d / 71d, "base score excludes X");
            for (int p = 0; p < 6; p++)
            {
                Near(chart.Phrases[p].Start, (20 + 24 * p) * 60d / 128d, "response phrase start");
                Near(chart.Phrases[p].End - chart.Phrases[p].Start, 8 * 60d / 128d, "response phrase length");
                Equal(chart.Phrases[p].Round, p / 2 + 1, "phrase round");
                Equal(chart.Phrases[p].Pair, p % 2 + 1, "phrase pair");
            }
            var session = new RhythmJudgementSession(chart);
            foreach (var cue in chart.Cues) if (!cue.IsCapture) session.Press(cue.SongTime);
            session.Advance(chart.DurationSeconds + 1);
            Equal(session.ConsumedCount, 71, "capture never consumed by scoring");
            Equal(session.MissCount, 0, "capture never generates scoring Miss");
            Equal(session.GetGrade(71), RhythmGrade.Pending, "capture grade remains outside Z session");
        }

        private static void BoundariesAndConsumption()
        {
            double[] offsets = { -.120001, -.120, -.119999, -.070001, -.070, -.069999, 0, .069999, .070, .070001, .119999, .120, .120001 };
            foreach (double offset in offsets)
            {
                var session = new RhythmJudgementSession(Fixture(1));
                session.Press(1 + offset);
                session.Advance(2);
                var expected = Math.Abs(offset) <= .070 ? RhythmGrade.Perfect : Math.Abs(offset) <= .120 ? RhythmGrade.Good : RhythmGrade.Miss;
                Equal(session.GetGrade(0), expected, "boundary " + offset.ToString("F6", CultureInfo.InvariantCulture));
                Equal(session.ConsumedCount, 1, "boundary consumed once");
            }
            var deadline = new RhythmJudgementSession(Fixture(1));
            deadline.Advance(1.120);
            Equal(deadline.GetGrade(0), RhythmGrade.Pending, "inclusive Good boundary remains pending");
            Equal(deadline.Press(1.120).Kind, RhythmResultKind.Good, "input at final inclusive boundary");
            deadline.Advance(50);
            Equal(deadline.MissCount, 0, "successful cue never becomes Miss");
            var miss = new RhythmJudgementSession(Fixture(1));
            int missEvents = 0;
            miss.Judged += delegate(RhythmJudgementResult result) { if (result.Kind == RhythmResultKind.Miss) missEvents++; };
            miss.Advance(1.120001);
            miss.Advance(2);
            miss.Press(2);
            Equal(miss.MissCount, 1, "Miss emitted once");
            Equal(missEvents, 1, "Miss callback emitted once");
            Near(miss.Gauge, 0, "Miss gauge lower bound");
            var duplicate = new RhythmJudgementSession(Fixture(1));
            duplicate.Press(1);
            double score = duplicate.Gauge;
            duplicate.Press(1);
            Equal(duplicate.PerfectCount, 1, "duplicate callbacks cannot score twice");
            Near(duplicate.Gauge, score, "duplicate first grace leaves reward unchanged");

            var dense = new RhythmJudgementSession(Fixture(2, .1171875));
            Equal(dense.Press(1.080).CueId, 1, "nearest pending cue in overlapping windows");
            Equal(dense.Press(1.100).CueId, 0, "remaining overlapping cue independently eligible");
            Equal(dense.ConsumedCount, 2, "dense cues each consumed once");
            var tie = new RhythmJudgementSession(Fixture(2, .1171875));
            Equal(tie.Press(1.05859375).CueId, 0, "equal distance favors earlier cue");
            var expired = new RhythmJudgementSession(Fixture(2, .1171875));
            Equal(expired.Press(1.121).CueId, 1, "expired older cue cannot steal next cue");
            Equal(expired.GetGrade(0), RhythmGrade.Miss, "input finalizes older expired cue");
            var delayed = new RhythmJudgementSession(Fixture(1));
            delayed.Advance(1.02);
            Equal(delayed.Press(1).Kind, RhythmResultKind.Perfect, "delivered timestamp can precede last tick while pending");
            Equal(delayed.ConsumedCount, 1, "delayed pending input consumed once");
            var finalized = new RhythmJudgementSession(Fixture(1));
            finalized.Advance(1.121);
            finalized.Press(1);
            Equal(finalized.GetGrade(0), RhythmGrade.Miss, "delayed input cannot rewrite finalized Miss");
            Equal(finalized.ConsumedCount, 1, "delayed finalized input cannot consume twice");
        }

        private static void ScoringAndFever()
        {
            var rewards = new RhythmJudgementSession(Fixture(3));
            double b = rewards.BaseScore;
            rewards.Press(1);
            Near(rewards.Gauge, b, "Perfect reward B");
            Equal(rewards.Combo, 1, "Perfect combo");
            Equal(rewards.FeverPoints, 2, "Perfect fever two points");
            rewards.Press(1.6);
            Near(rewards.Gauge, 1.5 * b, "Good reward half B");
            Equal(rewards.FeverPoints, 3, "Good fever one point");
            rewards.Advance(2.121);
            Near(rewards.Gauge, .5 * b, "Miss costs B");
            Equal(rewards.Combo, 0, "Miss resets combo");
            Equal(rewards.FeverPoints, 0, "Miss resets fever points");
            Equal(rewards.FeverRemaining, 0, "Miss resets fever remaining");

            var chart = Fixture(18);
            var fever = new RhythmJudgementSession(chart);
            b = fever.BaseScore;
            for (int i = 0; i < 6; i++) fever.Press(chart.Cues[i].SongTime);
            Equal(fever.FeverRemaining, 8, "12 points trigger next eight successes");
            Equal(fever.FeverPoints, 0, "trigger clears accumulation");
            Near(fever.Gauge, 6 * b, "triggering hit not boosted");
            fever.Press(chart.Cues[6].SongTime);
            Near(fever.Gauge, 7.5 * b, "first round-two success boosted");
            Equal(fever.FeverRemaining, 7, "fever survives round transition");
            for (int i = 7; i < 14; i++) fever.Press(chart.Cues[i].SongTime);
            Near(fever.Gauge, 18 * b, "exactly eight boosted successes");
            Equal(fever.FeverRemaining, 0, "eight successes exhaust fever");
            Equal(fever.FeverPoints, 0, "boosted successes do not accumulate fever");
            fever.Press(chart.Cues[14].SongTime);
            Near(fever.Gauge, 19 * b, "ninth success ordinary reward");
            Equal(fever.FeverPoints, 2, "fresh accumulation after fever");
            var good = new RhythmJudgementSession(Fixture(14));
            for (int i = 0; i < 12; i++) good.Press(1 + i * .5 + .1);
            Equal(good.FeverRemaining, 8, "12 Good trigger fever");
            Near(good.Gauge, 6 * good.BaseScore, "Good threshold rewards");
            good.Advance(7.121);
            Equal(good.FeverRemaining, 0, "Miss cancels active fever");
            Equal(good.FeverPoints, 0, "Miss clears active fever accumulation");
            var normal = new RhythmJudgementSession(RhythmChart.CreateDefault(60d / 128d));
            var normalChart = RhythmChart.CreateDefault(60d / 128d);
            foreach (var cue in normalChart.Cues) if (!cue.IsCapture) normal.Press(cue.SongTime);
            Check(normal.Gauge > 130, "gauge upper bound is open");
            Equal(normal.Combo, 71, "normal all-Perfect combo");
        }

        private static void EmptyInputPolicy()
        {
            var chart = new RhythmChart(new[] { new RhythmCue(0, 1, 1, 1), new RhythmCue(1, 5, 1, 2), new RhythmCue(2, 8, 2, 1) },
                new[] { new RhythmPhrase(0, 3, 1, 1), new RhythmPhrase(4, 7, 1, 2), new RhythmPhrase(7.5, 10, 2, 1) }, 10);
            var session = new RhythmJudgementSession(chart);
            Equal(session.Press(-1).Kind, RhythmResultKind.Ignored, "outside response ignored");
            session.Press(1);
            double b = session.BaseScore;
            Equal(session.Press(1.3).Kind, RhythmResultKind.EmptyGrace, "first empty grace");
            Equal(session.Press(1.499999).Kind, RhythmResultKind.EmptyCooldown, "just before 200ms suppressed");
            Equal(session.Press(1.5).Kind, RhythmResultKind.EmptyGrace, "200ms inclusive next grace");
            Equal(session.EmptyCount, 2, "cooldown does not consume grace");
            Equal(session.Press(1.7).Kind, RhythmResultKind.EmptyPenalty, "third empty penalized");
            Near(session.Gauge, 0, "2B penalty with zero floor");
            Equal(session.Combo, 0, "empty penalty resets combo");
            Equal(session.FeverPoints, 0, "empty penalty clears fever points");
            Equal(session.PenaltyCount, 1, "one penalty counted");
            session.Press(5);
            Equal(session.Press(5.3).Kind, RhythmResultKind.EmptyGrace, "new phrase resets empty grace");
            Near(session.Gauge, b, "new phrase grace preserves reward");
            session.Press(5.5);
            session.Press(5.7);
            Equal(session.PenaltyCount, 2, "new phrase third empty penalty");

            var feverChart = Fixture(10, 1);
            var fever = new RhythmJudgementSession(feverChart);
            for (int i = 0; i < 6; i++) fever.Press(feverChart.Cues[i].SongTime);
            fever.Press(6.2);
            Equal(fever.FeverRemaining, 8, "grace does not spend fever success");
            fever.Press(6.4);
            fever.Press(6.6);
            Equal(fever.FeverRemaining, 0, "empty penalty cancels active fever");
        }

        private static void OffsetConsistency()
        {
            foreach (double offset in new[] { -.2, 0d, .2 })
            {
                var session = new RhythmJudgementSession(Fixture(1));
                double rawInput = 1 + offset + .120;
                double rawTick = 1 + offset + .120;
                session.Advance(rawTick - offset);
                Equal(session.GetGrade(0), RhythmGrade.Pending, "offset boundary not prematurely missed");
                Equal(session.Press(rawInput - offset).Kind, RhythmResultKind.Good, "input offset applied once");
                session.Advance(rawTick - offset + .001);
                Equal(session.MissCount, 0, "offset success remains consumed");
                var missing = new RhythmJudgementSession(Fixture(1));
                missing.Advance(rawTick - offset + .000001);
                Equal(missing.MissCount, 1, "same corrected clock expires missing cue");
                var perfect = new RhythmJudgementSession(Fixture(1));
                Equal(perfect.Press((1 + offset) - offset).Kind, RhythmResultKind.Perfect, "offset nominal Perfect");
            }
        }

        private static string SpamComparison()
        {
            var chart = RhythmChart.CreateDefault(60d / 128d);
            var perfect = new RhythmJudgementSession(chart);
            var good = new RhythmJudgementSession(chart);
            var missing = new RhythmJudgementSession(chart);
            foreach (var cue in chart.Cues)
            {
                if (cue.IsCapture) continue;
                perfect.Press(cue.SongTime);
                good.Press(cue.SongTime - .1);
            }
            perfect.Advance(chart.DurationSeconds + 1);
            good.Advance(chart.DurationSeconds + 1);
            missing.Advance(chart.DurationSeconds + 1);
            Equal(perfect.PerfectCount, 71, "normal Perfect chart");
            Equal(good.GoodCount, 71, "normal Good chart");
            Equal(missing.MissCount, 71, "missing chart all Miss");
            Near(missing.Gauge, 0, "missing chart zero gauge");
            var report = new StringBuilder("Normal Perfect=" + F(perfect.Gauge) + ", Good=" + F(good.Gauge) + ", missing=" + F(missing.Gauge) + ". ");
            foreach (int hz in new[] { 8, 10 })
            {
                double legacyMax = 0, defendedMax = 0;
                double legacyCaptureMax = 0, defendedCaptureMax = 0;
                double captureStart = chart.Cues[chart.Cues.Length - 1].SongTime - .100;
                double captureEnd = chart.Cues[chart.Cues.Length - 1].SongTime + .100;
                int runs = 0;
                foreach (double jitter in new[] { 0d, .010, .020 })
                {
                    for (int phase = 0; phase < 100; phase++)
                    {
                        for (int seed = 0; seed < (jitter == 0 ? 1 : 20); seed++)
                        {
                            var legacy = new RhythmJudgementSession(chart, .25);
                            var defended = new RhythmJudgementSession(chart, 2);
                            uint state = (uint)(seed + 1);
                            bool captureStarted = false, captureEnded = false;
                            for (int n = 0; ; n++)
                            {
                                double time = phase / (100d * hz) + n / (double)hz;
                                if (time > chart.DurationSeconds + .3) break;
                                state = unchecked(state * 1664525u + 1013904223u);
                                double noise = ((state >> 8) / 16777215d * 2 - 1) * jitter;
                                time += noise;
                                if (!captureStarted && time >= captureStart)
                                {
                                    legacy.Advance(captureStart);
                                    defended.Advance(captureStart);
                                    captureStarted = true;
                                    legacyCaptureMax = Math.Max(legacyCaptureMax, legacy.Gauge);
                                    defendedCaptureMax = Math.Max(defendedCaptureMax, defended.Gauge);
                                }
                                if (!captureEnded && time > captureEnd)
                                {
                                    legacy.Advance(captureEnd);
                                    defended.Advance(captureEnd);
                                    captureEnded = true;
                                    legacyCaptureMax = Math.Max(legacyCaptureMax, legacy.Gauge);
                                    defendedCaptureMax = Math.Max(defendedCaptureMax, defended.Gauge);
                                }
                                bool insideCapture = time >= captureStart && time <= captureEnd;
                                if (insideCapture)
                                {
                                    legacyCaptureMax = Math.Max(legacyCaptureMax, legacy.Gauge);
                                    defendedCaptureMax = Math.Max(defendedCaptureMax, defended.Gauge);
                                }
                                legacy.Press(time);
                                defended.Press(time);
                                if (insideCapture)
                                {
                                    legacyCaptureMax = Math.Max(legacyCaptureMax, legacy.Gauge);
                                    defendedCaptureMax = Math.Max(defendedCaptureMax, defended.Gauge);
                                }
                            }
                            legacy.Advance(chart.DurationSeconds + 1);
                            defended.Advance(chart.DurationSeconds + 1);
                            legacyMax = Math.Max(legacyMax, legacy.Gauge);
                            defendedMax = Math.Max(defendedMax, defended.Gauge);
                            runs++;
                        }
                    }
                }
                Check(defendedMax < 20, hz + "Hz all phase/jitter sweeps below 20 gauge; actual " + F(defendedMax));
                Check(defendedMax < legacyMax, hz + "Hz defense improves legacy maximum");
                Check(defendedCaptureMax < 20, hz + "Hz entire X window below 20 gauge; actual " + F(defendedCaptureMax));
                Check(defendedCaptureMax < legacyCaptureMax, hz + "Hz capture defense improves legacy maximum");
                report.Append(hz + "Hz end max legacy=" + F(legacyMax) + ", defended=" + F(defendedMax) +
                    "; X-window max legacy=" + F(legacyCaptureMax) + ", defended=" + F(defendedCaptureMax) + " (" + runs + " runs). ");
            }
            return report.ToString().TrimEnd();
        }

        private static string F(double value) { return value.ToString("F3", CultureInfo.InvariantCulture); }
        private static void LaneTargeting()
        {
            // Cue A (lane 2) is nearer to the press, but cue B (lane 0) is the only lane-0 cue inside its window.
            var cues = new[] { new RhythmCue(0, 1.0, 1, 1, false, 2), new RhythmCue(1, 1.117, 1, 1, false, 0) };
            var chart = new RhythmChart(cues, new[] { new RhythmPhrase(0, 3, 1, 1) }, 4);
            var session = new RhythmJudgementSession(chart);
            Equal(session.Press(1.055, 0).CueId, 1, "lane press targets in-lane cue inside window");
            Equal(session.GetGrade(0), RhythmGrade.Pending, "out-of-lane cue is not consumed");
            Equal(session.Press(1.055, 2).CueId, 0, "lane 2 press consumes lane 2 cue");
        }

        private static void ResultLanes()
        {
            var cues = new[] { new RhythmCue(0, 1.0, 1, 1, false, 2), new RhythmCue(1, 1.117, 1, 1, false, 0) };
            var chart = new RhythmChart(cues, new[] { new RhythmPhrase(0, 3, 1, 1) }, 4);
            var hit = new RhythmJudgementSession(chart).Press(1.0);
            Equal(hit.Kind, RhythmResultKind.Perfect, "lane-agnostic hit is Perfect");
            Equal(hit.Lane, 2, "Perfect result reports the cue's lane");

            var misses = new System.Collections.Generic.List<int>();
            var session = new RhythmJudgementSession(chart);
            session.Judged += result => { if (result.Kind == RhythmResultKind.Miss) misses.Add(result.Lane); };
            session.Advance(2);
            Equal(misses.Count, 2, "both untouched cues report Miss");
            Equal(misses[0], 2, "Miss event reports the missed cue's lane");
            Equal(misses[1], 0, "Miss event reports the second cue's lane");

            Equal(new RhythmJudgementSession(chart).Press(2.5, 1).Lane, 1, "empty tap reports the input lane");
            Equal(new RhythmJudgementSession(chart).Press(2.5).Lane, -1, "lane-agnostic empty tap has no lane");
        }

        private static void Near(double actual, double expected, string name) { Check(Math.Abs(actual - expected) < 1e-7, name + " expected " + expected + ", actual " + actual); }
        private static void Equal<T>(T actual, T expected, string name) { Check(object.Equals(actual, expected), name + " expected " + expected + ", actual " + actual); }
        private static void Check(bool passed, string name)
        {
            if (!passed) throw new InvalidOperationException("Rhythm rules check failed: " + name);
            checks++;
        }
    }
}
