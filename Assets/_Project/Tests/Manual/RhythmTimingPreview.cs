using BeatCatch.Audio;
using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.UI;

namespace BeatCatch.Validation
{
    public sealed class RhythmTimingPreview : MonoBehaviour
    {
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmAudioPlayer audioPlayer;
        [SerializeField] private RhythmInputBridge input;
        [SerializeField] private InputModeController modes;
        [SerializeField] private Text timingText;
        [SerializeField] private Image beatLight;
        [SerializeField] private Text measurementText;
        [System.NonSerialized] private TimingMeasurementStats keyboardStats;
        [System.NonSerialized] private TimingMeasurementStats screenStats;
        private string latest = "Press START, then Z / X on a beat.";
        private int requests;
        [SerializeField] private RhythmJudgementController judgement;
        private void OnEnable()
        {
            EnsureStats();
            input.InputTimed += OnInputTimed;
            clock.Started += OnStarted;
            modes.ModeChanged += OnModeChanged;
        }
        private void OnDisable()
        {
            if (input != null) input.InputTimed -= OnInputTimed;
            if (clock != null) clock.Started -= OnStarted;
            if (modes != null) modes.ModeChanged -= OnModeChanged;
            if (audioPlayer != null) audioPlayer.StopPlayback();
        }
        private void EnsureStats()
        {
            if (keyboardStats == null) keyboardStats = new TimingMeasurementStats();
            if (screenStats == null) screenStats = new TimingMeasurementStats();
        }
        private void OnStarted()
        {
            EnsureStats();
            keyboardStats.Clear();
            screenStats.Clear();
            requests = 0;
            latest = "Scheduled - inputs accepted after audio starts.";
        }
        private void OnModeChanged(InputMode mode)
        {
            if (mode == InputMode.Rhythm && judgement != null && judgement.Battle != null && judgement.Battle.IsPaused)
                judgement.Resume();
            else if (mode != InputMode.Rhythm)
            {
                if (mode != InputMode.UI || judgement == null || !judgement.Pause()) audioPlayer.StopPlayback();
            }
        }
        public void StartAudio() { modes.RequestMode(InputMode.Rhythm); audioPlayer.StartPlayback(); }
        public void StopAudio() { audioPlayer.StopPlayback(); }
        private void OnInputTimed(TimedRhythmInput value)
        {
            EnsureStats();
            if (value.Original.Clock == InputClock.InputSystem) keyboardStats.Add(value.ErrorSeconds);
            else screenStats.Add(value.ErrorSeconds);
            requests++;
            latest = $"{(value.IsCapture ? "X" : "Z")} / {value.Original.Clock} / input #{requests}\n" +
                $"Song time {value.SongTime:F4}s / nearest beat {value.NearestBeatIndex + 1}\n" +
                $"Error {value.ErrorSeconds * 1000:+0.0;-0.0;0.0} ms (positive = late)";
        }
        private void Update()
        {
            int beat = clock.CurrentBeatIndex;
            double duration = clock.DurationSeconds > 0 ? clock.DurationSeconds :
                (audioPlayer.Clip != null ? (double)audioPlayer.Clip.samples / audioPlayer.Clip.frequency : 0);
            int totalBeats = duration > 0 ? (int)System.Math.Ceiling(duration / clock.SecondsPerBeat - 1e-9) : 0;
            timingText.text = $"{clock.Bpm:F0} BPM / {audioPlayer.Status}\n" +
                $"Bar {beat / 4 + 1} / Beat {beat % 4 + 1} / {totalBeats} beats\n" +
                $"Elapsed {clock.ElapsedSeconds:F3} / {duration:F3}s\n" + latest;
            if (measurementText != null)
                measurementText.text = FormatStats("KEYBOARD", keyboardStats) + "\n" + FormatStats("SCREEN", screenStats);
            bool flash = clock.IsActive && !clock.IsScheduled && clock.ElapsedSeconds % clock.SecondsPerBeat < 0.09;
            beatLight.color = flash ? new Color(0.25f, 1f, 0.55f) : new Color(0.12f, 0.2f, 0.25f);
        }
        private static string FormatStats(string label, TimingMeasurementStats stats)
        {
            if (stats == null || stats.Count == 0) return label + ": n=0 / Mean --\nMean |error| -- / Max |error| --";
            return $"{label}: n={stats.Count} / Mean {stats.MeanMilliseconds:+0.0;-0.0;0.0} ms\n" +
                $"Mean |error| {stats.MeanAbsoluteMilliseconds:F1} ms / Max |error| {stats.MaximumAbsoluteMilliseconds:F1} ms";
        }
    }
}
