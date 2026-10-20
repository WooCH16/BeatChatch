using System;

namespace BeatCatch.Validation
{
    // Debug measurements only. These values do not change judgement or input calibration.
    public sealed class TimingMeasurementStats
    {
        public int Count { get; private set; }
        private double sumMilliseconds;
        private double absoluteSumMilliseconds;
        public double MeanMilliseconds => Count == 0 ? 0 : sumMilliseconds / Count;
        public double MeanAbsoluteMilliseconds => Count == 0 ? 0 : absoluteSumMilliseconds / Count;
        public double MaximumAbsoluteMilliseconds { get; private set; }

        public void Add(double errorSeconds)
        {
            if (double.IsNaN(errorSeconds) || double.IsInfinity(errorSeconds))
                throw new ArgumentOutOfRangeException(nameof(errorSeconds));
            double ms = errorSeconds * 1000;
            Count++;
            sumMilliseconds += ms;
            absoluteSumMilliseconds += Math.Abs(ms);
            MaximumAbsoluteMilliseconds = Math.Max(MaximumAbsoluteMilliseconds, Math.Abs(ms));
        }
        public void Clear()
        {
            Count = 0;
            sumMilliseconds = 0;
            absoluteSumMilliseconds = 0;
            MaximumAbsoluteMilliseconds = 0;
        }
    }
}
