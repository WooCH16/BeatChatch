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
        public int SessionId { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsScheduled => IsActive && AudioSettings.dspTime < StartDspTime;
        public int TotalBeats => Math.Max(1, (int)Math.Ceiling(DurationSeconds / SecondsPerBeat - 1e-9));
        private double stoppedElapsed;
        public double ElapsedSeconds => ElapsedAt(AudioSettings.dspTime);
        public double BeatPosition => ElapsedSeconds / SecondsPerBeat;
        public int CurrentBeatIndex => Math.Min(TotalBeats - 1, (int)Math.Floor(BeatPosition));

        public void Begin(double startDspTime, double durationSeconds)
        {
            if (bpm <= 0 || double.IsNaN(bpm) || double.IsInfinity(bpm) || durationSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Positive BPM and duration required.");
            StartDspTime = startDspTime;
            DurationSeconds = durationSeconds;
            stoppedElapsed = 0;
            SessionId++;
            IsActive = true;
            Started?.Invoke();
        }

        public double ElapsedAt(double dspTime) => IsActive
            ? Math.Max(0, Math.Min(DurationSeconds, dspTime - StartDspTime)) : stoppedElapsed;

        public double BeatDspTime(int beatIndex) => StartDspTime + beatIndex * SecondsPerBeat;

        public bool TryGetSongTime(double dspTime, out double songTime)
        {
            songTime = dspTime - StartDspTime;
            return IsActive && songTime >= 0 && songTime < DurationSeconds;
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
