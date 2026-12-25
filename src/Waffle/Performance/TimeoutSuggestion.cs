namespace Waffle.Performance
{
    /// <summary>
    /// Suggested timeouts with the measurements and settings that produced them.
    /// </summary>
    public class TimeoutSuggestion
    {
        private int? _RequestSeconds = null;
        private int? _InactivitySeconds = null;
        private int? _StallSeconds = null;
        private double? _SlowestFirstOutputMs = null;
        private double? _LowestOutputTokensPerSecond = null;
        private int _Samples = 0;
        private TimeoutSuggestionSettings _Settings = new TimeoutSuggestionSettings();

        /// <summary>
        /// Longest a whole request should be allowed to take, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int? RequestSeconds
        {
            get { return _RequestSeconds; }
            set { _RequestSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Longest silence to accept from a stream, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int? InactivitySeconds
        {
            get { return _InactivitySeconds; }
            set { _InactivitySeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Silence after which work that uses the model should be treated as stuck, or null. Minimum 0; a lower number
        /// becomes 0.
        /// </summary>
        public int? StallSeconds
        {
            get { return _StallSeconds; }
            set { _StallSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input: the slowest first output, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? SlowestFirstOutputMs
        {
            get { return _SlowestFirstOutputMs; }
            set { _SlowestFirstOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether a response without a first-output time was counted with its total time.
        /// </summary>
        public bool FirstOutputFromTotal { get; set; } = false;

        /// <summary>
        /// Input: the lowest output rate, or null when it is not known. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? LowestOutputTokensPerSecond
        {
            get { return _LowestOutputTokensPerSecond; }
            set { _LowestOutputTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the output rate rests on an estimated token count.
        /// </summary>
        public bool RateEstimated { get; set; } = false;

        /// <summary>
        /// Input: samples considered. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Samples
        {
            get { return _Samples; }
            set { _Samples = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input: multipliers and bounds.
        /// Not null.
        /// </summary>
        public TimeoutSuggestionSettings Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Why there is no suggestion, or null.
        /// </summary>
        public string? Reason { get; set; }
    }
}
