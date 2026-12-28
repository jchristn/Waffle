namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Benchmarks;

    /// <summary>
    /// Benchmarks, their results and comparisons as plain text. Thread safe (stateless).
    /// </summary>
    public static class BenchmarkText
    {
        /// <summary>
        /// The benchmarks with their sources and licenses.
        /// </summary>
        /// <param name="benchmarks">Benchmarks. Not null.</param>
        /// <returns>Text.</returns>
        public static string List(IReadOnlyList<BenchmarkDefinition> benchmarks)
        {
            CliGuard.NotNull(benchmarks, nameof(benchmarks));
            StringBuilder sb = new StringBuilder();
            foreach (BenchmarkDefinition b in benchmarks)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(b.Id).Append("  ").Append(b.Title).Append('\n');
                sb.Append("  Items     ").Append(Number(b.Items)).Append(b.DefaultSample == null ? "" : ", a run draws " + Number(b.DefaultSample.Value) + " unless told otherwise").Append('\n');
                sb.Append("  Source    ").Append(b.Homepage).Append('\n');
                sb.Append("  License   ").Append(b.License).Append('\n');
                sb.Append("  Cite      ").Append(b.Citation).Append('\n');
                sb.Append("  Prompts   ").Append(b.Prompting).Append('\n');
                sb.Append("  Data      ").Append(b.Files.Any(f => f.Url == null) ? "you supply " + String.Join(", ", b.Files.Select(f => f.Name)) + " with --dataset-file" : "waffle benchmark download " + b.Id).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// A result.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Text.</returns>
        public static string Result(BenchmarkResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            StringBuilder sb = new StringBuilder();
            sb.Append(result.Benchmark).Append("  ").Append(result.Model).Append("  ").Append(Number(result.Answered)).Append(" of ").Append(Number(result.Planned)).Append(" items").Append(result.Complete ? "" : ", INCOMPLETE").Append('\n');
            if (result.StopReason != null) sb.Append(result.StopReason).Append('\n');
            if (result.LeftOut > 0) sb.Append("  Left out, too long for the context window: ").Append(Number(result.LeftOut)).Append('\n');
            foreach (BenchmarkMetric m in result.Metrics)
                sb.Append("  ").Append(m.Name.PadRight(18)).Append(Percent(m.Accuracy)).Append("  95% interval ").Append(Percent(m.Low)).Append(" to ").Append(Percent(m.High)).Append(m.Correct == null ? "" : "  (" + Number(m.Correct.Value) + " of " + Number(m.Total) + ")").Append('\n');
            sb.Append("  Cut off ").Append(result.Truncated).Append(", empty ").Append(result.Empty).Append(", no answer found ").Append(result.NotExtracted).Append(", errors ").Append(result.Errors).Append(result.Repeated > 0 ? ", asked again after an error " + Number(result.Repeated) : "").Append('\n');
            return sb.ToString();
        }

        /// <summary>
        /// Comparisons of one result with published scores.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <param name="comparisons">Its comparisons. Not null.</param>
        /// <returns>Text.</returns>
        public static string Comparison(BenchmarkResult result, IReadOnlyList<BenchmarkComparison> comparisons)
        {
            ArgumentNullException.ThrowIfNull(result);
            CliGuard.NotNull(comparisons, nameof(comparisons));
            StringBuilder sb = new StringBuilder(Result(result));
            if (comparisons.Count < 1) sb.Append("  No published score is known for this model and benchmark.\n");
            foreach (BenchmarkComparison c in comparisons)
            {
                string verdict = c.Agreement == BenchmarkAgreementEnum.Agrees ? "AGREES" : c.Agreement == BenchmarkAgreementEnum.Deviates ? "DEVIATES" : "NOT COMPARABLE";
                sb.Append("  ").Append(verdict).Append("  published ").Append(Percent(c.Published.Value)).Append(", measured ").Append(Percent(c.Measured)).Append(" (").Append(c.Published.Metric).Append(")  ").Append(c.Published.Official ? "official" : "independent").Append(", ").Append(c.Published.Model).Append('\n');
                sb.Append("    Source: ").Append(c.Published.Source).Append(", ").Append(c.Published.Place).Append('\n');
                sb.Append("    Prompt: ").Append(c.Published.Prompt).Append(". Precision: ").Append(c.Published.Precision).Append(".\n");
                foreach (string note in c.Notes) sb.Append("    Note: ").Append(note).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// A line of progress.
        /// </summary>
        /// <param name="progress">Progress. Not null.</param>
        /// <returns>Line without its end.</returns>
        public static string Progress(BenchmarkProgress progress)
        {
            ArgumentNullException.ThrowIfNull(progress);
            return "[" + progress.Done + "/" + progress.Total + "] correct " + progress.Correct + (progress.Errors > 0 ? ", errors " + progress.Errors : "") + (progress.Message == null ? "" : ", " + progress.Message);
        }

        private static string Number(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string Percent(double? value)
        {
            return value == null ? "none" : (value.Value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
