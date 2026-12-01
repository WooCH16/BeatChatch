using System;

namespace BeatCatch.Beat
{
    // The monster holds its ground; the player is the one pushed back. Every two input turns (two measures) of a
    // battle, and on every successful defend, the player owes a step back that is walked off over a few frames.
    // Pure logic: the controller asks for the metres to walk each frame and moves the transform itself.
    public sealed class BeatRetreat
    {
        public const float StepM = 1f;          // half a cell (1 cell = 2 m)
        public const int EveryMeasures = 2;     // one push per two input turns

        private const int NotScheduled = int.MaxValue;
        private readonly float speedMps;
        private int nextBeat = NotScheduled;

        public BeatRetreat(float speedMps) => this.speedMps = speedMps;

        public float PendingM { get; private set; }
        public bool Moving => PendingM > 0f;
        public bool Scheduled => nextBeat != NotScheduled;

        // Starts the push schedule for a battle that began on `beatIndex`. Pushes land on the monster's hit beats (the
        // first beat of odd measures), so a push and a monster blow always share a beat; the first one waits at least
        // one whole measure, so the player always gets a full input turn first.
        public void Begin(int beatIndex)
        {
            nextBeat = BeatLogic.NextMeasureStart(beatIndex) + (EveryMeasures - 1) * BeatLogic.MeasureBeats;
            if ((BeatLogic.MeasureIndex(nextBeat) & 1) == 0) nextBeat += BeatLogic.MeasureBeats;
        }

        // True when a scheduled push fired on this beat. A blocked slot (monster down, ball in flight) is skipped,
        // and slots missed by a late frame collapse into one push.
        public bool TickSchedule(int beatIndex, bool blocked)
        {
            if (!Scheduled || beatIndex < nextBeat) return false;
            int period = EveryMeasures * BeatLogic.MeasureBeats;
            nextBeat += ((beatIndex - nextBeat) / period + 1) * period;
            if (blocked) return false;
            Push(StepM);
            return true;
        }

        public void Push(float metres) => PendingM += metres;

        // Metres to walk back this frame.
        public float Step(float dt)
        {
            float d = Math.Min(PendingM, speedMps * dt);
            PendingM -= d;
            return d;
        }

        public void Reset()
        {
            nextBeat = NotScheduled;
            PendingM = 0f;
        }
    }
}
