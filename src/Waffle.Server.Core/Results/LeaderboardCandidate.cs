namespace Waffle.Server.Core.Results
{
    using System.Collections.Generic;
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

        internal LeaderboardCandidate(Run run, long runs)
        {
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
            return SubDimensions.TryGetValue(dimension, out SortedSet<string>? found) ? System.String.Join('\n', found) : "";
        }
    }
}
