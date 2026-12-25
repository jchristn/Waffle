namespace Waffle.Scoring
{
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Reporting;

    /// <summary>
    /// Input to the scorer: graded cases and the settings.
    /// </summary>
    public class ScoringInput
    {
        private List<CaseResult> _Cases = new List<CaseResult>();
        private Dictionary<string, CaseInstance> _Instances = new Dictionary<string, CaseInstance>();
        private ScoringSettings _Settings = new ScoringSettings();
        private double? _JudgeKappa = null;

        /// <summary>
        /// Case results (graded, not applicable and not run).
        /// </summary>
        public List<CaseResult> Cases
        {
            get { return _Cases; }
            set { _Cases = value ?? new List<CaseResult>(); }
        }

        /// <summary>
        /// Case instances by case id, for curve and grid parameters. May be empty.
        /// </summary>
        public Dictionary<string, CaseInstance> Instances
        {
            get { return _Instances; }
            set { _Instances = value ?? new Dictionary<string, CaseInstance>(); }
        }

        /// <summary>
        /// Thresholds.
        /// </summary>
        public ScoringSettings Settings
        {
            get { return _Settings; }
            set { _Settings = value ?? new ScoringSettings(); }
        }

        /// <summary>
        /// Bootstrap seed.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// True when a judge graded rubric checks.
        /// </summary>
        public bool JudgeConfigured { get; set; } = false;

        /// <summary>
        /// Kappa of the judge from a calibration file, or null when uncalibrated.
        /// </summary>
        public double? JudgeKappa
        {
            get { return _JudgeKappa; }
            set { _JudgeKappa = Guard.Signed(value); }
        }
    }
}
