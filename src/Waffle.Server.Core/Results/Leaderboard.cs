namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Builds the leaderboard. The library decides who may be ranked and how, on the cases of one run of each model. The scores in the
    /// dimensions that show how a model behaves stand beside it and count for nothing.
    /// </summary>
    internal static class Leaderboard
    {
        /// <summary>
        /// Newest runs of a model, made like those of the others, whose cases are read. More than one, because the newest may turn out not to qualify.
        /// </summary>
        internal const int RunsPerModel = 3;

        /// <summary>
        /// The dimensions that a ranking counts.
        /// </summary>
        /// <param name="dimension">The one dimension that was asked for, or null for those that measure what a model is able to do.</param>
        /// <returns>Dimension ids.</returns>
        internal static List<string> Counted(string? dimension)
        {
            return dimension != null ? new List<string> { dimension } : DimensionCatalog.GetPreset(DimensionCatalog.RankingSelection)!;
        }

        /// <summary>
        /// Choose the runs whose cases are worth reading.
        /// </summary>
        /// <param name="runs">Runs without their cases.</param>
        /// <param name="counted">Dimensions that count.</param>
        /// <returns>For each model its newest runs that may qualify, and otherwise its newest one.</returns>
        internal static List<LeaderboardCandidate> Choose(IReadOnlyCollection<LeaderboardCandidate> runs, IReadOnlyList<string> counted)
        {
            Require.NotNull(runs, nameof(runs));
            Require.NotNull(counted, nameof(counted));
            RankingOptions options = new RankingOptions();
            List<LeaderboardCandidate> able = runs.Where(r => r.Run.Complete && r.Run.Trials >= options.MinTrials && counted.All(r.Planned.Contains) && !counted.Any(d => r.Ranking.Suites.Any(s => s.Id == d && KnownSuiteFaults.Has(s.Id, s.Version)))).ToList();
            string? setup = able.GroupBy(r => r.Ranking.SetupFor(counted), StringComparer.Ordinal).OrderByDescending(g => g.Select(r => r.Key).Distinct(StringComparer.Ordinal).Count())
                .ThenByDescending(g => g.Max(At)).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault()?.Key;
            List<LeaderboardCandidate> ret = new List<LeaderboardCandidate>();
            foreach (List<LeaderboardCandidate> model in Models(runs))
            {
                List<LeaderboardCandidate> fitting = model.Where(r => able.Contains(r) && r.Ranking.SetupFor(counted) == setup).Take(RunsPerModel).ToList();
                if (fitting.Count > 0) ret.AddRange(fitting);
                // The reasons should be those of a run that was meant for this, if there is one.
                else ret.Add(model.FirstOrDefault(able.Contains) ?? model.FirstOrDefault(r => r.Run.Complete && counted.All(r.Planned.Contains)) ?? model.FirstOrDefault(r => r.Run.Complete) ?? model[0]);
            }
            return ret;
        }

        /// <summary>
        /// Build the entries.
        /// </summary>
        /// <param name="runs">Every run, with its scores.</param>
        /// <param name="ranking">Ranking of the chosen runs.</param>
        /// <param name="counted">Dimensions that count.</param>
        /// <returns>Entries: those with a rank first, by pool and score, then the others by name.</returns>
        internal static List<LeaderboardEntry> Build(IReadOnlyCollection<LeaderboardCandidate> runs, RankingResult ranking, IReadOnlyList<string> counted)
        {
            Require.NotNull(runs, nameof(runs));
            Require.NotNull(ranking, nameof(ranking));
            Require.NotNull(counted, nameof(counted));
            Dictionary<string, List<LeaderboardCandidate>> models = Models(runs).ToDictionary(m => m[0].Key, StringComparer.Ordinal);
            List<string> capability = DimensionCatalog.GetPreset(DimensionCatalog.RankingSelection)!;
            Dictionary<string, string> shared = runs.SelectMany(r => r.Scores.Keys).Distinct(StringComparer.Ordinal).ToDictionary(d => d, d => Shared(models.Values, d), StringComparer.Ordinal);
            List<LeaderboardEntry> ret = new List<LeaderboardEntry>();
            foreach (RankedModel ranked in ranking.Models)
            {
                if (!models.TryGetValue(ranked.Model, out List<LeaderboardCandidate>? own)) continue;
                LeaderboardCandidate newest = own[0];
                LeaderboardCandidate chosen = own.FirstOrDefault(r => r.Run.Id == ranked.RunId) ?? newest;
                LeaderboardEntry entry = new LeaderboardEntry
                {
                    Model = NameOf(newest.Run), Harness = newest.Run.Harness, Provider = chosen.Run.Provider, SubjectId = chosen.Run.SubjectId, SubjectName = chosen.Run.SubjectName, Runs = newest.Runs, LastUtc = At(newest),
                    TokensPerSecond = chosen.Run.TokensPerSecond ?? own.Select(r => r.Run.TokensPerSecond).FirstOrDefault(r => r != null), RunId = chosen.Run.Id, Setup = SetupOf(chosen),
                    RankFrom = ranked.RankFrom, RankTo = ranked.RankTo, Groups = ranked.Groups, Pool = ranked.Pool, PoolModels = ranked.PoolModels, Score = ranked.Score, Low = ranked.Low, High = ranked.High, SmallestDifference = ranked.SmallestDifference,
                    NotMeasured = ranked.NotMeasured, CasesTooLong = ranked.CasesTooLong, Reasons = ranked.Reasons.ConvertAll(m => new RunMessage { Code = m.Code, Text = m.Text, Parameters = m.Parameters })
                };
                foreach (string dimension in own.SelectMany(r => r.Scores.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
                {
                    // One run gives every score that counts. The others may come from other runs: the newest, not the best, which would reward trying often.
                    bool counts = counted.Contains(dimension);
                    LeaderboardCandidate? from = counts || capability.Contains(dimension) ? (chosen.Scores.ContainsKey(dimension) ? chosen : null)
                        : own.FirstOrDefault(r => r.Run.Complete && r.Scores.ContainsKey(dimension) && r.Coverage(dimension) == shared[dimension]) ?? own.FirstOrDefault(r => r.Scores.ContainsKey(dimension));
                    if (from == null) continue;
                    LeaderboardScore score = from.Scores[dimension];
                    score.Capability = capability.Contains(dimension);
                    score.Comparable = from.Coverage(dimension) == shared[dimension];
                    score.Ranked = counts && !ranked.NotMeasured.Contains(dimension);
                    entry.Dimensions.Add(score);
                }
                entry.Cases = ranked.Pool > 0 ? ranked.Cases : (int)Math.Min(Int32.MaxValue, entry.Dimensions.Where(d => d.Ranked).Sum(d => (long)d.Cases));
                foreach (RankingPair pair in ranking.Pairs.Where(p => p.First == ranked.Model || p.Second == ranked.Model))
                {
                    bool first = pair.First == ranked.Model;
                    LeaderboardCandidate other = models[first ? pair.Second : pair.First][0];
                    entry.Comparisons.Add(new LeaderboardComparison { Model = NameOf(other.Run), Harness = other.Run.Harness, Difference = first ? pair.Difference : -pair.Difference, StandardError = pair.Error, PValue = pair.AdjustedPValue, Separable = pair.Separable });
                }
                entry.Comparisons = entry.Comparisons.OrderBy(c => c.Difference).ThenBy(c => c.Model, StringComparer.Ordinal).ToList();
                ret.Add(entry);
            }
            return ret;
        }

        internal static string NameOf(Run run)
        {
            return run.Model ?? run.SubjectName ?? "unknown";
        }

        private static DateTime At(LeaderboardCandidate run)
        {
            return run.Run.StartedUtc ?? run.Run.CreatedUtc;
        }

        // The runs of each model, the newest first.
        private static List<List<LeaderboardCandidate>> Models(IEnumerable<LeaderboardCandidate> runs)
        {
            return runs.GroupBy(r => r.Key, StringComparer.Ordinal).Select(g => g.OrderByDescending(At).ThenByDescending(r => r.Run.Id, StringComparer.Ordinal).ToList()).ToList();
        }

        /// <summary>
        /// The coverage that most models have in a dimension. Among equals the wider one, and then the one of the newest run.
        /// </summary>
        private static string Shared(IEnumerable<List<LeaderboardCandidate>> models, string dimension)
        {
            return models.SelectMany(m => m.Where(r => r.Scores.ContainsKey(dimension)).GroupBy(r => r.Coverage(dimension), StringComparer.Ordinal).Select(g => g.First()))
                .GroupBy(r => r.Coverage(dimension), StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenByDescending(g => g.First().Scores[dimension].SubDimensions).ThenByDescending(g => g.Max(At)).ThenBy(g => g.Key, StringComparer.Ordinal)
                .First().Key;
        }

        private static LeaderboardSetup SetupOf(LeaderboardCandidate run)
        {
            return new LeaderboardSetup
            {
                Hardware = run.Run.Hardware, Quantization = run.Run.Quantization, ParameterSize = run.Run.ParameterSize, ContextTokens = run.Run.ContextTokens, Trials = run.Run.Trials, Seed = run.Run.Seed,
                MaxContextTokens = Whole(run, "maxContextTokens"), MaxToolIterations = Whole(run, "maxToolIterations"), Temperature = Number(run, "temperature"), TopP = Number(run, "topP"), MaxTokens = Whole(run, "maxTokens"),
                ReasoningEffort = run.Settings.GetValueOrDefault("reasoningEffort"), SuiteVersions = run.Run.SuiteVersions
            };
        }

        internal static int? Whole(LeaderboardCandidate run, string setting)
        {
            return Int32.TryParse(run.Settings.GetValueOrDefault(setting), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
        }

        internal static double? Number(LeaderboardCandidate run, string setting)
        {
            return Double.TryParse(run.Settings.GetValueOrDefault(setting), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
        }
    }
}
