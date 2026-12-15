namespace Waffle
{
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// What a run would do: the cases and an estimate. Used by dry runs and by stub models in tests.
    /// </summary>
    public class EvaluationPlan
    {
        /// <summary>
        /// Seed in effect.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Dimensions selected.
        /// </summary>
        public List<string> Dimensions { get; set; } = new List<string>();

        /// <summary>
        /// Cases.
        /// </summary>
        public List<PlannedCase> Cases { get; set; } = new List<PlannedCase>();

        /// <summary>
        /// Suites used.
        /// </summary>
        public List<SuiteInfo> Suites { get; set; } = new List<SuiteInfo>();

        /// <summary>
        /// Applicable cases.
        /// </summary>
        public int ApplicableCases { get; set; } = 0;

        /// <summary>
        /// Trials that would run.
        /// </summary>
        public int Trials { get; set; } = 0;

        /// <summary>
        /// Estimated requests (one per turn, more for tool loops).
        /// </summary>
        public long EstimatedRequests { get; set; } = 0;

        /// <summary>
        /// Estimated input tokens.
        /// </summary>
        public long EstimatedInputTokens { get; set; } = 0;

        /// <summary>
        /// Estimated output tokens.
        /// </summary>
        public long EstimatedOutputTokens { get; set; } = 0;

        /// <summary>
        /// Estimated cost, when prices were given.
        /// </summary>
        public decimal? EstimatedCostUsd { get; set; }

        /// <summary>
        /// Notes about the plan, for example a dimension whose templates could not reach the case target.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();
    }
}
