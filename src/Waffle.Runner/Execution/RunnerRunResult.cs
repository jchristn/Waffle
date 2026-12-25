namespace Waffle.Runner.Execution
{
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// How an attempt ended when it was not stopped from outside.
    /// </summary>
    public class RunnerRunResult
    {
        private RunnerRunOutcomeEnum _Outcome = RunnerRunOutcomeEnum.Completed;
        private string? _Code = null;

        /// <summary>
        /// Outcome.
        /// Default Completed.
        /// </summary>
        public RunnerRunOutcomeEnum Outcome
        {
            get { return _Outcome; }
            set { _Outcome = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Error code, or null.
        /// </summary>
        public string? Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Reason, or null.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// The report, whole or partial, or null.
        /// </summary>
        public EvaluationReport? Report { get; set; }

        /// <summary>
        /// The results of task packs, or null.
        /// </summary>
        public PackEvaluation? Packs { get; set; }
    }
}
