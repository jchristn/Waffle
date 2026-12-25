namespace Waffle.Subjects
{
    using System;

    /// <summary>
    /// Sampling settings sent with every request and recorded in the report. Null means the provider default.
    /// </summary>
    public class SamplingSettings
    {
        private double? _Temperature = null;
        private double? _TopP = null;
        private int? _MaxTokens = null;

        /// <summary>
        /// Temperature, 0 to 2.
        /// Minimum 0, maximum 2.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = Guard.Setting(value, 0, 2); }
        }

        /// <summary>
        /// Nucleus sampling, 0 to 1.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Maximum output tokens per response.
        /// Minimum 1.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Guard.Setting(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Reasoning effort (low, medium, high) where the provider supports it.
        /// </summary>
        public string? ReasoningEffort { get; set; }

        /// <summary>
        /// Sampling seed sent to providers that accept one.
        /// Any value is valid.
        /// </summary>
        public int? Seed { get; set; }
    }
}
