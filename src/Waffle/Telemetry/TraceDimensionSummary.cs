namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// One dimension in a trace.
    /// </summary>
    public class TraceDimensionSummary
    {
        private string _Dimension = "";
        private long _Cases = 0;
        private long _Trials = 0;
        private long _Passed = 0;
        private long _Failed = 0;
        private long _Errors = 0;
        private double _DurationMs = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;

        /// <summary>
        /// Dimension. Default empty. Null becomes empty.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Cases. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that passed. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Passed
        {
            get { return _Passed; }
            set { _Passed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that failed. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Failed
        {
            get { return _Failed; }
            set { _Failed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended with an error, a timeout or a cancellation, or that were interrupted. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration of the trials together in milliseconds. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Double.IsFinite(value) && value > 0 ? value : 0; }
        }

        /// <summary>
        /// Input tokens. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }
    }
}
