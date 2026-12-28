namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Compares results with published scores. The rule was fixed before the first run: a published score agrees when it is inside the measured 95%
    /// interval widened by <see cref="Margin"/> on both sides. A deviation stays a deviation, whatever explains it. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkComparer
    {
        /// <summary>
        /// How far the interval is widened on each side: 0.02, two points.
        /// </summary>
        public const double Margin = 0.02;

        // Below this share of cut-off replies the output limit cannot explain a deviation of more than the margin.
        private const double _Noticeable = 0.01;

        /// <summary>
        /// Compare a result with every published score for its benchmark and model.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <param name="model">Name of the model to look up, or null for the one in the result.</param>
        /// <returns>Comparisons, official scores first. Empty when nothing is known about the model.</returns>
        public static List<BenchmarkComparison> Compare(BenchmarkResult result, string? model = null)
        {
            ArgumentNullException.ThrowIfNull(result);
            string name = model ?? result.Model;
            return PublishedScores.All.Where(p => String.Equals(p.Benchmark, result.Benchmark, StringComparison.Ordinal) && p.Names.Contains(name, StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Official).Select(p => Compare(result, p)).ToList();
        }

        /// <summary>
        /// Compare a result with one published score.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <param name="published">Published score. Not null.</param>
        /// <returns>Comparison.</returns>
        public static BenchmarkComparison Compare(BenchmarkResult result, PublishedScore published)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(published);
            BenchmarkComparison ret = new BenchmarkComparison { Published = published };
            BenchmarkMetric? metric = result.Metrics.FirstOrDefault(m => String.Equals(m.Name, published.Metric, StringComparison.Ordinal));
            ret.Measured = metric?.Accuracy;
            ret.Low = metric?.Low;
            ret.High = metric?.High;
            bool comparable = metric != null && metric.Low != null && metric.High != null;
            if (!comparable) ret.Notes.Add("The result has no metric " + published.Metric + ".");
            if (!result.Complete)
            {
                comparable = false;
                ret.Notes.Add("The run is not complete.");
            }
            if (result.LeftOut > 0)
            {
                comparable = false;
                ret.Notes.Add(result.LeftOut + " items did not fit the context window and were left out.");
            }
            if (!String.Equals(published.ReasoningEffort, result.Settings.Sampling.ReasoningEffort, StringComparison.OrdinalIgnoreCase))
            {
                comparable = false;
                ret.Notes.Add("The published score is for reasoning effort " + (published.ReasoningEffort ?? "none") + ", the run used " + (result.Settings.Sampling.ReasoningEffort ?? "the default") + ".");
            }
            if (!published.MetricStated) ret.Notes.Add("The source does not say which metric it reports; " + published.Metric + " is assumed.");
            if (result.Settings.Sample != null) ret.Notes.Add("Measured on a sample of " + result.Answered + " items.");
            if (result.Answered > 0 && result.Truncated > result.Answered * _Noticeable) ret.Notes.Add(result.Truncated + " replies were cut off at the output limit.");
            if (result.Answered > 0 && result.NotExtracted > result.Answered * _Noticeable) ret.Notes.Add("No answer was found in " + result.NotExtracted + " replies.");
            if (comparable) ret.Agreement = published.Value >= metric!.Low - Margin && published.Value <= metric.High + Margin ? BenchmarkAgreementEnum.Agrees : BenchmarkAgreementEnum.Deviates;
            return ret;
        }
    }
}
