using System;
using BeatCatch.Input;
using BeatCatch.Audio;
using UnityEngine;

namespace BeatCatch.Rhythm
{
    // Adapter only: the pure session owns judging/scoring, the bridge owns clock conversion.
    public sealed class RhythmJudgementController : MonoBehaviour
    {
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmInputBridge input;
        [SerializeField] private RhythmAudioPlayer audioPlayer;
        public event Action<RhythmJudgementResult> Judged;
        public RhythmChart Chart { get; private set; }
        public RhythmJudgementSession Session { get; private set; }
        public RhythmBattleSession Battle { get; private set; }
        public event Action<CaptureResult> CaptureResolved;
        public event Action<int> RoundCleared;
        private int sessionId;
        private bool resuming;
        public string MonsterInstanceId { get; private set; } = "";
        public string MonsterDefinitionId { get; private set; } = "";
        public void BindEncounter(string instanceId, string definitionId)
        {
            if (clock.IsActive) throw new InvalidOperationException("Cannot change an active encounter.");
            if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(definitionId))
                throw new ArgumentException("Encounter IDs required.");
            MonsterInstanceId = instanceId;
            MonsterDefinitionId = definitionId;
            resuming = false;
        }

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
            if (Battle != null) { Battle.Resolved -= OnResolved; Battle.RoundCleared -= OnRoundCleared; }
        }
        private void BeginSession()
        {
            if (resuming)
            {
                resuming = false;
                sessionId = clock.SessionId;
                ConfigureInputTail();
                return;
            }
            if (Session != null) Session.Judged -= Forward;
            if (Battle != null) { Battle.Resolved -= OnResolved; Battle.RoundCleared -= OnRoundCleared; }
            Chart = RhythmChart.CreateDefault(clock.SecondsPerBeat);
            Battle = new RhythmBattleSession(Chart, clock.SecondsPerBeat, () => UnityEngine.Random.value,
                MonsterInstanceId, MonsterDefinitionId);
            Session = Battle.Judgement;
            Session.Judged += Forward;
            Battle.Resolved += OnResolved;
            Battle.RoundCleared += OnRoundCleared;
            sessionId = clock.SessionId;
            ConfigureInputTail();
        }
        private void ConfigureInputTail()
        {
            if (audioPlayer != null) audioPlayer.KeepClockAfterAudio = true;
            clock.AllowInputUntil(Chart.Cues[Chart.Cues.Length - 1].SongTime + RhythmCaptureAttempt.Window + input.UserOffsetSeconds);
        }
        private void OnInput(TimedRhythmInput value)
        {
            if (Battle == null || value.SessionId != sessionId) return;
            if (value.IsCapture) Battle.PressCapture(value.SongTime);
            else Battle.PressBeat(value.SongTime, value.Lane);
        }
        private void Forward(RhythmJudgementResult result) { Judged?.Invoke(result); }
        private void OnRoundCleared(int round) { RoundCleared?.Invoke(round); }
        private void Advance(double correctedSongTime)
        {
            if (clock.IsActive && Battle != null) Battle.Advance(correctedSongTime);
        }
        public bool Pause()
        {
            if (Battle == null || !clock.IsActive || !Battle.Pause(input.ToSongTime(AudioSettings.dspTime))) return false;
            if (audioPlayer != null) audioPlayer.StopPlayback(); else clock.Stop();
            return true;
        }
        public bool Resume()
        {
            if (Battle == null || !Battle.IsPaused || audioPlayer == null) return false;
            double restart = Battle.Resume();
            resuming = true;
            audioPlayer.StartPlaybackFrom(restart, Math.Abs(input.UserOffsetSeconds) + RhythmJudgementSession.GoodWindow + .05);
            return true;
        }
        private void OnResolved(CaptureResult result)
        {
            if (audioPlayer != null) audioPlayer.StopPlayback(); else clock.Stop();
            CaptureResolved?.Invoke(result);
        }
    }
}
