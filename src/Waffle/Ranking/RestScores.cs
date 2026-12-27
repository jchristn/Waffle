namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Mean score of some models over the cases that all of them have, with some cases left out. Immutable once built.
    /// </summary>
    internal sealed class RestScores
    {
        private readonly List<Dictionary<string, RankingCase>> _Models;
        private readonly HashSet<string> _Shared;
        private readonly List<double> _Sums;

        internal RestScores(List<Dictionary<string, RankingCase>> models)
        {
            _Models = Guard.NotNull(models, nameof(models));
            _Shared = new HashSet<string>(models.Count < 1 ? Enumerable.Empty<string>() : models[0].Keys, StringComparer.Ordinal);
            foreach (Dictionary<string, RankingCase> model in models.Skip(1)) _Shared.IntersectWith(model.Keys);
            List<string> order = _Shared.Order(StringComparer.Ordinal).ToList();
            _Sums = models.Select(m => order.Sum(id => m[id].Score ?? 0)).ToList();
        }

        /// <summary>
        /// Mean score of every model without some cases.
        /// </summary>
        /// <param name="ids">Cases to leave out. Not null.</param>
        /// <returns>Scores in the order of the models. All 0 when nothing is left.</returns>
        internal List<double> Without(IReadOnlyList<string> ids)
        {
            List<string> gone = Guard.NotNull(ids, nameof(ids)).Where(_Shared.Contains).ToList();
            int left = _Shared.Count - gone.Count;
            return _Models.Select((m, i) => left < 1 ? 0 : (_Sums[i] - gone.Sum(id => m[id].Score ?? 0)) / left).ToList();
        }
    }
}
