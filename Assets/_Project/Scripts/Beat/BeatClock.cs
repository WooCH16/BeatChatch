using UnityEngine;

namespace BeatCatch.Beat
{
    // Game clock on the audio DSP timeline (design §4.1). Pausing freezes the game clock by
    // remembering when the pause started and adding the paused span back on resume.
    public sealed class BeatClock
    {
        private double startDsp;
        private double pausedTotal;
        private double pauseStartDsp = -1;
        private bool running;

        public bool Running => running;
        public bool Paused => pauseStartDsp >= 0;

        public double Now
        {
            get
            {
                if (!running) return 0;
                double dsp = pauseStartDsp >= 0 ? pauseStartDsp : AudioSettings.dspTime;
                return dsp - startDsp - pausedTotal;
            }
        }

        public void Begin(double lead)
        {
            startDsp = AudioSettings.dspTime + lead;
            pausedTotal = 0;
            pauseStartDsp = -1;
            running = true;
        }

        public void Stop() { running = false; pauseStartDsp = -1; }

        public void Pause()
        {
            if (!running || Paused) return;
            pauseStartDsp = AudioSettings.dspTime;
        }

        public void Resume()
        {
            if (!Paused) return;
            pausedTotal += AudioSettings.dspTime - pauseStartDsp;
            pauseStartDsp = -1;
        }

        // DSP time at which game time `gameSec` happens, given the pauses so far.
        public double DspAt(double gameSec) => startDsp + pausedTotal + gameSec;
    }
}
