namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// The points of several models for the same items of one benchmark, in the groups that its primary metric averages.
    /// </summary>
    internal sealed class PublicItems
    {
        // By group, then model, then item.
        private readonly List<double[][]> _Points = new List<double[][]>();
        private readonly List<double> _Weights = new List<double>();
        private readonly int _Models;

        internal int Items { get; }

        internal PublicItems(BenchmarkDefinition benchmark, IReadOnlyList<BenchmarkResult> results)
        {
            ArgumentNullException.ThrowIfNull(benchmark);
            ArgumentNullException.ThrowIfNull(results);
            _Models = results.Count;
            List<Dictionary<string, BenchmarkItemResult>> byId = results.Select(r => r.Items.Where(i => i.Error == null && i.LeftOut == null).ToDictionary(i => i.Id, StringComparer.Ordinal)).ToList();
            List<BenchmarkItemResult> shared = results.Count < 1 ? new List<BenchmarkItemResult>() : results[0].Items.Where(i => byId.TrueForAll(d => d.ContainsKey(i.Id))).ToList();
            Items = shared.Count;
            List<IGrouping<string, BenchmarkItemResult>> groups = shared.GroupBy(i => i.Category, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
            foreach (IGrouping<string, BenchmarkItemResult> g in groups)
            {
                _Points.Add(byId.Select(d => g.Select(i => Points(d[i.Id])).ToArray()).ToArray());
                _Weights.Add(benchmark.PrimaryMetric == "macroAccuracy" ? 1.0 / groups.Count : g.Count() / (double)shared.Count);
            }
        }

        internal double[] Scores()
        {
            double[] ret = new double[_Models];
            for (int g = 0; g < _Points.Count; g++)
                for (int m = 0; m < _Models; m++) ret[m] += _Weights[g] * _Points[g][m].Average();
            return ret;
        }

        // Scores for items that were drawn again within their groups, the same ones for all models. Added to the given sums.
        internal void Draw(SeededRandom random, double share, double[] into)
        {
            ArgumentNullException.ThrowIfNull(random);
            ArgumentNullException.ThrowIfNull(into);
            for (int g = 0; g < _Points.Count; g++)
            {
                int items = _Points[g][0].Length;
                double weight = share * _Weights[g] / items;
                for (int i = 0; i < items; i++)
                {
                    int drawn = random.Next(items);
                    for (int m = 0; m < _Models; m++) into[m] += weight * _Points[g][m][drawn];
                }
            }
        }

        // Variance of the difference of two models, from the differences item by item.
        internal double Variance(int first, int second)
        {
            double ret = 0;
            for (int g = 0; g < _Points.Count; g++)
            {
                int items = _Points[g][first].Length;
                double[] differences = Enumerable.Range(0, items).Select(i => _Points[g][first][i] - _Points[g][second][i]).ToArray();
                double mean = differences.Average();
                if (items > 1) ret += _Weights[g] * _Weights[g] * differences.Sum(d => (d - mean) * (d - mean)) / (items - 1) / items;
            }
            return ret;
        }

        private static double Points(BenchmarkItemResult item)
        {
            return item.Points ?? (item.Correct ? 1 : 0);
        }
    }
}
