namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Reporting;

    /// <summary>
    /// A run while it is decided whether it may be ranked.
    /// </summary>
    internal sealed class RankingEntrant
    {
        private readonly Dictionary<string, Dictionary<string, RankingCase>> _Scored = new Dictionary<string, Dictionary<string, RankingCase>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _CaseSets = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _Suites = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, HashSet<string>> _NotGiven = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private readonly List<string> _OtherCases = new List<string>();

        internal RankingRun Run { get; }

        /// <summary>
        /// Dimensions with scores.
        /// </summary>
        internal List<string> Measured { get; } = new List<string>();

        /// <summary>
        /// Dimensions with cases that could not be given to the model.
        /// </summary>
        internal List<string> NotMeasured { get; } = new List<string>();

        /// <summary>
        /// Cases that did not fit the context window of the endpoint.
        /// </summary>
        internal int CasesTooLong { get; }

        internal List<ReportMessage> Reasons { get; } = new List<ReportMessage>();

        /// <summary>
        /// What must be the same in every run of a ranking, in one text.
        /// </summary>
        internal string Setup { get; }

        internal RankingEntrant(RankingRun run, IReadOnlyList<string> dimensions, RankingOptions options)
        {
            Run = Guard.NotNull(run, nameof(run));
            Guard.NotNull(dimensions, nameof(dimensions));
            Guard.NotNull(options, nameof(options));
            List<RankingCase> counted = run.Cases.Where(c => dimensions.Contains(c.Dimension)).ToList();
            List<string> missing = new List<string>();
            foreach (string dimension in dimensions)
            {
                List<RankingCase> cases = counted.Where(c => c.Dimension == dimension).ToList();
                // Contexts above the limit of the run apply to no model. What only this model could not be given is found by CompareCases.
                if (cases.Count < 1) missing.Add(dimension);
                // With too few cases left because prompts did not fit, the model could not be given the dimension. It did not run too few cases.
                else if (cases.TrueForAll(c => c.NotApplicable) || (cases.Any(c => c.PromptTooLong) && cases.Count(c => c.Score != null) < options.MinCasesPerDimension)) NotMeasured.Add(dimension);
                else
                {
                    Measured.Add(dimension);
                    _NotGiven[dimension] = new HashSet<string>(cases.Where(c => c.NotApplicable).Select(c => c.CaseId), StringComparer.Ordinal);
                    _Scored[dimension] = cases.Where(c => c.Score != null).GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
                    _CaseSets[dimension] = String.Join('\n', cases.Where(c => !c.NotApplicable).Select(c => c.CaseId).Order(StringComparer.Ordinal));
                }
            }
            CasesTooLong = counted.Count(c => c.PromptTooLong);
            foreach (KeyValuePair<string, string> suite in SuitesOf(run, dimensions)) _Suites[suite.Key] = suite.Value;
            Setup = SetupOf(run, dimensions);

            if (!run.Complete) Reasons.Add(new ReportMessage(RankingReasonCodes.Incomplete, "The run is not complete."));
            if (missing.Count > 0 || Measured.Count < 1) Add(RankingReasonCodes.MissingDimensions, "Dimensions that count were not measured: " + String.Join(", ", missing.Concat(Measured.Count < 1 ? NotMeasured : new List<string>())) + ".", "dimensions", String.Join(",", missing.Concat(Measured.Count < 1 ? NotMeasured : new List<string>())));
            if (run.Trials < options.MinTrials) Add(RankingReasonCodes.TooFewTrials, "Each case ran " + Text(run.Trials) + " time(s). At least " + Text(options.MinTrials) + " are needed.", "trials", Text(run.Trials), "needed", Text(options.MinTrials));
            foreach (string dimension in Measured.Where(d => _Scored[d].Count < options.MinCasesPerDimension))
                Add(RankingReasonCodes.TooFewCases, dimension + " has " + Text(_Scored[dimension].Count) + " graded case(s). At least " + Text(options.MinCasesPerDimension) + " are needed.", "dimension", dimension, "cases", Text(_Scored[dimension].Count), "needed", Text(options.MinCasesPerDimension));
            long trials = counted.Sum(c => (long)c.Trials);
            Limit(RankingReasonCodes.ErrorRate, "of the trials ended with an error", counted.Sum(c => (long)c.Errors), trials, options.MaxErrorRate);
            // With the full allowance, a model that has not answered by its end has failed the case. Below it, or at a limit of the endpoint, the limit may be the cause.
            if ((run.MaxOutputTokens ?? 0) < options.OutputAllowanceTokens) Limit(RankingReasonCodes.Truncated, "of the trials had a reply that was cut off at a token limit", counted.Sum(c => (long)c.Truncated), trials, options.MaxTruncatedRate);
            if (options.AllowKnownFaults) return;
            foreach (SuiteInfo suite in run.Suites.Where(s => dimensions.Contains(s.Id) && KnownSuiteFaults.Has(s.Id, s.Version)).OrderBy(s => s.Id, StringComparer.Ordinal))
                Add(RankingReasonCodes.KnownFaults, "Version " + (suite.Version < 1 ? "unknown" : Text(suite.Version)) + " of the suite " + suite.Id + " has tests that are known to grade wrongly.", "suite", suite.Id, "version", suite.Version < 1 ? "unknown" : Text(suite.Version));
        }

        /// <summary>
        /// What must be the same in every run of a ranking, in one text.
        /// </summary>
        internal static string SetupOf(RankingRun run, IReadOnlyCollection<string> dimensions)
        {
            return String.Join('\n', SuitesOf(run, dimensions).Select(s => s.Key + " " + s.Value)) + "\n" + run.Seed + "\n" + String.Join('\n', Settings(run).Select(s => s.Key + " " + s.Value));
        }

        // A suite of a dimension that does not count changes nothing. Suites of others have ids of their own, so they count.
        private static SortedDictionary<string, string> SuitesOf(RankingRun run, IReadOnlyCollection<string> dimensions)
        {
            SortedDictionary<string, string> ret = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (SuiteInfo suite in run.Suites.Where(s => dimensions.Contains(s.Id) || DimensionCatalog.Get(s.Id) == null)) ret[suite.Id] = suite.Version.ToString(CultureInfo.InvariantCulture) + " " + suite.Sha256;
            return ret;
        }

        internal bool Has(string dimension)
        {
            return _Scored.ContainsKey(dimension);
        }

        internal int NotGiven(string dimension)
        {
            return _NotGiven[dimension].Count;
        }

        internal string CasesOf(string dimension)
        {
            return _CaseSets[dimension];
        }

        internal Dictionary<string, RankingCase> Scored(string dimension)
        {
            return _Scored[dimension];
        }

        /// <summary>
        /// Add a reason for everything in which the run was made another way.
        /// </summary>
        /// <param name="pattern">A run made like most others.</param>
        internal void CompareSetup(RankingEntrant pattern)
        {
            Guard.NotNull(pattern, nameof(pattern));
            if (Setup == pattern.Setup) return;
            // A suite that one of them did not use is a missing dimension, which has a reason of its own.
            string suites = String.Join(",", _Suites.Where(s => pattern._Suites.TryGetValue(s.Key, out string? other) ? other != s.Value : DimensionCatalog.Get(s.Key) == null).Select(s => s.Key)
                .Concat(pattern._Suites.Keys.Where(k => !_Suites.ContainsKey(k) && DimensionCatalog.Get(k) == null)));
            if (suites.Length > 0) Add(RankingReasonCodes.SuitesDiffer, "Suites have another version or content than in the other runs: " + suites.Replace(",", ", ", StringComparison.Ordinal) + ".", "suites", suites);
            if (Run.Seed != pattern.Run.Seed) Add(RankingReasonCodes.SeedDiffers, "The seed is " + Text(Run.Seed) + ", and the other runs have " + Text(pattern.Run.Seed) + ", so the cases have other content.", "seed", Text(Run.Seed), "needed", Text(pattern.Run.Seed));
            Dictionary<string, string> expected = Settings(pattern.Run);
            string settings = String.Join(",", Settings(Run).Where(s => expected[s.Key] != s.Value).Select(s => s.Key));
            if (settings.Length > 0) Add(RankingReasonCodes.SettingsDiffer, "Settings that change the test differ from those of the other runs: " + settings.Replace(",", ", ", StringComparison.Ordinal) + ".", "settings", settings);
        }

        /// <summary>
        /// Leave out a dimension of which the model could be given only a part, because that part is easier or harder than the whole.
        /// Note one that has other cases for another reason.
        /// </summary>
        /// <param name="dimension">Dimension that was measured.</param>
        /// <param name="expected">Cases of the other runs, as from <see cref="CasesOf"/>.</param>
        internal void CompareCases(string dimension, string expected)
        {
            if (CasesOf(dimension) == expected) return;
            if (expected.Split('\n').Any(_NotGiven[dimension].Contains))
            {
                Measured.Remove(dimension);
                NotMeasured.Add(dimension);
            }
            else _OtherCases.Add(dimension);
        }

        internal void EndCases()
        {
            if (Measured.Count < 1 && Reasons.Count < 1) Add(RankingReasonCodes.MissingDimensions, "Dimensions that count were not measured: " + String.Join(", ", NotMeasured) + ".", "dimensions", String.Join(",", NotMeasured));
            if (_OtherCases.Count > 0) Add(RankingReasonCodes.CasesDiffer, "These dimensions have other cases than in the other runs: " + String.Join(", ", _OtherCases) + ".", "dimensions", String.Join(",", _OtherCases));
        }

        /// <summary>
        /// The reasons for a model without a rank, with what kept long cases from it.
        /// </summary>
        internal List<ReportMessage> Explained()
        {
            if (CasesTooLong > 0 && NotMeasured.Count > 0 && !Reasons.Any(r => r.Code == RankingReasonCodes.LongPrompts))
                Add(RankingReasonCodes.LongPrompts, Text(CasesTooLong) + " case(s) did not fit the context window that the endpoint gives the model, so they say nothing about it.", "cases", Text(CasesTooLong));
            return Reasons;
        }

        // Sampling is part of what every model is asked under. Reasoning effort and the token limit belong to the model that is measured.
        private static Dictionary<string, string> Settings(RankingRun run)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "trials", Text(run.Trials) }, { "maxContextTokens", Text(run.MaxContextTokens) }, { "maxToolIterations", Text(run.MaxToolIterations) },
                { "maxTokens", run.MaxOutputTokens == null ? "" : Text(run.MaxOutputTokens.Value) },
                { "temperature", run.Temperature?.ToString("R", CultureInfo.InvariantCulture) ?? "" }, { "topP", run.TopP?.ToString("R", CultureInfo.InvariantCulture) ?? "" }
            };
        }

        private void Limit(string code, string what, long found, long trials, double allowed)
        {
            if (trials < 1 || found / (double)trials <= allowed) return;
            string percent = ModelRanker.Percent(found / (double)trials);
            Add(code, percent + "% " + what + ". At most " + ModelRanker.Percent(allowed) + "% are allowed.", "percent", percent, "allowedPercent", ModelRanker.Percent(allowed));
        }

        private void Add(string code, string text, params string[] parameters)
        {
            ReportMessage message = new ReportMessage(code, text);
            for (int i = 0; i + 1 < parameters.Length; i += 2) message.Parameters[parameters[i]] = parameters[i + 1];
            Reasons.Add(message);
        }

        private static string Text(int? value)
        {
            return value?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
        }
    }
}
