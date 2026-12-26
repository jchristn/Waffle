namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// Latency of a group of requests or trials.
    /// </summary>
    public class LatencyGroup
    {
        private string _Key = "";
        private string _Source = "";
        private long _Count = 0;
        private double? _MinimumMs = null;
        private double? _MedianMs = null;
        private double? _MeanMs = null;
        private double? _P95Ms = null;
        private double? _MaximumMs = null;

        /// <summary>
        /// Model.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// <c>attempts</c>: the time of each request. <c>trials</c>: the model time of each graded trial, waits inside Waffle left out. <c>reports</c>: the duration of trials of which only a report is known, waits included. Replays are left out.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? ""; }
        }

        /// <summary>
        /// Measurements.
        /// </summary>
        public long Count
        {
            get { return _Count; }
            set { _Count = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Minimum.
        /// </summary>
        public double? MinimumMs
        {
            get { return _MinimumMs; }
            set { _MinimumMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median.
        /// </summary>
        public double? MedianMs
        {
            get { return _MedianMs; }
            set { _MedianMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean.
        /// </summary>
        public double? MeanMs
        {
            get { return _MeanMs; }
            set { _MeanMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile. Null below 20 measurements.
        /// </summary>
        public double? P95Ms
        {
            get { return _P95Ms; }
            set { _P95Ms = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Maximum.
        /// </summary>
        public double? MaximumMs
        {
            get { return _MaximumMs; }
            set { _MaximumMs = Require.AtLeastZero(value); }
        }
    }
}
