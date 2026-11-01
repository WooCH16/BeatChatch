using System;
using System.Collections.Generic;
using BeatCatch.Input;
using BeatCatch.Rhythm;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BeatCatch.Audio
{
    // Presentation only. Music and signals share the same DSP origin; scoring remains in the battle session.
    public sealed class DemoSoundDirector : MonoBehaviour
    {
        [SerializeField] private RhythmClock clock;
        [SerializeField] private RhythmJudgementController judgement;
        [SerializeField] private GameInputReader input;
        [SerializeField] private AudioClip call, finalReady, captureSignal, inputSound, ui, success, failure, miss;
        [SerializeField, Range(0, 1)] private float signalVolume = .65f;
        [SerializeField, Range(0, 1)] private float feedbackVolume = .5f;
        private readonly AudioSource[] voices = new AudioSource[12];
        private readonly double[] voiceUntil = new double[12];
        private readonly List<Signal> signals = new List<Signal>();
        private readonly List<Button> buttons = new List<Button>();
        private AudioSource feedback;
        private int nextSignal;
        private GameObject selected;
        private double lastMiss = -1;
        public int ScheduledSignalCount { get; private set; }
        private readonly struct Signal
        {
            public readonly double Time;
            public readonly AudioClip Clip;
            public Signal(double time, AudioClip clip) { Time = time; Clip = clip; }
        }
        private AudioSource Voice(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0;
            source.dopplerLevel = 0; source.pitch = 1;
            return source;
        }
        private void Awake()
        {
            for (int i = 0; i < voices.Length; i++) voices[i] = Voice("SignalVoice" + i);
            feedback = Voice("FeedbackVoice");
        }
        private void OnEnable()
        {
            clock.Started += BeginSignals; clock.Stopped += ClockStopped;
            input.LaneRequested += InputFeedback;
            judgement.Judged += Judged; judgement.CaptureResolved += Resolved;
            if (clock.IsActive) BeginSignals();
        }
        private void Start()
        {
            // The menus build their static controls during Awake, including inactive screens.
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include))
            {
                if (button.name == "BeatInput" || button.name == "CaptureInput" || button.name == "LaneJInput") continue;
                buttons.Add(button); button.onClick.AddListener(UiFeedback);
            }
        }
        private void OnDisable()
        {
            if (clock != null) { clock.Started -= BeginSignals; clock.Stopped -= ClockStopped; }
            if (input != null) input.LaneRequested -= InputFeedback;
            if (judgement != null) { judgement.Judged -= Judged; judgement.CaptureResolved -= Resolved; }
            StopSignals();
            if (feedback != null) feedback.Stop();
        }
        private void OnDestroy()
        { foreach (var button in buttons) if (button != null) button.onClick.RemoveListener(UiFeedback); }
        private void BeginSignals()
        {
            StopSignals();
            var chart = RhythmChart.CreateDefault(clock.SecondsPerBeat);
            foreach (var cue in chart.Cues)
            {
                signals.Add(new Signal(cue.SongTime - 12 * clock.SecondsPerBeat, call));
                if (cue.IsCapture)
                {
                    signals.Add(new Signal(cue.SongTime - clock.SecondsPerBeat, finalReady));
                    signals.Add(new Signal(cue.SongTime, captureSignal));
                }
            }
            signals.Sort((a, b) => a.Time.CompareTo(b.Time));
            // Resume replays the current segment, so cues before the restarted song offset are skipped.
            double offset = clock.PlaybackStartDspTime - clock.StartDspTime;
            while (nextSignal < signals.Count && signals[nextSignal].Time < offset - 1e-7) nextSignal++;
            PumpSignals();
        }
        private void StopSignals()
        { ClearSignals(false); }
        private void ClockStopped()
        {
            // Resolution stops the music before CaptureResolved is raised. An accepted early X
            // must not cancel its already scheduled signal; pause still cancels every voice.
            ClearSignals(judgement != null && judgement.Battle != null && judgement.Battle.IsFinished);
        }
        private void ClearSignals(bool preserveCapture)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                if (preserveCapture && voices[i] != null && voices[i].clip == captureSignal && voiceUntil[i] > AudioSettings.dspTime)
                    continue;
                if (voices[i] != null) voices[i].Stop();
                voiceUntil[i] = 0;
            }
            signals.Clear(); nextSignal = 0; ScheduledSignalCount = 0;
        }
        private void Update()
        {
            if (clock.IsActive) PumpSignals();
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (current != selected)
            {
                if (selected != null && current != null && input.Mode == InputMode.UI) Play(ui, .25f);
                selected = current;
            }
        }
        private void PumpSignals()
        {
            double now = AudioSettings.dspTime;
            const double lookahead = .4;
            while (nextSignal < signals.Count && clock.StartDspTime + signals[nextSignal].Time <= now + lookahead)
            {
                var signal = signals[nextSignal++];
                double when = clock.StartDspTime + signal.Time;
                // Late frames do not produce a burst of stale Call cues.
                if (when < now + .005 || signal.Clip == null) continue;
                for (int i = 0; i < voices.Length; i++)
                    if (voiceUntil[i] <= now)
                    {
                        voices[i].clip = signal.Clip; voices[i].volume = signalVolume;
                        string species = judgement != null ? judgement.MonsterDefinitionId : "";
                        voices[i].pitch = signal.Clip == call ? (species == "mint" ? 1.2f : species == "crimson" ? .8f : 1f) : 1f;
                        voices[i].PlayScheduled(when);
                        voiceUntil[i] = when + (double)signal.Clip.samples / signal.Clip.frequency / voices[i].pitch;
                        ScheduledSignalCount++; break;
                    }
            }
        }
        private void Play(AudioClip clip, float volume)
        { if (isActiveAndEnabled && feedback != null && clip != null) feedback.PlayOneShot(clip, volume); }
        private void InputFeedback(int lane, InputTimestamp timestamp) { Play(inputSound, feedbackVolume * .5f); }
        public void UiFeedback() { Play(ui, feedbackVolume * .6f); }
        private void Judged(RhythmJudgementResult result)
        {
            if (result.Kind != RhythmResultKind.Miss || AudioSettings.dspTime - lastMiss < .08) return;
            lastMiss = AudioSettings.dspTime; Play(miss, feedbackVolume * .45f);
        }
        private void Resolved(CaptureResult result)
        { Play(result.Status == CaptureStatus.Captured ? success : failure, feedbackVolume); }
    }
}
