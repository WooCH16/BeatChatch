using System;
using BeatCatch.Input;
using UnityEngine;

namespace BeatCatch.Rhythm
{
    // Adapter only: the pure session owns judging/scoring, the bridge owns clock conversion.
    public sealed class RhythmJudgementController : MonoBehaviour
    {
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmInputBridge input;
        public event Action<RhythmJudgementResult> Judged;
        public RhythmChart Chart { get; private set; }
        public RhythmJudgementSession Session { get; private set; }
        private int sessionId;

        private void OnEnable()
        {
            clock.Started += BeginSession;
            input.InputTimed += OnInput;
            input.InputFrameCompleted += Advance;
            if (clock.IsActive) BeginSession();
        }
        private void OnDisable()
        {
            if (clock != null) clock.Started -= BeginSession;
            if (input != null) { input.InputTimed -= OnInput; input.InputFrameCompleted -= Advance; }
            if (Session != null) Session.Judged -= Forward;
        }
        private void BeginSession()
        {
            if (Session != null) Session.Judged -= Forward;
            Chart = RhythmChart.CreateDefault(clock.SecondsPerBeat);
            Session = new RhythmJudgementSession(Chart);
            Session.Judged += Forward;
            sessionId = clock.SessionId;
        }
        private void OnInput(TimedRhythmInput value)
        {
            if (Session == null || value.SessionId != sessionId || value.IsCapture) return;
            Session.Press(value.SongTime);
        }
        private void Forward(RhythmJudgementResult result) { Judged?.Invoke(result); }
        private void Advance(double correctedSongTime)
        {
            if (clock.IsActive && Session != null)
                Session.Advance(correctedSongTime);
        }
    }
}
