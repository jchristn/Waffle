namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// A finished run with what a ranking needs of it.
    /// </summary>
    public class RankingRun
    {
        private string _Id = "";
        private string _Model = "";
        private int _Trials = 0;
        private double? _Temperature = null;
        private double? _TopP = null;
        private int _MaxContextTokens = 0;
        private int _MaxToolIterations = 0;
        private int? _MaxOutputTokens = null;
        private List<SuiteInfo> _Suites = new List<SuiteInfo>();
        private List<RankingCase> _Cases = new List<RankingCase>();

        /// <summary>
        /// Id of the run.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// What is ranked: the model, with its harness when it has one. Runs with the same value belong to one entry.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Start in UTC. The newest run that qualifies counts, not the best one, which would reward trying often.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Whether the run is complete.
        /// </summary>
        public bool Complete { get; set; } = true;

        /// <summary>
        /// Seed of the cases. Null when it is not known. Any value is valid.
        /// </summary>
        public int? Seed { get; set; } = null;

        /// <summary>
        /// Trials of each case. Minimum 0.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Largest context of a case in tokens. Minimum 0.
        /// </summary>
        public int MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Most rounds of tool calls in a turn. Minimum 0.
        /// </summary>
        public int MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Most tokens of one reply, thinking included, or null without a limit. Minimum 1; less becomes 1.
        /// </summary>
        public int? MaxOutputTokens
        {
            get { return _MaxOutputTokens; }
            set { _MaxOutputTokens = value == null ? null : Math.Max(1, value.Value); }
        }

        /// <summary>
        /// Sampling temperature, or null for the default of the endpoint. A value that is not finite becomes null.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = value == null || !Double.IsFinite(value.Value) ? null : value; }
        }

        /// <summary>
        /// Nucleus sampling, or null for the default of the endpoint. A value that is not finite becomes null.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = value == null || !Double.IsFinite(value.Value) ? null : value; }
        }

        /// <summary>
        /// Suites with their versions. Null becomes empty.
        /// </summary>
        public List<SuiteInfo> Suites
        {
            get { return _Suites; }
            set { _Suites = value == null ? new List<SuiteInfo>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Cases. Null becomes empty.
        /// </summary>
        public List<RankingCase> Cases
        {
            get { return _Cases; }
            set { _Cases = value == null ? new List<RankingCase>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Quantization of the weights, or null when unknown.
        /// </summary>
        public string? Quantization { get; set; } = null;

        /// <summary>
        /// Take what a ranking needs from a report.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Run.</returns>
        public static RankingRun From(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            return new RankingRun
            {
                Id = report.RunId,
                Model = NameOf(report.Subject.Model, report.Subject.Harness),
                StartedUtc = report.StartedUtc,
                Complete = report.Complete,
                Seed = report.Settings.Seed,
                Trials = report.Settings.Trials,
                MaxContextTokens = report.Settings.MaxContextTokens,
                MaxToolIterations = report.Settings.MaxToolIterations,
                MaxOutputTokens = report.Subject.Sampling.MaxTokens,
                Temperature = report.Subject.Sampling.Temperature,
                TopP = report.Subject.Sampling.TopP,
                Quantization = report.Subject.Quantization,
                Suites = report.Suites.ToList(),
                Cases = report.Cases.Select(FromCase).ToList()
            };
        }

        /// <summary>
        /// What must be the same in the runs of a ranking: suites with their content, seed, trials, limits and sampling, in one text.
        /// </summary>
        /// <param name="dimensions">Dimensions that count. Not null, without null.</param>
        /// <returns>Text to compare. Its form can change.</returns>
        public string SetupFor(IEnumerable<string> dimensions)
        {
            return RankingEntrant.SetupOf(this, Guard.NoNulls(dimensions, nameof(dimensions)));
        }

        /// <summary>
        /// The name under which a model is ranked. The same model in another agent program is another entry.
        /// </summary>
        /// <param name="model">Model, or null.</param>
        /// <param name="harness">Agent program, or null.</param>
        /// <returns>Name.</returns>
        public static string NameOf(string? model, string? harness)
        {
            string name = String.IsNullOrWhiteSpace(model) ? "unknown" : model;
            return String.IsNullOrWhiteSpace(harness) ? name : name + " (" + harness + ")";
        }

        private static RankingCase FromCase(CaseResult c)
        {
            CaseAggregator.ScoreCase(c);
            List<TrialResult> counted = CaseAggregator.CountedTrials(c);
            return new RankingCase
            {
                CaseId = c.CaseId, Template = c.Template, Dimension = c.Dimension, SubDimension = c.SubDimension, Kind = c.Kind, Score = c.Score, Solved = c.PassAll, SolvedOnce = c.PassAny,
                NotApplicable = String.Equals(c.Status, "notApplicable", StringComparison.OrdinalIgnoreCase), PromptTooLong = c.PromptTooLong, Trials = counted.Count, Errors = counted.Count(t => t.Status == TrialStatusEnum.Error), Truncated = counted.Count(t => t.Truncated)
            };
        }
    }
}
