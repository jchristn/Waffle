namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Reporting;

    /// <summary>
    /// What a performance request will do, worked out without sending anything.
    /// </summary>
    public class PerformancePlan
    {
        private Dictionary<string, ResolvedSettings> _Probes = new Dictionary<string, ResolvedSettings>(StringComparer.Ordinal);
        private List<PlannedWorkload> _Workloads = new List<PlannedWorkload>();
        private ResolvedSettings _StepSettings = new ResolvedSettings();
        private decimal? _EstimatedCostUsd = null;
        private List<ReportMessage> _Warnings = new List<ReportMessage>();

        /// <summary>
        /// Settings by probe, for the probes that will run.
        /// Not null.
        /// </summary>
        public Dictionary<string, ResolvedSettings> Probes
        {
            get { return _Probes; }
            set { _Probes = Guard.NotNull(value); }
        }

        /// <summary>
        /// Settings of the step, which hold its time and usage limits.
        /// Not null.
        /// </summary>
        public ResolvedSettings StepSettings
        {
            get { return _StepSettings; }
            set { _StepSettings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Workloads in the order they run. The context-window probe has none.
        /// Not null, contains no null.
        /// </summary>
        public List<PlannedWorkload> Workloads
        {
            get { return _Workloads; }
            set { _Workloads = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Requests without retries, warm-up included.
        /// </summary>
        public long Requests
        {
            get { return Workloads.Sum(w => w.Requests); }
        }

        /// <summary>
        /// Input tokens aimed for in total.
        /// </summary>
        public long EstimatedInputTokens
        {
            get { return Workloads.Sum(w => w.Requests * w.InputTokens); }
        }

        /// <summary>
        /// Output tokens asked for in total.
        /// </summary>
        public long EstimatedOutputTokens
        {
            get { return Workloads.Sum(w => w.Requests * w.OutputTokens); }
        }

        /// <summary>
        /// Estimated cost in US dollars, or null without prices. Minimum 0; a lower number becomes 0.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Warnings, such as an estimate near or above a limit of the step, with codes and values. The estimate has no retries.
        /// Not null, contains no null.
        /// </summary>
        public List<ReportMessage> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Guard.NoNulls(value); }
        }
    }
}
