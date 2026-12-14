namespace Waffle.Subjects
{
    /// <summary>
    /// Sampling settings sent with every request and recorded in the report. Null means the provider default.
    /// </summary>
    public class SamplingSettings
    {
        /// <summary>
        /// Temperature, 0 to 2.
        /// </summary>
        public double? Temperature { get; set; }

        /// <summary>
        /// Nucleus sampling, 0 to 1.
        /// </summary>
        public double? TopP { get; set; }

        /// <summary>
        /// Maximum output tokens per response.
        /// </summary>
        public int? MaxTokens { get; set; }

        /// <summary>
        /// Reasoning effort (low, medium, high) where the provider supports it.
        /// </summary>
        public string? ReasoningEffort { get; set; }

        /// <summary>
        /// Sampling seed sent to providers that accept one.
        /// </summary>
        public int? Seed { get; set; }
    }
}
