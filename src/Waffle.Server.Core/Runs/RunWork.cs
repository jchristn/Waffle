namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// What a run needs from an executor.
    /// </summary>
    public sealed class RunWork
    {
        private List<string> _RunnerLabels = new List<string>();
        private List<string> _PackHashes = new List<string>();
        private string _Executor = "automatic";
        private SuiteNeeds _SuiteNeeds = SuiteNeeds.None;

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId { get; }

        /// <summary>
        /// Subject, or null for a replay.
        /// </summary>
        public Subject? Subject { get; set; }

        /// <summary>
        /// Subject of the judge, or null.
        /// </summary>
        public Subject? JudgeSubject { get; set; }

        /// <summary>
        /// Whether packs run, which executes code.
        /// </summary>
        public bool HasPacks { get; set; } = false;

        /// <summary>
        /// Stored run, or null when it is only planned. A run that a runner has goes back to that runner.
        /// </summary>
        public Run? Run { get; set; }

        /// <summary>
        /// Whether a profile was sent. Default false.
        /// </summary>
        public bool HasProfile { get; set; } = false;

        /// <summary>
        /// Whether the run measures the performance of its subject. Default false.
        /// </summary>
        public bool HasPerformance { get; set; } = false;

        /// <summary>
        /// Whether the run has suites of its own. Default false.
        /// </summary>
        public bool HasSuites { get; set; } = false;

        /// <summary>
        /// What a runner must be able to take to get the suite files. Null counts as nothing.
        /// </summary>
        public SuiteNeeds SuiteNeeds
        {
            get { return _SuiteNeeds; }
            set { _SuiteNeeds = value ?? SuiteNeeds.None; }
        }

        /// <summary>
        /// Why no runner can do the work, or null.
        /// </summary>
        public string? RunnerBlocker { get; set; }

        /// <summary>
        /// Content hashes of the packs, as runners know them. Default empty, never null.
        /// </summary>
        public List<string> PackHashes
        {
            get { return _PackHashes; }
            set { _PackHashes = value ?? new List<string>(); }
        }

        /// <summary>
        /// <c>automatic</c>, <c>server</c> or <c>runner</c>. Default <c>automatic</c>.
        /// </summary>
        public string Executor
        {
            get { return _Executor; }
            set { _Executor = value ?? "automatic"; }
        }

        /// <summary>
        /// Runner asked for, or null.
        /// </summary>
        public string? RunnerId { get; set; }

        /// <summary>
        /// Labels a runner must have. Default empty.
        /// </summary>
        public List<string> RunnerLabels
        {
            get { return _RunnerLabels; }
            set { _RunnerLabels = value ?? new List<string>(); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        public RunWork(string tenantId)
        {
            TenantId = Require.NotBlank(tenantId, nameof(tenantId));
        }

        /// <summary>
        /// Whether only a runner can do the work.
        /// </summary>
        public bool NeedsRunner
        {
            get { return Executor == "runner" || RunnerId != null || RunnerLabels.Count > 0 || HasPacks || Subject?.RunnerOnly == true || JudgeSubject?.RunnerOnly == true; }
        }
    }
}
