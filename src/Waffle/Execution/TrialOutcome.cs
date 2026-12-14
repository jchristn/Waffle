namespace Waffle.Execution
{
    /// <summary>
    /// The raw outcome of running one trial, before grading.
    /// </summary>
    public class TrialOutcome
    {
        /// <summary>
        /// Transcript (partial when the trial errored).
        /// </summary>
        public TrialTranscript Transcript { get; set; } = new TrialTranscript();

        /// <summary>
        /// Counters.
        /// </summary>
        public TrialCounters Counters { get; set; } = new TrialCounters();

        /// <summary>
        /// Error message when the trial failed after retries, otherwise null. No secrets.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// True when the error was the subject saying the model does not support tool calling.
        /// </summary>
        public bool ToolsUnsupported { get; set; } = false;

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs { get; set; } = 0;
    }
}
