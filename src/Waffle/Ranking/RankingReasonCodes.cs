namespace Waffle.Ranking
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes that say why a run has no rank. A code never changes its meaning; new ones may come with any version.
    /// </summary>
    public static class RankingReasonCodes
    {
        /// <summary>
        /// The run ended before every trial ran, or too many trials failed for its own limit. No parameters.
        /// </summary>
        public const string Incomplete = "rankIncomplete";

        /// <summary>
        /// Too few trials of each case. Parameters `trials` and `needed`.
        /// </summary>
        public const string TooFewTrials = "rankTooFewTrials";

        /// <summary>
        /// A dimension has too few graded cases. Parameters `dimension`, `cases` and `needed`.
        /// </summary>
        public const string TooFewCases = "rankTooFewCases";

        /// <summary>
        /// Too many trials ended with an error, which scores 0 and says little about the model. Parameters `percent` and `allowedPercent`.
        /// </summary>
        public const string ErrorRate = "rankErrorRate";

        /// <summary>
        /// Too many replies were cut off at a token limit. Parameters `percent` and `allowedPercent`.
        /// </summary>
        public const string Truncated = "rankTruncated";

        /// <summary>
        /// A suite has a version whose tests grade wrongly. Parameters `suite` and `version`.
        /// </summary>
        public const string KnownFaults = "rankKnownFaults";

        /// <summary>
        /// The run did not measure every dimension that counts. Parameter `dimensions`, ids with commas.
        /// </summary>
        public const string MissingDimensions = "rankMissingDimensions";

        /// <summary>
        /// Suites have another version or content than in the other runs. Parameter `suites`, ids with commas.
        /// </summary>
        public const string SuitesDiffer = "rankSuitesDiffer";

        /// <summary>
        /// The seed differs from that of the other runs, so the cases have other content. Parameters `seed` and `needed`.
        /// </summary>
        public const string SeedDiffers = "rankSeedDiffers";

        /// <summary>
        /// Settings that change the test differ from those of the other runs. Parameter `settings`, names with commas.
        /// </summary>
        public const string SettingsDiffer = "rankSettingsDiffer";

        /// <summary>
        /// A dimension has other cases than in the other runs. Parameter `dimensions`, ids with commas.
        /// </summary>
        public const string CasesDiffer = "rankCasesDiffer";

        /// <summary>
        /// No other model has scores that cover the same dimensions. No parameters.
        /// </summary>
        public const string NothingToCompare = "rankNothingToCompare";

        /// <summary>
        /// Prompts did not fit the context window that the endpoint gives the model. It explains why a dimension was not measured.
        /// Parameter `cases`.
        /// </summary>
        public const string LongPrompts = "rankLongPrompts";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Incomplete, TooFewTrials, TooFewCases, ErrorRate, Truncated, KnownFaults, MissingDimensions, SuitesDiffer, SeedDiffers, SettingsDiffer, CasesDiffer, NothingToCompare, LongPrompts
        };
    }
}
