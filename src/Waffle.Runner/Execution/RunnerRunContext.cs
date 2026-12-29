namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hosting;
    using Waffle.Performance;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Everything an executor needs for one attempt of a run. The policy has been applied to all of it.
    /// </summary>
    public class RunnerRunContext
    {
        private RunnerRunOffer _Offer = new RunnerRunOffer();
        private SubjectSpec _Subject = new SubjectSpec();
        private RunnerRunLimits _Limits = new RunnerRunLimits();
        private int _Attempt = 1;
        private string _WorkFolder = "";
        private RunnerPauseGate _Gate = new RunnerPauseGate();
        private IConcurrencyLimiter _Limiter = new HostConcurrencyLimiter(16, 16);
        private Func<string, string?> _Environment = n => null;
        private RunnerSecrets _Secrets = new RunnerSecrets();
        private List<SuiteDocument> _SuiteFiles = new List<SuiteDocument>();
        private List<RunnerPackRule> _Packs = new List<RunnerPackRule>();

        /// <summary>
        /// The offer. Use Subject and Judge below instead of the ones in it.
        /// Not null.
        /// </summary>
        public RunnerRunOffer Offer
        {
            get { return _Offer; }
            set { _Offer = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// The model under test, built from the policy.
        /// Not null.
        /// </summary>
        public SubjectSpec Subject
        {
            get { return _Subject; }
            set { _Subject = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// The judge, or null.
        /// </summary>
        public SubjectSpec? Judge { get; set; }

        /// <summary>
        /// Limits to keep.
        /// Not null.
        /// </summary>
        public RunnerRunLimits Limits
        {
            get { return _Limits; }
            set { _Limits = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Seed of the generated cases. The same in every attempt. Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Attempt.
        /// Default 1, minimum 1.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Folder for the journal and temporary files of this run. It outlives the process and is deleted after delivery.
        /// Not empty.
        /// </summary>
        public string WorkFolder
        {
            get { return _WorkFolder; }
            set { _WorkFolder = RunnerGuard.Text(value, 4096); }
        }

        /// <summary>
        /// Pause gate. Every request must pass it.
        /// Not null.
        /// </summary>
        public RunnerPauseGate Gate
        {
            get { return _Gate; }
            set { _Gate = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Request limit shared by all runs.
        /// Not null.
        /// </summary>
        public IConcurrencyLimiter Limiter
        {
            get { return _Limiter; }
            set { _Limiter = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// HTTP transport for endpoints, or null for the default.
        /// </summary>
        public IHttpTransport? Transport { get; set; }

        /// <summary>
        /// Receives telemetry records, or null.
        /// </summary>
        public IRunnerRecordWriter? Records { get; set; }

        /// <summary>
        /// Looks up keys by variable name.
        /// Not null.
        /// </summary>
        public Func<string, string?> Environment
        {
            get { return _Environment; }
            set { _Environment = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Known secrets. Add every key that is used.
        /// Not null.
        /// </summary>
        public RunnerSecrets Secrets
        {
            get { return _Secrets; }
            set { _Secrets = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// The packs of the offer as the owner approved them. Only their content may run.
        /// Default empty, not null.
        /// </summary>
        public List<RunnerPackRule> Packs
        {
            get { return _Packs; }
            set { _Packs = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Suite files of the run that came in parts ahead of the offer, whole and checked.
        /// Default empty, not null.
        /// </summary>
        public List<SuiteDocument> SuiteFiles
        {
            get { return _SuiteFiles; }
            set { _SuiteFiles = RunnerGuard.Items(value, RunnerProtocol.MaxSuiteFilesPerRun); }
        }

        /// <summary>
        /// Told that a restarted run could not continue, and why, or null. True means that the whole run starts over and the
        /// records of earlier attempts are abandoned; false means that only its task packs do.
        /// </summary>
        public Action<bool, string>? StartedOver { get; set; }

        /// <summary>
        /// Receives progress, or null.
        /// </summary>
        public Action<EvaluationProgress>? Progress { get; set; }

        /// <summary>
        /// Receives the progress of the performance step, or null (the default).
        /// </summary>
        public Action<PerformanceProgress>? Measured { get; set; }

        /// <summary>
        /// Receives the counts of the packs step when it starts and after each trial, or null (the default).
        /// </summary>
        public Action<RunnerPackCount>? PackTrials { get; set; }
    }
}
