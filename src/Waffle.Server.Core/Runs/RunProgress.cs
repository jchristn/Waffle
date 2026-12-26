namespace Waffle.Server.Core.Runs
{
    using System;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Progress of a run, sent to the event clients.
    /// </summary>
    public sealed class RunProgress
    {
        private string _Phase = "running";
        private int _TotalTrials = 0;
        private int _CompletedTrials = 0;
        private int _ActiveTrials = 0;
        private int _Errors = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private decimal? _EstimatedCostUsd = null;
        private double _ElapsedMs = 0;
        private long _Measurements = 0;
        private long _TotalMeasurements = 0;
        private int _PackTrials = 0;
        private int _CompletedPackTrials = 0;
        private int _PassedPackTrials = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _PackRequests = 0;
        private long _PackInputTokens = 0;
        private long _PackOutputTokens = 0;
        private decimal? _PackCostUsd = null;

        /// <summary>
        /// <c>planning</c>, <c>running</c>, <c>judging</c>, <c>scoring</c>, <c>performance</c>, <c>packs</c> or <c>done</c>. Default <c>running</c>.
        /// </summary>
        public string Phase
        {
            get { return _Phase; }
            set { _Phase = value ?? "running"; }
        }

        /// <summary>
        /// Planned trials. Minimum 0. Default 0.
        /// </summary>
        public int TotalTrials
        {
            get { return _TotalTrials; }
            set { _TotalTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Trials that finished. Minimum 0. Default 0.
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Trials in progress. Minimum 0. Default 0.
        /// </summary>
        public int ActiveTrials
        {
            get { return _ActiveTrials; }
            set { _ActiveTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Trials that ended in an error. Minimum 0. Default 0.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Math.Max(value, 0); }
        }

        /// <summary>
        /// Input tokens. Minimum 0. Default 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Math.Max(value, 0); }
        }

        /// <summary>
        /// Output tokens. Minimum 0. Default 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Math.Max(value, 0); }
        }

        /// <summary>
        /// Requests. Minimum 0. Default 0.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Math.Max(value, 0); }
        }

        /// <summary>
        /// Retries. Minimum 0. Default 0.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Math.Max(value, 0); }
        }

        /// <summary>
        /// Requests to judges. Minimum 0. Default 0.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Math.Max(value, 0); }
        }

        /// <summary>
        /// Checks of the finished trials. Minimum 0. Default 0.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Math.Max(value, 0); }
        }

        /// <summary>
        /// Checks of the finished trials that passed. Minimum 0. Default 0.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Math.Max(value, 0); }
        }

        /// <summary>
        /// Cost in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = value < 0 ? 0 : value; }
        }

        /// <summary>
        /// Timed requests of the performance step that ended. Minimum 0. Default 0.
        /// </summary>
        public long Measurements
        {
            get { return _Measurements; }
            set { _Measurements = Math.Max(value, 0); }
        }

        /// <summary>
        /// Planned requests of the performance step, or 0 when it has not started. Minimum 0. Default 0.
        /// </summary>
        public long TotalMeasurements
        {
            get { return _TotalMeasurements; }
            set { _TotalMeasurements = Math.Max(value, 0); }
        }

        /// <summary>
        /// Planned trials of task packs. Minimum 0. Default 0.
        /// </summary>
        public int PackTrials
        {
            get { return _PackTrials; }
            set { _PackTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Trials of task packs that finished. Minimum 0. Default 0.
        /// </summary>
        public int CompletedPackTrials
        {
            get { return _CompletedPackTrials; }
            set { _CompletedPackTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Trials of task packs that passed. Minimum 0. Default 0.
        /// </summary>
        public int PassedPackTrials
        {
            get { return _PassedPackTrials; }
            set { _PassedPackTrials = Math.Max(value, 0); }
        }

        /// <summary>
        /// Input tokens of the judge, or null when none were measured. They are not among <see cref="InputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, or null when none were measured. They are not among <see cref="OutputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of <see cref="EstimatedCostUsd"/>. Minimum 0. Default null.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of task packs that the subject reported. They are not among <see cref="Requests"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackRequests
        {
            get { return _PackRequests; }
            set { _PackRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of task packs. They are not among <see cref="InputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackInputTokens
        {
            get { return _PackInputTokens; }
            set { _PackInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of task packs. They are not among <see cref="OutputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackOutputTokens
        {
            get { return _PackOutputTokens; }
            set { _PackOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of task packs in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? PackCostUsd
        {
            get { return _PackCostUsd; }
            set { _PackCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Milliseconds since the start. Minimum 0. Default 0.
        /// </summary>
        public double ElapsedMs
        {
            get { return _ElapsedMs; }
            set { _ElapsedMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// What is happening, or null.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Counters as a run has them stored.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>Progress.</returns>
        public static RunProgress From(Run run)
        {
            Require.NotNull(run, nameof(run));
            return new RunProgress
            {
                TotalTrials = run.TrialCount, CompletedTrials = run.CompletedTrials, Errors = run.ErrorCount, InputTokens = run.InputTokens, OutputTokens = run.OutputTokens,
                Requests = run.Requests, Retries = run.Retries, JudgeRequests = run.JudgeRequests, ChecksTotal = run.ChecksTotal, ChecksPassed = run.ChecksPassed, EstimatedCostUsd = run.EstimatedCostUsd,
                JudgeInputTokens = run.JudgeInputTokens, JudgeOutputTokens = run.JudgeOutputTokens, JudgeCostUsd = run.JudgeCostUsd, PackRequests = run.PackRequests, PackInputTokens = run.PackInputTokens, PackOutputTokens = run.PackOutputTokens, PackCostUsd = run.PackCostUsd,
                PackTrials = run.PackTrials, CompletedPackTrials = run.CompletedPackTrials, PassedPackTrials = run.PassedPackTrials
            };
        }

        /// <summary>
        /// Replace the counters of a run by these. Its planned trials stay as they are.
        /// </summary>
        /// <param name="run">Run.</param>
        public void CopyTo(Run run)
        {
            Require.NotNull(run, nameof(run));
            run.CompletedTrials = CompletedTrials;
            run.ErrorCount = Errors;
            run.InputTokens = InputTokens;
            run.OutputTokens = OutputTokens;
            run.Requests = Requests;
            run.Retries = Retries;
            run.JudgeRequests = JudgeRequests;
            run.ChecksTotal = ChecksTotal;
            run.ChecksPassed = ChecksPassed;
            run.EstimatedCostUsd = EstimatedCostUsd;
            run.JudgeInputTokens = JudgeInputTokens;
            run.JudgeOutputTokens = JudgeOutputTokens;
            run.JudgeCostUsd = JudgeCostUsd;
            run.PackRequests = PackRequests;
            run.PackInputTokens = PackInputTokens;
            run.PackOutputTokens = PackOutputTokens;
            run.PackCostUsd = PackCostUsd;
            CopyPacksTo(run);
        }

        /// <summary>
        /// Raise the usage of a run to that of this progress. Costs are left for the prices to say.
        /// </summary>
        /// <param name="run">Run.</param>
        internal void CopyAtLeastTo(Run run)
        {
            Require.NotNull(run, nameof(run));
            if (Requests + JudgeRequests + PackRequests < run.Requests + run.JudgeRequests + run.PackRequests) return;
            run.Requests = Math.Max(run.Requests, Requests);
            run.InputTokens = Math.Max(run.InputTokens, InputTokens);
            run.OutputTokens = Math.Max(run.OutputTokens, OutputTokens);
            run.EstimatedCostUsd = EstimatedCostUsd ?? run.EstimatedCostUsd;
            run.JudgeRequests = Math.Max(run.JudgeRequests, JudgeRequests);
            if (JudgeInputTokens != null) run.JudgeInputTokens = Math.Max(run.JudgeInputTokens ?? 0, JudgeInputTokens.Value);
            if (JudgeOutputTokens != null) run.JudgeOutputTokens = Math.Max(run.JudgeOutputTokens ?? 0, JudgeOutputTokens.Value);
            run.JudgeCostUsd = JudgeCostUsd;
        }

        /// <summary>
        /// Replace only the counters of task packs, which no report has. The planned trials of a run stay when these have none.
        /// </summary>
        /// <param name="run">Run.</param>
        internal void CopyPacksTo(Run run)
        {
            Require.NotNull(run, nameof(run));
            if (PackTrials < 1) return;
            run.PackTrials = PackTrials;
            run.CompletedPackTrials = CompletedPackTrials;
            run.PassedPackTrials = PassedPackTrials;
        }
    }
}
