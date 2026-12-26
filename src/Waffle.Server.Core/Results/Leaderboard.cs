namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Ranks models by their scores. Models were rarely evaluated in the same way, so only scores that cover the same behaviors are compared:
    /// in each dimension those of the sub-dimensions that most models share, and over all dimensions those that more than half of the models have.
    /// </summary>
    internal static class Leaderboard
    {
        /// <summary>
        /// Rank the models of some runs.
        /// </summary>
        /// <param name="runs">Finished runs.</param>
        /// <param name="dimension">The one dimension that counts, or null for those that most models share.</param>
        /// <returns>Entries: those with a rank first, then the others with the fewest missing dimensions first.</returns>
        internal static List<LeaderboardEntry> Rank(IReadOnlyCollection<LeaderboardCandidate> runs, string? dimension)
        {
            Require.NotNull(runs, nameof(runs));
            List<List<LeaderboardCandidate>> models = runs.GroupBy(r => NameOf(r) + "\n" + r.Run.Harness, StringComparer.Ordinal)
                .Select(g => g.OrderByDescending(r => r.Run.StartedUtc ?? r.Run.CreatedUtc).ThenByDescending(r => r.Run.Id, StringComparer.Ordinal).ToList()).ToList();
            Dictionary<string, string> shared = runs.SelectMany(r => r.Scores.Keys).Distinct(StringComparer.Ordinal).ToDictionary(d => d, d => Shared(models, d), StringComparer.Ordinal);
            List<LeaderboardEntry> entries = models.Select(m => Entry(m, shared)).ToList();
            List<string> counted = dimension != null ? new List<string> { dimension } : Counted(entries);
            foreach (LeaderboardEntry entry in entries) Score(entry, counted);

            List<LeaderboardEntry> ranked = entries.Where(e => e.Score != null).OrderByDescending(e => e.Score).ThenBy(e => e.Model, StringComparer.Ordinal).ThenBy(e => e.Harness, StringComparer.Ordinal).ToList();
            for (int i = 0; i < ranked.Count; i++) ranked[i].Rank = i > 0 && ranked[i].Score == ranked[i - 1].Score ? ranked[i - 1].Rank : i + 1;
            return ranked.Concat(entries.Where(e => e.Score == null).OrderBy(e => e.MissingDimensions.Count).ThenBy(e => e.Model, StringComparer.Ordinal).ThenBy(e => e.Harness, StringComparer.Ordinal)).ToList();
        }

        private static string NameOf(LeaderboardCandidate run)
        {
            return run.Run.Model ?? run.Run.SubjectName ?? "unknown";
        }

        /// <summary>
        /// The coverage that most models have in a dimension. Among equals the wider one, and then the one of the newest run.
        /// </summary>
        private static string Shared(List<List<LeaderboardCandidate>> models, string dimension)
        {
            return models.SelectMany(m => m.Where(r => r.Scores.ContainsKey(dimension)).GroupBy(r => r.Coverage(dimension), StringComparer.Ordinal).Select(g => g.First()))
                .GroupBy(r => r.Coverage(dimension), StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenByDescending(g => g.First().Scores[dimension].SubDimensions).ThenByDescending(g => g.Max(r => r.Run.StartedUtc ?? r.Run.CreatedUtc)).ThenBy(g => g.Key, StringComparer.Ordinal)
                .First().Key;
        }

        private static LeaderboardEntry Entry(List<LeaderboardCandidate> runs, Dictionary<string, string> shared)
        {
            LeaderboardCandidate newest = runs[0];
            LeaderboardEntry ret = new LeaderboardEntry
            {
                Model = NameOf(newest), Harness = newest.Run.Harness, Provider = newest.Run.Provider, SubjectId = newest.Run.SubjectId, SubjectName = newest.Run.SubjectName,
                Runs = newest.Runs, LastUtc = newest.Run.StartedUtc ?? newest.Run.CreatedUtc, TokensPerSecond = runs.Select(r => r.Run.TokensPerSecond).FirstOrDefault(r => r != null)
            };
            foreach (string dimension in runs.SelectMany(r => r.Scores.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                // The newest score, not the best one, which would reward trying often.
                LeaderboardCandidate? same = runs.FirstOrDefault(r => r.Scores.ContainsKey(dimension) && r.Coverage(dimension) == shared[dimension]);
                LeaderboardCandidate chosen = same ?? runs.First(r => r.Scores.ContainsKey(dimension));
                LeaderboardScore score = chosen.Scores[dimension];
                score.Comparable = same != null;
                ret.Dimensions.Add(score);
            }
            ret.Cases = (int)Math.Min(Int32.MaxValue, ret.Dimensions.Sum(d => (long)d.Cases));
            return ret;
        }

        private static List<string> Counted(List<LeaderboardEntry> entries)
        {
            List<IGrouping<string, LeaderboardScore>> groups = entries.SelectMany(e => e.Dimensions).Where(d => d.Comparable).GroupBy(d => d.Dimension, StringComparer.Ordinal).ToList();
            if (groups.Count < 1) return new List<string>();
            List<string> ret = groups.Where(g => g.Count() * 2 > entries.Count).Select(g => g.Key).ToList();
            // Models that share next to nothing are ranked by what the most of them have.
            int most = groups.Max(g => g.Count());
            if (ret.Count < 1) ret = groups.Where(g => g.Count() == most).Select(g => g.Key).Order(StringComparer.Ordinal).Take(1).ToList();
            return ret.Order(StringComparer.Ordinal).ToList();
        }

        private static void Score(LeaderboardEntry entry, List<string> counted)
        {
            List<LeaderboardScore> own = entry.Dimensions.Where(d => d.Comparable && counted.Contains(d.Dimension, StringComparer.Ordinal)).ToList();
            foreach (LeaderboardScore score in own) score.Ranked = true;
            entry.MissingDimensions = counted.Except(own.Select(d => d.Dimension), StringComparer.Ordinal).ToList();
            if (own.Count < 1 || entry.MissingDimensions.Count > 0) return;
            double mean = own.Average(d => d.Score);
            entry.Score = mean;
            if (own.Any(d => d.Low == null || d.High == null)) return;
            // The dimensions have cases of their own, so their errors are independent and add up as squares.
            entry.Low = Math.Max(0, mean - Math.Sqrt(own.Sum(d => Math.Pow(Math.Max(0, d.Score - d.Low!.Value), 2))) / own.Count);
            entry.High = Math.Min(1, mean + Math.Sqrt(own.Sum(d => Math.Pow(Math.Max(0, d.High!.Value - d.Score), 2))) / own.Count);
        }
    }
}
