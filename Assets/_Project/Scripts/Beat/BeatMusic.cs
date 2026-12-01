using System;
using UnityEngine;

namespace BeatCatch.Beat
{
    // Generated background music: a West African style percussion groove (12/8 feel, three pulses per beat) with a
    // bell pattern, shaker, bass drum, djembe tones and slaps, and a short kalimba hook. One clip is exactly one
    // measure (8 beats) long, so it loops in step with the beat clock. The call half (beats 0-3) is the full groove;
    // the input half (beats 4-7) is lighter so the player's own drums stand out. The fever clip is an extra layer.
    public static class BeatMusic
    {
        public const int Rate = 44100;
        private const int PulsesPerBeat = 3;
        private const int PulsesPerHalf = 12;   // four beats

        public static int SamplesPerBeat(float beatSec) => Mathf.RoundToInt(beatSec * Rate);

        // The player's key sounds: left / up / right / down rise in pitch, each on its own instrument and on a note
        // of the music's A minor pentatonic, so any key order sounds in tune with the groove.
        private static readonly float[] KeyNotes = { 110f, 220f, 392f, 659.25f };   // A2, A3, G4, E5

        public static float KeyNoteHz(int index) => KeyNotes[Mathf.Clamp(index, 0, KeyNotes.Length - 1)];

        // 0 = dundun (bass drum), 1 = djembe tone, 2 = balafon (wooden xylophone), 3 = kalimba.
        // A perfect key is louder and gets a djembe slap and a bell on top.
        public static AudioClip MakeKeySound(int index, bool perfect)
        {
            var buf = new float[Mathf.CeilToInt(0.65f * Rate)];
            var rng = new System.Random(31 + index);
            float f = KeyNoteHz(index);
            switch (index)
            {
                case 0: Add(buf, 0, 0.45f, t => (Mathf.Sin(Bend(t, f, 0.5f, 28f)) * Mathf.Exp(-t * 9f)
                                                 + Noise(rng) * 0.15f * Mathf.Exp(-t * 60f))); break;
                case 1: Add(buf, 0, 0.3f, t => Mathf.Sin(Bend(t, f, 0.25f, 40f)) * Mathf.Exp(-t * 13f)
                                               + Noise(rng) * 0.25f * Mathf.Exp(-t * 45f)); break;
                case 2: Balafon(buf, 0, rng, f, 1f); break;
                default: Kalimba(buf, 0, f, 1f); break;
            }
            if (perfect)
            {
                Slap(buf, 0, rng, 0.6f);
                Bell(buf, 0, 0.35f);
            }
            return ToClip(perfect ? "KeyPerfect" + index : "Key" + index, buf, perfect ? 0.95f : 0.7f);
        }

        public static AudioClip MakeGroove(float beatSec)
        {
            int spb = SamplesPerBeat(beatSec);
            var buf = new float[spb * BeatLogic.MeasureBeats];
            var rng = new System.Random(11);
            int pulse = spb / PulsesPerBeat;

            int[] bell = { 0, 2, 4, 5, 7, 9, 11 };              // the standard 12-pulse bell pattern
            float[] hookA = { 440f, 0, 523.25f, 659.25f, 0, 587.33f, 523.25f, 0, 440f, 392f, 0, 440f };
            float[] hookB = { 659.25f, 0, 0, 587.33f, 0, 0, 523.25f, 0, 0, 440f, 0, 0 };

            for (int half = 0; half < 2; half++)
            {
                bool call = half == 0;
                int baseS = half * PulsesPerHalf * pulse;
                for (int p = 0; p < PulsesPerHalf; p++)
                {
                    int s = baseS + p * pulse;
                    if (Array.IndexOf(bell, p) >= 0) Bell(buf, s, call ? 0.16f : 0.13f);
                    Shaker(buf, s, rng, p % PulsesPerBeat == 0 ? 0.08f : 0.04f);
                    if (call)
                    {
                        if (p == 0 || p == 7 || p == 9) Bass(buf, s, 0.9f);
                        if (p == 3 || p == 4 || p == 8 || p == 10) Tone(buf, s, rng, 0.42f);
                        if (p == 2 || p == 5 || p == 11) Slap(buf, s, rng, 0.32f);
                        if (hookA[p] > 0) Kalimba(buf, s, hookA[p], 0.22f);
                    }
                    else
                    {
                        if (p == 0 || p == 6) Bass(buf, s, 0.55f);
                        if (p == 4 || p == 10) Tone(buf, s, rng, 0.25f);
                        if (hookB[p] > 0) Kalimba(buf, s, hookB[p], 0.12f);
                    }
                }
            }
            return ToClip("BeatGroove", buf, 0.45f);
        }

