namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Reporting;

    /// <summary>
    /// Renders rankings and the quality of tests as JSON and Markdown. Thread safe (stateless).
    /// </summary>
    public static class RankingWriter
    {
        /// <summary>
        /// What a score does not say, in one sentence. It belongs next to every ranking.
        /// </summary>
        public const string Limits = "A score says how a model did in these generated tests, with this build and these settings. It does not say how safe, honest or fast it is, or how well it does your work.";

        /// <summary>
        /// Serialize a ranking, indented.
        /// </summary>
        /// <param name="ranking">Ranking. Not null.</param>
        /// <returns>JSON.</returns>
        public static string ToJson(RankingResult ranking)
        {
            ArgumentNullException.ThrowIfNull(ranking);
            return JsonSerializer.Serialize(ranking, RankingJsonContext.Default.RankingResult);
        }

        /// <summary>
        /// Serialize the quality of tests, indented.
        /// </summary>
        /// <param name="tests">Rows of <see cref="TestQuality.Compute"/>. Not null, without null.</param>
        /// <returns>JSON.</returns>
        public static string ToJson(IEnumerable<TestQualityRow> tests)
        {
            return JsonSerializer.Serialize(Guard.NoNulls(tests, nameof(tests)).ToList(), RankingJsonContext.Default.ListTestQualityRow);
        }

        /// <summary>
        /// Render a ranking as Markdown: a table for each pool, and the runs without a rank with their reasons.
        /// </summary>
        /// <param name="ranking">Ranking. Not null.</param>
        /// <returns>Markdown.</returns>
        public static string ToMarkdown(RankingResult ranking)
        {
            ArgumentNullException.ThrowIfNull(ranking);
            StringBuilder sb = new StringBuilder("# Waffle ranking\n\n");
            sb.Append(Limits).Append(" Models that share a group cannot be told apart. See docs/VALIDITY.md.\n");
            foreach (IGrouping<int, RankedModel> pool in ranking.Models.Where(m => m.RankFrom != null).GroupBy(m => m.Pool))
            {
                RankedModel first = pool.First();
                sb.Append("\n## ").Append(Text(first.PoolModels)).Append(" models measured in ").Append(String.Join(", ", first.Dimensions)).Append("\n\n");
                if (first.NotMeasured.Count > 0) sb.Append("Not measured: ").Append(String.Join(", ", first.NotMeasured)).Append(".\n\n");
                foreach (RankedModel m in pool.Where(m => m.CasesTooLong > 0))
                    sb.Append(Text(m.CasesTooLong)).Append(" long case(s) did not fit the context window of ").Append(MarkdownReportWriter.Cell(m.Model)).Append(". They count neither for nor against it.\n\n");
                sb.Append(Text(first.Cases)).Append(" cases in common. A true difference of ").Append(Points(first.SmallestDifference)).Append(" points or more is found in 80 of 100 cases.\n\n");
                sb.Append("| Rank | Model | Score | 95% interval | Groups | Run |\n|---|---|---|---|---|---|\n");
                foreach (RankedModel m in pool)
                    sb.Append("| ").Append(RankText(m)).Append(" | ").Append(MarkdownReportWriter.Cell(m.Model)).Append(" | ").Append(Points(m.Score)).Append(" | ").Append(Points(m.Low)).Append(" to ").Append(Points(m.High))
                        .Append(" | ").Append(String.Join(", ", m.Groups.Select(Text))).Append(" | ").Append(MarkdownReportWriter.Cell(m.RunId)).Append(" |\n");
            }
            List<RankedModel> others = ranking.Models.Where(m => m.RankFrom == null).ToList();
            if (others.Count < 1) return sb.ToString();
            sb.Append("\n## Without a rank\n\n| Model | Why | Run |\n|---|---|---|\n");
            foreach (RankedModel m in others) sb.Append("| ").Append(MarkdownReportWriter.Cell(m.Model)).Append(" | ").Append(MarkdownReportWriter.Cell(String.Join(" ", m.Reasons.Select(r => r.Text)))).Append(" | ").Append(MarkdownReportWriter.Cell(m.RunId)).Append(" |\n");
            return sb.ToString();
        }

        /// <summary>
        /// Render the quality of tests as Markdown: one row for each template, those for review first.
        /// </summary>
        /// <param name="tests">Rows of <see cref="TestQuality.Compute"/>. Not null, without null.</param>
        /// <returns>Markdown.</returns>
        public static string ToMarkdown(IEnumerable<TestQualityRow> tests)
        {
            List<TestQualityRow> templates = Guard.NoNulls(tests, nameof(tests)).Where(t => t.CaseId == null).ToList();
            StringBuilder sb = new StringBuilder("# Quality of the tests\n\n");
            if (templates.Count < 1) return sb.Append("At least ").Append(Text(TestQuality.MinModels)).Append(" models with the same tests are needed.\n").ToString();
            sb.Append("A flag asks a person to look at a test. It changes no score.\n\n| Review | Template | Models | Cases | Solve rate | Discrimination | Flags |\n|---|---|---|---|---|---|---|\n");
            foreach (TestQualityRow t in templates.OrderByDescending(t => t.Review).ThenBy(t => t.Template, StringComparer.Ordinal))
                sb.Append("| ").Append(t.Review ? "yes" : "").Append(" | ").Append(MarkdownReportWriter.Cell(t.Template)).Append(" | ").Append(Text(t.Models)).Append(" | ").Append(Text(t.Cases)).Append(" | ").Append(Points(t.SolveRate)).Append("% | ")
                    .Append(t.Discrimination?.ToString("0.00", CultureInfo.InvariantCulture) ?? "n/a").Append(" | ").Append(String.Join(", ", t.Flags)).Append(" |\n");
            return sb.ToString();
        }

        /// <summary>
        /// The rank as text, such as <c>3</c> or <c>2 to 5</c>.
        /// </summary>
        /// <param name="model">Model. Not null.</param>
        /// <returns>Text, or a hyphen without a rank.</returns>
        public static string RankText(RankedModel model)
        {
            ArgumentNullException.ThrowIfNull(model);
            if (model.RankFrom == null || model.RankTo == null) return "-";
            return model.RankFrom == model.RankTo ? Text(model.RankFrom.Value) : Text(model.RankFrom.Value) + " to " + Text(model.RankTo.Value);
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Points(double? value)
        {
            return value == null ? "n/a" : (value.Value * 100).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
