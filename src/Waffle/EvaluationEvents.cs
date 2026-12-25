namespace Waffle
{
    using System;
    using Waffle.Execution;

    /// <summary>
    /// Callbacks raised during a run, on the thread that ran the trial. Handlers must be quick and thread safe.
    /// Exceptions thrown by handlers are caught and ignored.
    /// </summary>
    public class EvaluationEvents
    {
        /// <summary>
        /// Raised when a trial starts.
        /// </summary>
        public Action<TrialEvent>? TrialStarted { get; set; } = null;

        /// <summary>
        /// Raised when a trial has been graded.
        /// </summary>
        public Action<TrialEvent>? TrialGraded { get; set; } = null;

        /// <summary>
        /// Raised when a request is retried after a transient error.
        /// </summary>
        public Action<TrialEvent>? Retry { get; set; } = null;

        /// <summary>
        /// Raised when a trial errors after its retries.
        /// </summary>
        public Action<TrialEvent>? Error { get; set; } = null;

        /// <summary>
        /// Called once for each trial that got a place, after grading, with the timing of every subject and judge attempt. Null
        /// (the default) for none. Exceptions are ignored.
        /// </summary>
        public Action<TrialMeasurement>? TrialMeasured { get; set; } = null;
    }
}
