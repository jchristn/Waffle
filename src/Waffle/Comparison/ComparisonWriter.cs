namespace Waffle.Comparison
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// Renders comparisons as JSON and Markdown. The Markdown ends with a final "RESULT: PASS" or
    /// "RESULT: REGRESSION" line. Thread safe (stateless).
    /// </summary>
    public static class ComparisonWriter
    {
        /// <summary>
        /// Serialize a comparison, indented.
        /// </summary>
        /// <param name="comparison">Comparison. Not null.</param>
        /// <returns>JSON.</returns>
        public static string ToJson(ComparisonReport comparison)
        {
            ArgumentNullException.ThrowIfNull(comparison);
            return JsonSerializer.Serialize(comparison, ComparisonJsonContext.Default.ComparisonReport);
        }

        /// <summary>
        /// Parse a comparison.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>Comparison.</returns>
        /// <exception cref="Waffle.Exceptions.ReportFormatException">Invalid JSON.</exception>
        public static ComparisonReport FromJson(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            try
            {
                return JsonSerializer.Deserialize(json, ComparisonJsonContext.Default.ComparisonReport) ?? throw new Waffle.Exceptions.ReportFormatException("The comparison is null.");
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException || ex is Waffle.Exceptions.WaffleConfigurationException)
            {
                throw new Waffle.Exceptions.ReportFormatException("Invalid comparison JSON: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Render a comparison as Markdown.
        /// </summary>
        /// <param name="comparison">Comparison. Not null.</param>
        /// <returns>Markdown.</returns>
        public static string ToMarkdown(ComparisonReport comparison)
        {
            ArgumentNullException.ThrowIfNull(comparison);
            StringBuilder sb = new StringBuilder();
            sb.Append("# Waffle comparison\n\n");
            sb.Append("Baseline: ").Append(comparison.BaselineModel).Append(" (").Append(comparison.BaselineRunId).Append(")\n\n");
            sb.Append("Candidate: ").Append(comparison.CandidateModel).Append(" (").Append(comparison.CandidateRunId).Append(")\n\n");
            sb.Append("Tolerance ").Append(F(comparison.Options.Tolerance)).Append(", ").Append(comparison.Options.BootstrapResamples).Append(" paired bootstrap resamples. A change is significant only when the interval excludes zero, at least ").Append(comparison.Options.MinMatchedCases).Append(" cases matched, and a paired sign test over the cases that changed gives p below ").Append(F(comparison.Options.Alpha)).Append(".\n\n");
            foreach (string w in comparison.Warnings) sb.Append("- Warning: ").Append(w.Replace("\u2014", "-")).Append('\n');
            if (comparison.Warnings.Count > 0) sb.Append('\n');
            sb.Append("| Dimension | Baseline | Candidate | Delta | 95% interval | Cases | Verdict |\n|---|---|---|---|---|---|---|\n");
            foreach (DimensionComparison d in comparison.Dimensions) Row(sb, d);
            if (comparison.SubDimensions.Count > 0)
            {
                sb.Append("\n| Sub-dimension | Baseline | Candidate | Delta | 95% interval | Cases | Verdict |\n|---|---|---|---|---|---|---|\n");
                foreach (DimensionComparison d in comparison.SubDimensions) Row(sb, d);
            }
            if (comparison.SettingDifferences.Count > 0)
            {
                sb.Append("\n| Setting that differs | Where | Baseline | Candidate |\n|---|---|---|---|\n");
                foreach (SettingDifference d in comparison.SettingDifferences)
                    sb.Append("| ").Append(d.Setting).Append(" | ").Append(Cell(d.Where())).Append(" | ").Append(Cell(d.Baseline)).Append(" | ").Append(Cell(d.Candidate)).Append(" |\n");
            }
            sb.Append("\nRESULT: ").Append(comparison.Regression ? "REGRESSION" : "PASS").Append('\n');
            return sb.ToString();
        }

        private static void Row(StringBuilder sb, DimensionComparison d)
        {
            string verdict = d.Regression ? "regression" : d.Improvement ? "improvement" : d.Significant ? "significant, within tolerance" : d.TooFewCases ? "too few cases to tell" : "no significant change";
            sb.Append("| ").Append(d.Id).Append(" | ").Append(F(d.Baseline)).Append(" | ").Append(F(d.Candidate)).Append(" | ").Append(Signed(d.Delta))
                .Append(" | ").Append(d.Low == null || d.High == null ? "n/a" : "[" + Signed(d.Low) + ", " + Signed(d.High) + "]")
                .Append(" | ").Append(d.MatchedCases).Append(" | ").Append(verdict).Append(" |\n");
        }

        private static string Cell(string? text)
        {
            return text == null ? "not set" : text.Replace("|", "\\|", StringComparison.Ordinal).Replace("\u2014", "-").ReplaceLineEndings(" ");
        }

        private static string F(double? v)
        {
            return v == null ? "n/a" : v.Value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static string Signed(double? v)
        {
            return v == null ? "n/a" : (v.Value >= 0 ? "+" : "") + v.Value.ToString("0.000", CultureInfo.InvariantCulture);
        }
    }
}
