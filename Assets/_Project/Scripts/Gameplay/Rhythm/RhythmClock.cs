using System;
using UnityEngine;

namespace BeatCatch.Rhythm
{
    public sealed class RhythmClock : MonoBehaviour
    {
        [SerializeField] private double bpm = 128d;
        public event Action Started;
        public event Action Stopped;
        public double Bpm => bpm;
        public double SecondsPerBeat => 60d / bpm;
        public double StartDspTime { get; private set; }
        public double DurationSeconds { get; private set; }
        public double PlaybackStartDspTime { get; private set; }
        public double InputEndSongTime { get; private set; }
        public int SessionId { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsScheduled => IsActive && AudioSettings.dspTime < PlaybackStartDspTime;
        public int TotalBeats => Math.Max(1, (int)Math.Ceiling(DurationSeconds / SecondsPerBeat - 1e-9));
        private double stoppedElapsed;
        public double ElapsedSeconds => ElapsedAt(AudioSettings.dspTime);
        public double BeatPosition => ElapsedSeconds / SecondsPerBeat;
        public int CurrentBeatIndex => Math.Min(TotalBeats - 1, (int)Math.Floor(BeatPosition));

        public void Begin(double startDspTime, double durationSeconds, double songOffset = 0)
        {
            if (bpm <= 0 || double.IsNaN(bpm) || double.IsInfinity(bpm) || durationSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Positive BPM and duration required.");
            if (!RhythmChart.Finite(startDspTime) || !RhythmChart.Finite(durationSeconds) ||
                !RhythmChart.Finite(songOffset) || songOffset < 0 || songOffset >= durationSeconds)
                throw new ArgumentOutOfRangeException(nameof(songOffset));
            PlaybackStartDspTime = startDspTime;
            StartDspTime = startDspTime - songOffset;
            DurationSeconds = durationSeconds;
            InputEndSongTime = durationSeconds;
            stoppedElapsed = songOffset;
            SessionId++;
            IsActive = true;
            Started?.Invoke();
        }

        public double ElapsedAt(double dspTime) => IsActive
            ? Math.Max(0, Math.Min(DurationSeconds, dspTime - StartDspTime)) : stoppedElapsed;

        public double BeatDspTime(int beatIndex) => StartDspTime + beatIndex * SecondsPerBeat;

        public void AllowInputUntil(double rawSongTime)
        {
            if (!RhythmChart.Finite(rawSongTime)) throw new ArgumentOutOfRangeException(nameof(rawSongTime));
            InputEndSongTime = Math.Max(DurationSeconds, rawSongTime);
        }

        public bool TryGetSongTime(double dspTime, out double songTime)
        {
            songTime = dspTime - StartDspTime;
            return IsActive && songTime >= 0 && songTime <= InputEndSongTime + 1e-9;
        }

        public void Stop()
        {
            if (!IsActive) return;
            stoppedElapsed = ElapsedAt(AudioSettings.dspTime);
            IsActive = false;
            Stopped?.Invoke();
        }
        private void OnDisable() { Stop(); }
    }
}
