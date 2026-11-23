using UnityEngine;

namespace BeatCatch.Beat
{
    // Beat audio: the game's call drum on beats 0-3 of each measure (scheduled on the DSP clock 0.3 s ahead),
    // the player's key drums, and the looping background groove (plus a fever layer), kept in step with the beat clock.
    [RequireComponent(typeof(AudioSource))]
    public sealed class BeatMetronome : MonoBehaviour
    {
        private const double Lookahead = 0.3;
        private const float MusicVolume = 0.7f;
        private const float FeverVolume = 0.8f;
        private AudioSource source;        // call drums and key drums
        private AudioSource feverCallSource;
        private AudioSource music;
        private AudioSource feverMusic;
        private AudioClip click;
        private AudioClip feverCall;
        private BeatClock clock;
        private float beatSec;
        private float offsetSec;
        private int nextBeat;
        private bool running;
        private float musicBeatSec;        // the beat length the music clips were built for

        private AudioClip[] drums;
        private AudioClip[] accentDrums;

        // In fever the call drum gets a slap on top and the fever music layer fades in.
        public bool Fever { get; set; }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            feverCallSource = MakeSource(false, 1f);
            music = MakeSource(true, MusicVolume);
            feverMusic = MakeSource(true, 0f);
            // The game's call: a full, low drum (two octaves layered), the same on all four beats.
            click = MakeCall(44100, false);
            feverCall = MakeCall(44100, true);
            // Left / up / right / down: dundun, djembe, balafon, kalimba (rising pitch, in the music's key),
            // and a dull thud for a rejected key.
            drums = new[]
            {
                BeatMusic.MakeKeySound(0, false), BeatMusic.MakeKeySound(1, false),
                BeatMusic.MakeKeySound(2, false), BeatMusic.MakeKeySound(3, false),
                MakeDrum(44100, 110f, 0.18f, 22f, 0.45f),
            };
            // A perfect key: the same instrument, louder, with a slap and a bell on top.
            accentDrums = new[]
            {
                BeatMusic.MakeKeySound(0, true), BeatMusic.MakeKeySound(1, true),
                BeatMusic.MakeKeySound(2, true), BeatMusic.MakeKeySound(3, true),
            };
        }

        private AudioSource MakeSource(bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = volume;
            return s;
        }

        // 0-3 = the left / up / right / down drum, 4 = the rejected-key thud. Plays at once, not on the metronome schedule.
        public void PlayDrum(int index, bool perfect = false)
        {
            if (source == null || drums == null) return;
            var set = perfect && index < accentDrums.Length ? accentDrums : drums;
            source.PlayOneShot(set[Mathf.Clamp(index, 0, set.Length - 1)]);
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
                float v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * decay);
                data[i] = Mathf.Clamp(v * volume, -1f, 1f);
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
            StartMusic();
        }

        public void Stop()
        {
            running = false;
            if (source != null) source.Stop();
            if (feverCallSource != null) feverCallSource.Stop();
            if (music != null) music.Stop();
            if (feverMusic != null) feverMusic.Stop();
        }

        // Starts the one-measure loops on the next beat, at that beat's place inside the measure, so a resume
        // (or a start in the lead-in, where beat indexes are negative) stays on the grid.
        private void StartMusic()
        {
            if (!Mathf.Approximately(musicBeatSec, beatSec) || music.clip == null)
            {
                music.clip = BeatMusic.MakeGroove(beatSec);
                feverMusic.clip = BeatMusic.MakeFever(beatSec);
                musicBeatSec = beatSec;
            }
            int beat = Mathf.CeilToInt((float)((clock.Now - offsetSec) / beatSec));
            double dspAt = clock.DspAt(offsetSec + beat * beatSec);
            if (dspAt < AudioSettings.dspTime + 0.05) { beat++; dspAt = clock.DspAt(offsetSec + beat * beatSec); }
            int pos = BeatLogic.MeasureBeat(beat) * BeatMusic.SamplesPerBeat(beatSec);
            foreach (var s in new[] { music, feverMusic })
            {
                s.Stop();
                s.timeSamples = pos;
                s.PlayScheduled(dspAt);
            }
            feverMusic.volume = Fever ? FeverVolume : 0f;
        }

        // Where the music is inside its measure loop, in beats (for checking it stays on the grid).
        public float MusicBeatPosition => music != null && music.clip != null
            ? music.timeSamples / (float)BeatMusic.SamplesPerBeat(beatSec) : -1f;

        private void Update()
        {
            if (!running || clock == null || !clock.Running || clock.Paused) return;
            feverMusic.volume = Mathf.MoveTowards(feverMusic.volume, Fever ? FeverVolume : 0f, Time.unscaledDeltaTime * 1.5f);
            double dspNow = AudioSettings.dspTime;
            while (true)
            {
                double gameTime = offsetSec + nextBeat * beatSec;
                double dspAt = clock.DspAt(gameTime);
                if (dspAt > dspNow + Lookahead) break;
                // Only the call beats sound; the player's turn has the lighter groove and their own drums.
                if (dspAt >= dspNow && BeatLogic.IsCallBeat(nextBeat))
                {
                    if (Fever) feverCallSource.PlayScheduled(dspAt);
                    else source.PlayScheduled(dspAt);
                }
                nextBeat++;
            }
        }

        private static AudioClip MakeCall(int rate, bool fever)
        {
            int n = Mathf.CeilToInt(rate * 0.3f);
            var data = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 12f);
                float low = Mathf.Sin(2f * Mathf.PI * 196f * (1f + 0.6f * Mathf.Exp(-t * 25f)) * t);
                float high = Mathf.Sin(2f * Mathf.PI * 392f * t);
                float v = (low * 0.6f + high * 0.25f) * env;
                if (fever) v += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f * Mathf.Exp(-t * 40f)
                                + Mathf.Sin(2f * Mathf.PI * 784f * t) * 0.15f * Mathf.Exp(-t * 20f);
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create(fever ? "BeatCallFever" : "BeatCall", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnEnable()
        {
            if (source != null && click != null) source.clip = click;
            if (feverCallSource != null && feverCall != null) feverCallSource.clip = feverCall;
        }
    }
}
