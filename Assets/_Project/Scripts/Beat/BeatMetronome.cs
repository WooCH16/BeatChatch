using UnityEngine;

namespace BeatCatch.Beat
{
    // The game's call drum on beats 0-3 of each measure, scheduled on the DSP clock 0.3 s ahead.
    [RequireComponent(typeof(AudioSource))]
    public sealed class BeatMetronome : MonoBehaviour
    {
        private const double Lookahead = 0.3;
        private AudioSource source;
        private AudioClip click;
        private BeatClock clock;
        private float beatSec;
        private float offsetSec;
        private int nextBeat;
        private bool running;

        private AudioClip[] drums;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            // The game's call: a full, low drum (two octaves layered), the same on all four beats.
            click = MakeCall(44100);
            // Left / up / right / down drums (rising pitch) and a dull thud for a rejected key.
            drums = new[]
            {
                MakeDrum(44100, 262f, 0.22f, 14f, 0.7f), MakeDrum(44100, 330f, 0.22f, 14f, 0.7f),
                MakeDrum(44100, 392f, 0.22f, 14f, 0.7f), MakeDrum(44100, 523f, 0.22f, 14f, 0.7f),
                MakeDrum(44100, 110f, 0.18f, 22f, 0.45f),
            };
        }

        // 0-3 = the left / up / right / down drum, 4 = the rejected-key thud. Plays at once, not on the metronome schedule.
        public void PlayDrum(int index)
        {
            if (source == null || drums == null) return;
            source.PlayOneShot(drums[Mathf.Clamp(index, 0, drums.Length - 1)]);
        }

        // Sine with a quick downward pitch bend and a fast decay: reads as a drum hit.
        private static AudioClip MakeDrum(int rate, float freq, float seconds, float decay, float volume)
        {
            int n = Mathf.CeilToInt(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = freq * (1f + 0.6f * Mathf.Exp(-t * 25f));
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * decay) * volume;
            }
            var clip = AudioClip.Create("BeatDrum", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Begin(BeatClock gameClock, float beatSeconds, float offset)
        {
            clock = gameClock;
            beatSec = beatSeconds;
            offsetSec = offset;
            nextBeat = Mathf.CeilToInt((float)((clock.Now - offsetSec) / beatSec));
            running = true;
        }

        public void Stop()
        {
            running = false;
            if (source != null) source.Stop();
        }

        private void Update()
        {
            if (!running || clock == null || !clock.Running || clock.Paused) return;
            double dspNow = AudioSettings.dspTime;
            while (true)
            {
                double gameTime = offsetSec + nextBeat * beatSec;
                double dspAt = clock.DspAt(gameTime);
                if (dspAt > dspNow + Lookahead) break;
                // Only the call beats sound; the player's turn is silent apart from their own drums.
                if (dspAt >= dspNow && BeatLogic.IsCallBeat(nextBeat)) source.PlayScheduled(dspAt);
                nextBeat++;
            }
        }

        private static AudioClip MakeCall(int rate)
        {
            int n = Mathf.CeilToInt(rate * 0.3f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 12f);
                float low = Mathf.Sin(2f * Mathf.PI * 196f * (1f + 0.6f * Mathf.Exp(-t * 25f)) * t);
                float high = Mathf.Sin(2f * Mathf.PI * 392f * t);
                data[i] = (low * 0.6f + high * 0.25f) * env;
            }
            var clip = AudioClip.Create("BeatCall", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnEnable()
        {
            if (source != null && click != null) source.clip = click;
        }
    }
}
