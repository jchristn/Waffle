namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The templates of one dimension with what each model scored in them. Resampling draws whole templates, because the variants of one
    /// template ask nearly the same thing and are not independent.
    /// </summary>
    internal sealed class ScoreStratum
    {
        /// <summary>
        /// Weight of each template: the share of the dimension's score that its cases make up. The weights add up to 1.
        /// </summary>
        internal double[] Weights { get; }

        /// <summary>
        /// By model, then by template: the weighted sum of its case scores. Divided by the weight it is the mean score in that template.
        /// </summary>
        internal double[][] Sums { get; }

        internal ScoreStratum(double[] weights, double[][] sums)
        {
            Weights = Guard.NotNull(weights, nameof(weights));
            Sums = Guard.NotNull(sums, nameof(sums));
            if (weights.Length < 1) throw new ArgumentException("A stratum needs a template.", nameof(weights));
            foreach (double[] row in sums) if (Guard.NotNull(row, nameof(sums)).Length != weights.Length) throw new ArgumentException("Every model needs a sum for every template.", nameof(sums));
        }

        /// <summary>
        /// Build a stratum from cases that every model has.
        /// </summary>
        /// <param name="cases">By model, the cases of the dimension in the same order. Not null, not empty.</param>
        /// <returns>Stratum. The sum over its templates equals the score of the dimension in a report.</returns>
        internal static ScoreStratum From(IReadOnlyList<IReadOnlyList<RankingCase>> cases)
        {
            Guard.NotNull(cases, nameof(cases));
            IReadOnlyList<RankingCase> first = cases[0];
            // A dimension is the mean of its sub-dimensions, and a sub-dimension the mean of its kinds.
            Dictionary<string, HashSet<string>> kinds = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> templates = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (RankingCase c in first)
            {
                if (!kinds.TryGetValue(c.SubDimension, out HashSet<string>? known)) kinds[c.SubDimension] = known = new HashSet<string>(StringComparer.Ordinal);
                known.Add(c.Kind);
                string group = c.SubDimension + "\n" + c.Kind;
                counts[group] = counts.GetValueOrDefault(group) + 1;
                templates.TryAdd(c.Template, templates.Count);
            }
            double[] weights = new double[templates.Count];
            double[][] sums = new double[cases.Count][];
            for (int m = 0; m < cases.Count; m++) sums[m] = new double[templates.Count];
            for (int i = 0; i < first.Count; i++)
            {
                RankingCase c = first[i];
                double weight = 1.0 / (kinds.Count * (double)kinds[c.SubDimension].Count * counts[c.SubDimension + "\n" + c.Kind]);
                int template = templates[c.Template];
                weights[template] += weight;
                for (int m = 0; m < cases.Count; m++) sums[m][template] += weight * (cases[m][i].Score ?? 0);
            }
            return new ScoreStratum(weights, sums);
        }
    }
}
