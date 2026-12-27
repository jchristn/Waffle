namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Sums up the trials behind entries of the leaderboard. Models are measured in the same tests: those of the dimensions that count.
    /// </summary>
    internal static class ModelProfiles
    {
        /// <summary>
        /// Fewest values for the 5th and 95th percentile.
        /// </summary>
        internal const int TailCount = 20;

        /// <summary>
        /// Scores whose tests are measured: those that count, else those that can be compared, else all.
        /// </summary>
        /// <param name="entry">Entry of the leaderboard.</param>
        /// <returns>Scores.</returns>
        internal static List<LeaderboardScore> Measured(LeaderboardEntry entry)
        {
            Require.NotNull(entry, nameof(entry));
            List<LeaderboardScore> ret = entry.Dimensions.Where(d => d.Ranked).ToList();
            if (ret.Count < 1) ret = entry.Dimensions.Where(d => d.Capability).ToList();
            return ret.Count < 1 ? entry.Dimensions.ToList() : ret;
        }

        /// <summary>
        /// Profile of one entry.
        /// </summary>
        /// <param name="entry">Entry of the leaderboard.</param>
        /// <param name="trials">Graded trials and errors of its runs. Those of other dimensions are left out.</param>
        /// <param name="subDimensions">Scores of sub-dimensions by run id, dimension and sub-dimension, joined with line feeds.</param>
        /// <param name="hosts">Hosts by run id.</param>
        /// <returns>Profile.</returns>
        internal static ModelProfile Create(LeaderboardEntry entry, ILookup<string, ProfileTrial> trials, IReadOnlyDictionary<string, double> subDimensions, IReadOnlyDictionary<string, string> hosts)
        {
            Require.NotNull(entry, nameof(entry));
            Require.NotNull(trials, nameof(trials));
            Require.NotNull(subDimensions, nameof(subDimensions));
            Require.NotNull(hosts, nameof(hosts));
            List<LeaderboardScore> measured = Measured(entry);
            // One dimension can come from another run than the next one.
            List<ProfileTrial> all = measured.SelectMany(d => trials[d.RunId].Where(t => t.Dimension == d.Dimension)).ToList();
            List<ProfileTrial> graded = all.Where(t => t.Graded).ToList();
            List<string> runs = measured.OrderByDescending(d => d.AtUtc).ThenBy(d => d.RunId, StringComparer.Ordinal).Select(d => d.RunId).Distinct(StringComparer.Ordinal).ToList();
            List<List<ProfileTrial>> repeated = graded.GroupBy(t => t.RunId + "\n" + t.CaseId, StringComparer.Ordinal).Select(g => g.ToList()).Where(g => g.Count > 1).ToList();
            return new ModelProfile
            {
                RankFrom = entry.RankFrom, RankTo = entry.RankTo, Pool = entry.Pool, Model = entry.Model, Harness = entry.Harness, Score = entry.Score, TokensPerSecond = entry.TokensPerSecond,
                RunIds = runs, EndpointHosts = runs.Where(hosts.ContainsKey).Select(r => hosts[r]).Distinct(StringComparer.Ordinal).ToList(),
                Graded = graded.Count, Solved = graded.Count(t => t.Solved), Failed = graded.Count(t => t.Score <= 0), Partial = graded.Count(t => !t.Solved && t.Score > 0), Errors = all.Count - graded.Count,
                ChecksTotal = graded.Sum(t => t.ChecksTotal), ChecksPassed = graded.Sum(t => t.ChecksPassed),
                RepeatedCases = repeated.Count, SteadyCases = repeated.Count(g => g.Max(t => t.Score) - g.Min(t => t.Score) < 1e-9),
                Requests = all.Sum(t => t.Requests), Retries = all.Sum(t => t.Retries), InputTokens = all.Sum(t => t.InputTokens), OutputTokens = all.Sum(t => t.OutputTokens),
                ReasoningTokens = all.Any(t => t.ReasoningTokens != null) ? all.Sum(t => t.ReasoningTokens ?? 0) : null,
                // The cost of some trials is not the cost of all.
                CostUsd = all.Count > 0 && all.All(t => t.CostUsd != null) ? all.Sum(t => t.CostUsd!.Value) : null,
                AnswerMs = Spread(graded.Select(t => t.AnswerMs)), FirstOutputMs = Spread(graded.Select(t => t.FirstOutputMs)),
                AnswerTokensPerSecond = Spread(graded.Select(t => t.OutputTokens > 0 && t.AnswerMs > 0 ? t.OutputTokens / (t.AnswerMs / 1000) : null)),
                AnswerTokens = Spread(graded.Select(t => t.OutputTokens > 0 ? (double?)t.OutputTokens : null)),
                Dimensions = Parts(graded, t => t.Dimension, g => measured.First(d => d.Dimension == g[0].Dimension).Score),
                SubDimensions = Parts(graded, t => t.SubDimension, g => subDimensions.TryGetValue(g[0].RunId + "\n" + g[0].Dimension + "\n" + g[0].SubDimension, out double score) ? score : null),
                Tests = Parts(graded, t => t.Template, g => g.Average(t => t.Score))
            };
        }

        /// <summary>
        /// Spread of the values that are known.
        /// </summary>
        /// <param name="values">Values. Null and values that are not finite are left out.</param>
        /// <returns>Spread, or null without a value.</returns>
        internal static ValueSpread? Spread(IEnumerable<double?> values)
        {
            Require.NotNull(values, nameof(values));
            List<double> known = values.Where(v => v != null && Double.IsFinite(v.Value)).Select(v => v!.Value).Order().ToList();
            if (known.Count < 1) return null;
            bool tails = known.Count >= TailCount;
            return new ValueSpread
            {
                Count = known.Count, Mean = known.Average(), Minimum = known[0], P05 = tails ? Rank(known, 5) : null, P25 = At(known, 0.25), Median = At(known, 0.5), P75 = At(known, 0.75), P95 = tails ? Rank(known, 95) : null, Maximum = known[known.Count - 1]
            };
        }

        private static List<ModelProfilePart> Parts(List<ProfileTrial> graded, Func<ProfileTrial, string> id, Func<List<ProfileTrial>, double?> score)
        {
            return graded.Where(t => id(t).Length > 0).GroupBy(t => t.Dimension + "\n" + id(t), StringComparer.Ordinal).Select(g => g.ToList()).Select(g => new ModelProfilePart
            {
                Id = id(g[0]), Dimension = g[0].Dimension, Score = score(g), Trials = g.Count, Solved = g.Count(t => t.Solved),
                MedianAnswerMs = Spread(g.Select(t => t.AnswerMs))?.Median, MeanOutputTokens = Spread(g.Select(t => t.OutputTokens > 0 ? (double?)t.OutputTokens : null))?.Mean
            }).OrderBy(p => p.Dimension, StringComparer.Ordinal).ThenBy(p => p.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Percentile of sorted values by nearest rank, as in the performance step and the analytics.
        /// </summary>
        private static double Rank(List<double> sorted, int percent)
        {
            return sorted[Math.Clamp((int)Math.Ceiling(sorted.Count * percent / 100m) - 1, 0, sorted.Count - 1)];
        }

        /// <summary>
        /// Percentile of sorted values, with a line between the two next to it.
        /// </summary>
        private static double At(List<double> sorted, double share)
        {
            double place = (sorted.Count - 1) * share;
            int below = (int)Math.Floor(place);
            int above = Math.Min(below + 1, sorted.Count - 1);
            return sorted[below] + (sorted[above] - sorted[below]) * (place - below);
        }
    }
}
