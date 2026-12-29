namespace Waffle.Server.Core.Results
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// A finished run with what the leaderboard needs of it.
    /// </summary>
    internal sealed class LeaderboardCandidate
    {
        /// <summary>
        /// Run. Only its header is filled in.
        /// </summary>
        internal Run Run { get; }

        /// <summary>
        /// Finished runs of the same model, those that were not read included.
        /// </summary>
        internal long Runs { get; }

        /// <summary>
        /// Scores by dimension.
        /// </summary>
        internal Dictionary<string, LeaderboardScore> Scores { get; } = new Dictionary<string, LeaderboardScore>(System.StringComparer.Ordinal);

        /// <summary>
        /// Scored sub-dimensions by dimension.
        /// </summary>
        internal Dictionary<string, SortedSet<string>> SubDimensions { get; } = new Dictionary<string, SortedSet<string>>(System.StringComparer.Ordinal);

        /// <summary>
        /// Settings of the behavior step for the whole run, by name.
        /// </summary>
        internal Dictionary<string, string> Settings { get; } = new Dictionary<string, string>(System.StringComparer.Ordinal);

        /// <summary>
        /// Dimensions the run was made for, those without a score included.
        /// </summary>
        internal HashSet<string> Planned { get; } = new HashSet<string>(System.StringComparer.Ordinal);

        /// <summary>
        /// What is ranked: a model, or a model in an agent program.
        /// </summary>
        internal string Key { get; }

        /// <summary>
        /// The run as the library ranks it. Its cases are read only when they are needed. Not null once the settings are known.
        /// </summary>
        internal RankingRun Ranking { get; private set; } = new RankingRun();

        /// <summary>
        /// Fill in what the library ranks by, after the settings were read.
        /// </summary>
        internal void Describe()
        {
            Ranking = new RankingRun
            {
                Id = Run.Id, Model = Key, StartedUtc = Run.StartedUtc ?? Run.CreatedUtc, Complete = Run.Complete, Seed = Run.Seed, Trials = Run.Trials,
                MaxContextTokens = Leaderboard.Whole(this, "maxContextTokens") ?? 0, MaxToolIterations = Leaderboard.Whole(this, "maxToolIterations") ?? 0, MaxOutputTokens = Leaderboard.Whole(this, "maxTokens"), Temperature = Leaderboard.Number(this, "temperature"), TopP = Leaderboard.Number(this, "topP"),
                // A run from before the server kept versions has none. They count as 0, which is older than any.
                Suites = Run.SuiteHashes.Select(h => new SuiteInfo { Id = h.Key, Sha256 = h.Value, Version = System.Int32.TryParse(Run.SuiteVersions.GetValueOrDefault(h.Key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int version) ? version : 0, ChangesHash = Run.ChangesHash, PhrasesHash = Run.SuitePhrases.GetValueOrDefault(h.Key) }).ToList()
            };
        }

        internal LeaderboardCandidate(Run run, long runs)
        {
            Key = RankingRun.NameOf(run == null ? null : Leaderboard.NameOf(run), run?.Harness);
            Run = Require.NotNull(run, nameof(run));
            Runs = Require.AtLeastZero(runs);
        }

        /// <summary>
        /// What the score of a dimension covers.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <returns>The ids of its sub-dimensions in one text.</returns>
        internal string Coverage(string dimension)
        {
            Require.NotNull(dimension, nameof(dimension));
            // The tests of an own suite count in the score of their dimension, so only runs with the same own suites cover the same. So do
            // entries that own phrase lists add to the lists of the dimension.
            IEnumerable<string> own = Ranking.Suites.Where(s => DimensionCatalog.Get(s.Id) == null || (s.Id == dimension && s.PhrasesHash != null)).Select(s => s.Id + " " + s.Sha256).Order(System.StringComparer.Ordinal);
            IEnumerable<string> covered = SubDimensions.TryGetValue(dimension, out SortedSet<string>? found) ? found : new List<string>();
            return System.String.Join('\n', covered.Concat(own));
        }
    }
}
