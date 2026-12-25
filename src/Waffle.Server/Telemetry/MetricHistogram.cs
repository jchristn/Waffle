namespace Waffle.Server.Telemetry
{
    using System;
    using Waffle.Server.Core;

    /// <summary>
    /// Counts of one histogram series. Not thread safe: its family locks.
    /// </summary>
    internal sealed class MetricHistogram
    {
        private readonly double[] _Bounds;

        /// <summary>
        /// Values in each bucket, not cumulative. The last one has no upper bound.
        /// </summary>
        internal long[] Counts { get; }

        /// <summary>
        /// Sum of the values.
        /// </summary>
        internal double Sum { get; private set; } = 0;

        internal MetricHistogram(double[] bounds)
        {
            _Bounds = Require.NotNull(bounds, nameof(bounds));
            Counts = new long[bounds.Length + 1];
        }

        internal void Record(double value)
        {
            // Not a number belongs to no bucket and would spoil the sum for good.
            if (Double.IsNaN(value)) return;
            int at = Array.BinarySearch(_Bounds, value);
            Counts[at < 0 ? ~at : at]++;
            Sum += value;
        }
    }
}
