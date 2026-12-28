namespace Waffle.Execution
{
    /// <summary>
    /// The raw outcome of running one trial, before grading.
    /// </summary>
    public class TrialOutcome
    {
        private TrialTranscript _Transcript = new TrialTranscript();
        private TrialCounters _Counters = new TrialCounters();
        private long _DurationMs = 0;

        /// <summary>
        /// Transcript (partial when the trial errored).
        /// </summary>
        public TrialTranscript Transcript
        {
            get { return _Transcript; }
            set { _Transcript = value ?? new TrialTranscript(); }
        }

        /// <summary>
        /// Counters.
        /// </summary>
        public TrialCounters Counters
        {
            get { return _Counters; }
            set { _Counters = value ?? new TrialCounters(); }
        }

        /// <summary>
        /// Error message when the trial failed after retries, otherwise null. No secrets.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// What shows that the endpoint read only a part of a prompt, or null. The conversation stopped there.
        /// </summary>
        public string? PromptCut { get; set; } = null;

        /// <summary>
        /// True when the error was the subject saying the model does not support tool calling.
        /// </summary>
        public bool ToolsUnsupported { get; set; } = false;

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }
    }
}