        // Fever: running djembe tones on every pulse, a talking drum glide and the hook an octave up.
        public static AudioClip MakeFever(float beatSec)
        {
            int spb = SamplesPerBeat(beatSec);
            var buf = new float[spb * BeatLogic.MeasureBeats];
            var rng = new System.Random(23);
            int pulse = spb / PulsesPerBeat;
            float[] hook = { 880f, 0, 1046.5f, 1318.5f, 0, 1174.7f, 1046.5f, 0, 880f, 784f, 0, 880f };

            for (int i = 0; i < PulsesPerHalf * 2; i++)
            {
                int s = i * pulse;
                int p = i % PulsesPerHalf;
                Tone(buf, s, rng, p % PulsesPerBeat == 0 ? 0.32f : 0.18f);
                Shaker(buf, s + pulse / 2, rng, 0.05f);
                if (p == 1 || p == 4 || p == 7 || p == 10) TalkingDrum(buf, s, 0.38f);
                if (hook[p] > 0) Kalimba(buf, s, hook[p], i < PulsesPerHalf ? 0.16f : 0.1f);
            }
            return ToClip("BeatFever", buf, 0.35f);
        }

        // ---------- Instruments. Each writes into the loop and wraps around its end, so the loop has no seam. ----------

        private static void Add(float[] buf, int start, float seconds, Func<float, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            for (int i = 0; i < n; i++)
                buf[(start + i) % buf.Length] += wave(i / (float)Rate);
        }

        private static float Bend(float t, float f0, float amount, float speed) =>
            2f * Mathf.PI * (f0 * t + f0 * amount * (1f - Mathf.Exp(-t * speed)) / speed);

        private static void Bass(float[] buf, int s, float vol) =>
            Add(buf, s, 0.45f, t => Mathf.Sin(Bend(t, 62f, 0.9f, 30f)) * Mathf.Exp(-t * 7f) * vol);

        private static void Tone(float[] buf, int s, System.Random rng, float vol) =>
            Add(buf, s, 0.25f, t => (Mathf.Sin(Bend(t, 215f, 0.3f, 40f)) * Mathf.Exp(-t * 14f)
                                      + Noise(rng) * 0.2f * Mathf.Exp(-t * 45f)) * vol);

        private static void Slap(float[] buf, int s, System.Random rng, float vol) =>
            Add(buf, s, 0.15f, t => (Noise(rng) * Mathf.Exp(-t * 38f) + Mathf.Sin(2f * Mathf.PI * 470f * t) * 0.35f * Mathf.Exp(-t * 30f)) * vol);

        private static void Bell(float[] buf, int s, float vol) =>
            Add(buf, s, 0.25f, t => (Mathf.Sin(2f * Mathf.PI * 1320f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 2005f * t)) * Mathf.Exp(-t * 18f) * vol);

        private static void Shaker(float[] buf, int s, System.Random rng, float vol)
        {
            float prev = 0f;
            Add(buf, s, 0.07f, t =>
            {
                float n = Noise(rng);
                float hp = n - prev;   // crude high-pass: a hiss, not a thump
                prev = n;
                return hp * 0.5f * Mathf.Exp(-t * 60f) * Mathf.Min(1f, t * 400f) * vol;
            });
        }

        private static void Kalimba(float[] buf, int s, float f, float vol) =>
            Add(buf, s, 0.6f, t => (Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t) * Mathf.Exp(-t * 12f))
                                   * Mathf.Exp(-t * 4.5f) * Mathf.Min(1f, t * 300f) * vol);

        // Wooden bar: the note, its bright 4x overtone that dies fast, a mallet click and a little gourd buzz.
        private static void Balafon(float[] buf, int s, System.Random rng, float f, float vol) =>
            Add(buf, s, 0.45f, t => (Mathf.Sin(2f * Mathf.PI * f * t) * (1f + 0.15f * Noise(rng))
                                      + 0.5f * Mathf.Sin(2f * Mathf.PI * 4f * f * t) * Mathf.Exp(-t * 35f)
                                      + Noise(rng) * 0.2f * Mathf.Exp(-t * 90f))
                                     * Mathf.Exp(-t * 9f) * vol);

        private static void TalkingDrum(float[] buf, int s, float vol) =>
            Add(buf, s, 0.3f, t => Mathf.Sin(2f * Mathf.PI * (180f * t + 120f * t * t / 0.3f)) * Mathf.Exp(-t * 8f) * vol);

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        // Normalise to `peak` so the layers never clip and stay under the call drum and the key drums.
        private static AudioClip ToClip(string name, float[] buf, float peak)
        {
            float max = 0f;
            foreach (float v in buf) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 0f)
                for (int i = 0; i < buf.Length; i++) buf[i] *= peak / max;
            var clip = AudioClip.Create(name, buf.Length, 1, Rate, false);
            clip.SetData(buf, 0);
            return clip;
        }
    }
}
