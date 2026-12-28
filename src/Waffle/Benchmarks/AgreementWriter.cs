namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Reporting;

    /// <summary>
    /// Writes comparisons of dimensions with public benchmarks. Thread safe (stateless).
    /// </summary>
    public static class AgreementWriter
    {
        /// <summary>
        /// The result as JSON.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>JSON.</returns>
        public static string ToJson(AgreementResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            return JsonSerializer.Serialize(result, BenchmarkJsonContext.Default.AgreementResult);
        }

        /// <summary>
        /// The result as Markdown.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Markdown.</returns>
        public static string ToMarkdown(AgreementResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            StringBuilder sb = new StringBuilder("# Waffle beside public benchmarks\n\n");
            sb.Append("Only the confirmation part supports a claim. Few models give wide intervals, and a wide interval proves nothing. See docs/BENCHMARK_PLAN.md.\n");
            if (result.Comparisons.Count < 1) sb.Append("\nNo two models have both a run of Waffle and results of a benchmark.\n");
            else
            {
                sb.Append("\n| Dimension | Benchmarks | Models | Spearman | Other tests | Other models | p | Kendall | Other models | Two models: agree, contradict, open | Verdict |\n|---|---|---|---|---|---|---|---|---|---|---|\n");
                foreach (AgreementComparison c in result.Comparisons)
                    sb.Append("| ").Append(c.Dimension).Append(" | ").Append(String.Join(", ", c.Benchmarks)).Append(" | ").Append(Part(c)).Append(" | ").Append(Value(c.Spearman?.Value)).Append(" | ").Append(Interval(c.Spearman?.TestsLow, c.Spearman?.TestsHigh)).Append(" | ")
                        .Append(Interval(c.Spearman?.ModelsLow, c.Spearman?.ModelsHigh)).Append(" | ").Append(c.Spearman?.PValue?.ToString("0.000", CultureInfo.InvariantCulture) ?? "-").Append(" | ").Append(Value(c.Kendall?.Value)).Append(" | ")
                        .Append(Interval(c.Kendall?.ModelsLow, c.Kendall?.ModelsHigh)).Append(" | ").Append(Count(c, AgreementPairEnum.Agrees)).Append(", ").Append(Count(c, AgreementPairEnum.Contradicts)).Append(", ").Append(Count(c, AgreementPairEnum.Open)).Append(" | ")
                        .Append(c.Part != AgreementPartEnum.Confirmation ? "no claim" : c.Verdict.ToString().ToLowerInvariant()).Append(" |\n");
            }
            foreach (AgreementComparison c in result.Comparisons.Where(c => c.Part != AgreementPartEnum.All)) Details(sb, c);
            if (result.Notes.Count < 1) return sb.ToString();
            sb.Append("\n## Left out\n\n");
            foreach (string note in result.Notes.Distinct(StringComparer.Ordinal)) sb.Append("- ").Append(note).Append('\n');
            return sb.ToString();
        }

        private static void Details(StringBuilder sb, AgreementComparison c)
        {
            sb.Append("\n## ").Append(c.Dimension).Append(" and ").Append(String.Join(", ", c.Benchmarks)).Append(", ").Append(c.Part.ToString().ToLowerInvariant()).Append("\n\n");
            sb.Append(Text(c.Cases)).Append(" cases of ").Append(Text(c.Templates)).Append(" templates, ").Append(Text(c.Items)).Append(" public items. The largest disagreements come first.\n\n");
            sb.Append("| Model | Waffle | Public | Rank in Waffle | Public rank |\n|---|---|---|---|---|\n");
            foreach (AgreementModel m in c.Models)
                sb.Append("| ").Append(MarkdownReportWriter.Cell(m.Model)).Append(" | ").Append(Points(m.Waffle)).Append(" | ").Append(Points(m.Public)).Append(" | ").Append(Rank(m.WaffleRank)).Append(" | ").Append(Rank(m.PublicRank)).Append(" |\n");
            List<AgreementModelPair> against = c.Pairs.Where(p => p.Verdict == AgreementPairEnum.Contradicts).OrderByDescending(p => Math.Abs(p.WaffleDifference) + Math.Abs(p.PublicDifference)).ToList();
            if (against.Count < 1) return;
            sb.Append("\nPairs that contradict:\n\n| First | Second | Difference in Waffle | Public difference |\n|---|---|---|---|\n");
            foreach (AgreementModelPair p in against)
                sb.Append("| ").Append(MarkdownReportWriter.Cell(p.First)).Append(" | ").Append(MarkdownReportWriter.Cell(p.Second)).Append(" | ").Append(Points(p.WaffleDifference)).Append(" (").Append(Points(p.WaffleLow)).Append(" to ").Append(Points(p.WaffleHigh)).Append(") | ")
                    .Append(Points(p.PublicDifference)).Append(" (").Append(Points(p.PublicLow)).Append(" to ").Append(Points(p.PublicHigh)).Append(") |\n");
        }

        private static string Part(AgreementComparison c)
        {
            return Text(c.Models.Count) + " " + c.Part.ToString().ToLowerInvariant();
        }

        private static string Count(AgreementComparison c, AgreementPairEnum verdict)
        {
            return Text(c.Pairs.Count(p => p.Verdict == verdict));
        }

        private static string Interval(double? low, double? high)
        {
            return low == null || high == null ? "-" : Value(low) + " to " + Value(high);
        }

        private static string Value(double? value)
        {
            return value?.ToString("0.00", CultureInfo.InvariantCulture) ?? "-";
        }

        private static string Points(double value)
        {
            return (value * 100).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string Rank(double value)
        {
            return value.ToString("0.#", CultureInfo.InvariantCulture);
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
