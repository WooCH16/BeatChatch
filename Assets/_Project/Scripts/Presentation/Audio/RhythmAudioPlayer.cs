using BeatCatch.Rhythm;
using UnityEngine;

namespace BeatCatch.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class RhythmAudioPlayer : MonoBehaviour
    {
        [SerializeField] private RhythmClock clock;
        [SerializeField] private AudioClip clip;
        [SerializeField, Min(0.1f)] private float scheduleLeadSeconds = 0.25f;
        private AudioSource source;
        private bool startRequested;
        private double pendingSongOffset;
        private double pendingMinimumLead;
        public bool KeepClockAfterAudio { get; set; }
        public string Status { get; private set; } = "STOPPED";
        public AudioClip Clip => clip;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.pitch = 1f;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
        }
        private void OnEnable()
        {
            source = GetComponent<AudioSource>();
            AudioSettings.OnAudioConfigurationChanged += OnAudioChanged;
        }
        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioChanged;
            StopPlayback();
        }
        private void OnAudioChanged(bool deviceChanged)
        {
            StopPlayback();
            Status = "AUDIO DEVICE CHANGED - PRESS START";
        }

        public void StartPlayback()
        { StartPlaybackFrom(0); }
        public void StartPlaybackFrom(double songOffset, double minimumLeadSeconds = 0)
        {
            StopPlayback();
            if (clip == null) { Status = "NO AUDIO CLIP"; return; }
            double duration = (double)clip.samples / clip.frequency;
            if (double.IsNaN(songOffset) || double.IsInfinity(songOffset) || songOffset < 0 || songOffset >= duration ||
                double.IsNaN(minimumLeadSeconds) || double.IsInfinity(minimumLeadSeconds) || minimumLeadSeconds < 0)
                throw new System.ArgumentOutOfRangeException(nameof(songOffset));
            pendingSongOffset = songOffset;
            pendingMinimumLead = minimumLeadSeconds;
            startRequested = true;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            TrySchedule();
        }
        private void TrySchedule()
        {
            if (!startRequested) return;
            if (clip.loadState == AudioDataLoadState.Failed)
            { startRequested = false; Status = "AUDIO LOAD FAILED"; return; }
            if (clip.loadState != AudioDataLoadState.Loaded) { Status = "LOADING"; return; }
            startRequested = false;
            double start = AudioSettings.dspTime + System.Math.Max(scheduleLeadSeconds, pendingMinimumLead);
            source.clip = clip;
            source.timeSamples = System.Math.Min(clip.samples - 1, (int)System.Math.Round(pendingSongOffset * clip.frequency));
            source.PlayScheduled(start);
            clock.Begin(start, (double)clip.samples / clip.frequency, pendingSongOffset);
            Status = "SCHEDULED";
        }
        private void Update()
        {
            TrySchedule();
            if (!clock.IsActive) return;
            Status = clock.IsScheduled ? "SCHEDULED" : "PLAYING";
            if (AudioSettings.dspTime >= clock.StartDspTime + clock.DurationSeconds)
            {
                if (KeepClockAfterAudio) Status = "AUDIO FINISHED / WAITING FOR X";
                else { StopPlayback(); Status = "FINISHED"; }
            }
        }
        public void StopPlayback()
        {
            startRequested = false;
            if (source != null) source.Stop();
            if (clock != null) clock.Stop();
            Status = "STOPPED";
        }
    }
}
