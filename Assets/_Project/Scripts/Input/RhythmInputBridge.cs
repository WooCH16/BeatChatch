using System;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BeatCatch.Input
{
    public readonly struct TimedRhythmInput
    {
        public bool IsCapture { get; }
        public InputTimestamp Original { get; }
        public double DspTime { get; }
        public double SongTime { get; }
        public int NearestBeatIndex { get; }
        public double ErrorSeconds { get; }
        public int SessionId { get; }
        public TimedRhythmInput(bool capture, InputTimestamp original, double dspTime, double songTime,
            int nearestBeat, double error, int sessionId)
        { IsCapture = capture; Original = original; DspTime = dspTime; SongTime = songTime;
            NearestBeatIndex = nearestBeat; ErrorSeconds = error; SessionId = sessionId; }
    }

    public sealed class RhythmInputBridge : MonoBehaviour
    {
        [SerializeField] private GameInputReader reader;
        [SerializeField] private RhythmClock clock;
        [SerializeField] private double userOffsetSeconds;
        public event Action<TimedRhythmInput> InputTimed;
        public event Action<double> InputFrameCompleted;
        public bool HasCalibration { get; private set; }
        public double InputAnchorSeconds { get; private set; }
        public double RealtimeAnchorSeconds { get; private set; }
        public double DspAnchorSeconds { get; private set; }
        private int calibratedSession;
        private double inputUpdateCutoff;
        private bool hasInputUpdateCutoff;
        public double UserOffsetSeconds
        {
            get => userOffsetSeconds;
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
                userOffsetSeconds = value;
            }
        }
        public double ToSongTime(double dspTime) => dspTime - clock.StartDspTime - userOffsetSeconds;

        private void OnEnable()
        {
            reader.BeatRequested += OnBeat;
            reader.CaptureRequested += OnCapture;
            clock.Started += RefreshAnchors;
            clock.Stopped += ClearAnchors;
            InputSystem.onBeforeUpdate += BeforeInputUpdate;
            InputSystem.onAfterUpdate += AfterInputUpdate;
            if (clock.IsActive) RefreshAnchors();
        }
        private void OnDisable()
        {
            if (reader != null) { reader.BeatRequested -= OnBeat; reader.CaptureRequested -= OnCapture; }
            if (clock != null) { clock.Started -= RefreshAnchors; clock.Stopped -= ClearAnchors; }
            InputSystem.onBeforeUpdate -= BeforeInputUpdate;
            InputSystem.onAfterUpdate -= AfterInputUpdate;
            ClearAnchors();
        }
        private void ClearAnchors() { HasCalibration = false; hasInputUpdateCutoff = false; }
        private void BeforeInputUpdate()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            inputUpdateCutoff = InputState.currentTime;
            hasInputUpdateCutoff = HasCalibration && clock.IsActive;
        }
        private void AfterInputUpdate()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic || !hasInputUpdateCutoff) return;
            hasInputUpdateCutoff = false;
            // Use the start of the processed input update, not the later render frame time.
            // Events arriving after this cutoff may legitimately be processed next frame.
            double cutoffDsp = ToDspTime(new InputTimestamp(inputUpdateCutoff, InputClock.InputSystem));
            InputFrameCompleted?.Invoke(ToSongTime(cutoffDsp));
        }
        public void RefreshAnchors()
        {
            double inputBefore = InputState.currentTime;
            double realtimeBefore = Time.realtimeSinceStartupAsDouble;
            double dsp = AudioSettings.dspTime;
            double realtimeAfter = Time.realtimeSinceStartupAsDouble;
            double inputAfter = InputState.currentTime;
            InputAnchorSeconds = (inputBefore + inputAfter) * 0.5;
            RealtimeAnchorSeconds = (realtimeBefore + realtimeAfter) * 0.5;
            DspAnchorSeconds = dsp;
            calibratedSession = clock.SessionId;
            HasCalibration = clock.IsActive;
        }
        public double ToDspTime(InputTimestamp timestamp)
        {
            if (!HasCalibration) throw new InvalidOperationException("No active audio clock calibration.");
            double anchor = timestamp.Clock == InputClock.InputSystem ? InputAnchorSeconds : RealtimeAnchorSeconds;
            return DspAnchorSeconds + (timestamp.Seconds - anchor);
        }
        private void OnBeat(InputTimestamp timestamp) { HandleInput(timestamp, false); }
        private void OnCapture(InputTimestamp timestamp) { HandleInput(timestamp, true); }
        private void HandleInput(InputTimestamp timestamp, bool capture)
        {
            if (!HasCalibration || !clock.IsActive || calibratedSession != clock.SessionId) return;
            double dsp = ToDspTime(timestamp);
            if (!clock.TryGetSongTime(dsp, out double rawSongTime)) return;
            double songTime = ToSongTime(dsp);
            int beat = Math.Max(0, Math.Min(clock.TotalBeats - 1,
                (int)Math.Round(songTime / clock.SecondsPerBeat, MidpointRounding.AwayFromZero)));
            double error = songTime - beat * clock.SecondsPerBeat;
            InputTimed?.Invoke(new TimedRhythmInput(capture, timestamp, dsp, songTime, beat, error, clock.SessionId));
        }
    }
}
