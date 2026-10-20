using System;

namespace BeatCatch.Rhythm
{
    public enum CaptureStatus { Pending, Captured, Failed, Missed }

    public readonly struct CaptureResult
    {
        public CaptureStatus Status { get; }
        public double Gauge { get; }
        public double ChancePercent { get; }
        public string Message => Status == CaptureStatus.Missed ? "놓쳤습니다." :
            Status == CaptureStatus.Captured ? "포획에 성공했습니다!" :
            Status == CaptureStatus.Failed ? "포획에 실패했습니다." : "";
        public CaptureResult(CaptureStatus status, double gauge, double chance)
        { Status = status; Gauge = gauge; ChancePercent = chance; }
    }

    // One final X attempt. The battle owner must settle preceding Z misses before supplying gauge.
    public sealed class RhythmCaptureAttempt
    {
        public const double Window = .100;
        private const double Epsilon = 1e-9;
        private readonly double cueSongTime;
        private readonly Func<double> random;
        public event Action<CaptureResult> Resolved;
        public bool IsResolved { get; private set; }
        public int DrawCount { get; private set; }
        public CaptureResult Result { get; private set; }

        public RhythmCaptureAttempt(double cueSongTime, Func<double> random)
        {
            if (!RhythmChart.Finite(cueSongTime)) throw new ArgumentOutOfRangeException(nameof(cueSongTime));
            this.cueSongTime = cueSongTime;
            this.random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public bool TryPress(double correctedSongTime, double gauge)
        {
            if (IsResolved || !RhythmChart.Finite(correctedSongTime)) return false;
            Advance(correctedSongTime, gauge);
            if (IsResolved || Math.Abs(correctedSongTime - cueSongTime) > Window + Epsilon) return false;
            double chance = Chance(gauge);
            // Lock before calling either external RNG or observers, including at 0% and 100%.
            IsResolved = true;
            Result = new CaptureResult(CaptureStatus.Failed, gauge, chance);
            DrawCount++;
            double roll = random();
            if (!RhythmChart.Finite(roll) || roll < 0 || roll > 1)
                throw new InvalidOperationException("Random provider must return a value in [0, 1].");
            bool captured = chance >= 100 || roll < chance / 100;
            Result = new CaptureResult(captured ? CaptureStatus.Captured : CaptureStatus.Failed, gauge, chance);
            Resolved?.Invoke(Result);
            return true;
        }

        public void Advance(double correctedSongTime, double gauge)
        {
            if (IsResolved || !RhythmChart.Finite(correctedSongTime) || correctedSongTime - cueSongTime <= Window + Epsilon) return;
            double chance = Chance(gauge);
            IsResolved = true;
            Result = new CaptureResult(CaptureStatus.Missed, gauge, chance);
            Resolved?.Invoke(Result);
        }

        private static double Chance(double gauge)
        {
            if (!RhythmChart.Finite(gauge)) throw new ArgumentOutOfRangeException(nameof(gauge));
            return Math.Max(0, Math.Min(100, gauge));
        }
    }
}
