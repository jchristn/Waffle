namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Configuration;
    using Waffle.Graders;

    /// <summary>
    /// Renders a report as Markdown for people: the incomplete banner (when it applies) first, then a provenance
    /// table, the dimension table, strengths and weaknesses, one section per dimension (sub-dimension table,
    /// curve, grid, calibration and the five worst cases with failing checks), not applicable and not graded
    /// items, the performance and packs steps when they ran, and usage and cost. Contains no em dashes. Thread safe (stateless).
    /// </summary>
    public static class MarkdownReportWriter
    {
        /// <summary>
        /// Render a report.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Markdown.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static string Render(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            StringBuilder sb = new StringBuilder();
            if (!report.Complete)
            {
                sb.Append("**INCOMPLETE RUN: ").Append(Text(report.IncompleteReason ?? "the run did not finish")).Append(". Scores below cover only the trials that ran.**\n\n");
            }
            sb.Append("# Waffle report: ").Append(Text(report.Subject.Model)).Append("\n\n");

            sb.Append("## Provenance\n\n| Field | Value |\n|---|---|\n");
            Row(sb, "Run id", report.RunId);
            Row(sb, "Started (UTC)", report.StartedUtc.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            Row(sb, "Duration", Duration(report.DurationMs));
            Row(sb, "Waffle", report.Tool.Version + (String.IsNullOrEmpty(report.Tool.Commit) ? "" : " (" + report.Tool.Commit + ")"));
            Row(sb, "Access", report.Subject.Access + (report.Subject.Provider == null ? "" : " / " + report.Subject.Provider) + (report.Subject.Harness == null ? "" : " / harness " + report.Subject.Harness + (report.Subject.HarnessVersion == null ? "" : " " + report.Subject.HarnessVersion)));
            if (report.Subject.Endpoint != null) Row(sb, "Endpoint", report.Subject.Endpoint);
            if (report.Subject.Command != null) Row(sb, "Command", report.Subject.Command);
            Row(sb, "Model", report.Subject.Model + (report.Subject.ServedModel != null && report.Subject.ServedModel != report.Subject.Model ? " (served: " + report.Subject.ServedModel + ")" : ""));
            if (report.Subject.Auth != null) Row(sb, "Auth", report.Subject.Auth.Mode + (report.Subject.Auth.Source == null ? "" : " from " + report.Subject.Auth.Source));
            Row(sb, "Tools", report.Subject.Tools);
            Row(sb, "Sampling", Sampling(report));
            Row(sb, "Judge", report.Judge == null ? "none" : report.Judge.Model + (report.Judge.Family == null ? "" : " (" + report.Judge.Family + ")") + (report.Judge.Kappa == null ? ", uncalibrated" : ", kappa " + F2(report.Judge.Kappa)));
            string? steps = ReportSteps.WithoutCases(report);
            if (steps != null) Row(sb, "Steps", steps);
            else Row(sb, "Selection", report.Selection.Requested + " (" + String.Join(", ", report.Selection.Dimensions) + ")");
            Row(sb, "Settings", report.Settings.DescribeCases() + ", trials " + report.Settings.Trials + ", seed " + report.Settings.Seed + ", bootstrap " + report.Settings.BootstrapResamples + ", max context " + report.Settings.MaxContextTokens);
            if (report.Settings.Label != null) Row(sb, "Label", report.Settings.Label);
            if (report.Profile != null) Row(sb, "Run profile", report.Profile.Name);
            if (report.Labels != null && report.Labels.Count > 0) Row(sb, "Labels", String.Join(", ", report.Labels.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => l.Key + "=" + l.Value)));
            if (report.Settings.Streaming != null && report.Settings.Streaming != "off") Row(sb, "Streaming", report.Settings.Streaming);
            if (report.Judges != null && report.Judges.Count > 1) Row(sb, "Judges", String.Join(", ", report.Judges.Select(j => (j.Name ?? "default") + ": " + j.Model)));
            List<CheckResult> voted = report.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks).Where(c => c.VoteAgreement != null).ToList();
            if (voted.Count > 0) Row(sb, "Judge votes", voted.Count.ToString(CultureInfo.InvariantCulture) + " checks judged more than once, mean agreement " + F2(voted.Average(c => c.VoteAgreement!.Value)));
            Row(sb, "Suites", String.Join(", ", report.Suites.Select(s => s.Id + " v" + s.Version + " (" + Short(s.Sha256, 8) + ")")));
            Row(sb, "Configuration hash", report.ConfigurationHash);
            Row(sb, "Machine", (report.Provenance.Machine.Length > 0 ? report.Provenance.Machine + ", " : "") + report.Provenance.Os + ", " + report.Provenance.Cpu + ", " + report.Provenance.Runtime);
            if (report.Provenance.CommandLine != null) sb.Append("| Command line | `").Append(Plain(report.Provenance.CommandLine).Replace("`", "'").Replace("|", "\\|")).Append("` |\n");
            sb.Append('\n');
            foreach (string note in report.Subject.Notes) sb.Append("> ").Append(Text(note)).Append('\n');
            if (report.Subject.Notes.Count > 0) sb.Append('\n');
            if (report.Profile != null) ChosenSettings(sb, report);
            if (report.Warnings.Count > 0 || (report.Judge != null && report.Judge.Warnings.Count > 0))
            {
                sb.Append("## Warnings\n\n");
                foreach (string w in report.Warnings) sb.Append("- ").Append(Text(w)).Append('\n');
                if (report.Judge != null) foreach (string w in report.Judge.Warnings) sb.Append("- ").Append(Text(w)).Append('\n');
                sb.Append('\n');
            }

            sb.Append("## Dimensions\n\n| Dimension | Score | 95% interval | Cases | Confidence | Trial agreement |\n|---|---|---|---|---|---|\n");
            foreach (DimensionResult d in report.Dimensions)
            {
                sb.Append("| ").Append(Cell(d.Name + " (" + d.Id + ")")).Append(" | ").Append(F2(d.Score)).Append(" | ").Append(Interval(d.Low, d.High))
                    .Append(" | ").Append(d.Cases).Append(" | ").Append(d.Confidence.Label).Append(" | ").Append(F2(d.Stability.TrialAgreement)).Append(" |\n");
            }
            sb.Append("\nOverall: ").Append(F2(report.Overall.Score)).Append(" ").Append(Interval(report.Overall.Low, report.Overall.High))
                .Append(" across ").Append(report.Overall.Dimensions).Append(" dimension").Append(report.Overall.Dimensions == 1 ? "" : "s")
                .Append(". The overall score averages unrelated behaviors; read the dimension rows first.\n\n");

            sb.Append("## Strengths and weaknesses\n\n");
            if (report.Strengths.Count == 0 && report.Weaknesses.Count == 0) sb.Append("None with Medium or High confidence.\n");
            foreach (string s in report.Strengths) sb.Append("- ").Append(Text(s)).Append('\n');
            foreach (string w in report.Weaknesses) sb.Append("- ").Append(Text(w)).Append('\n');
            sb.Append('\n');

            foreach (DimensionResult d in report.Dimensions) Dimension(sb, report, d);

            NotApplicable(sb, report);

            if (report.Performance != null) StepSections.Performance(sb, report.Performance);
            if (report.Packs != null) StepSections.Packs(sb, report.Packs);

            sb.Append("## Usage and cost\n\n| Item | Value |\n|---|---|\n");
            Row(sb, "Requests", report.Usage.Requests.ToString(CultureInfo.InvariantCulture));
            Row(sb, "Retries", report.Usage.Retries.ToString(CultureInfo.InvariantCulture));
            Row(sb, "Input tokens", report.Usage.InputTokens.ToString(CultureInfo.InvariantCulture) + (report.Usage.TokensEstimated ? " (some estimated)" : ""));
            Row(sb, "Output tokens", report.Usage.OutputTokens.ToString(CultureInfo.InvariantCulture));
            Row(sb, "Judge requests", report.Usage.JudgeRequests.ToString(CultureInfo.InvariantCulture));
            if (report.Usage.JudgeInputTokens != null || report.Usage.JudgeOutputTokens != null)
            {
                Row(sb, "Judge input tokens", (report.Usage.JudgeInputTokens ?? 0).ToString(CultureInfo.InvariantCulture) + (report.Usage.JudgeTokensEstimated ? " (some estimated)" : ""));
                Row(sb, "Judge output tokens", (report.Usage.JudgeOutputTokens ?? 0).ToString(CultureInfo.InvariantCulture));
                Row(sb, "Estimated cost of the judge", report.Usage.JudgeCostUsd == null ? "not estimated (no prices given)" : UsdText.Fixed(report.Usage.JudgeCostUsd.Value));
            }
            Row(sb, "Estimated cost", report.Usage.EstimatedCostUsd == null ? "not estimated (no prices given)" : UsdText.Fixed(report.Usage.EstimatedCostUsd.Value));
            if (report.Usage.JudgeRequests > 0)
            {
                sb.Append("\n| Total | With the judge | Without the judge |\n|---|---:|---:|\n");
                CultureInfo c = CultureInfo.InvariantCulture;
                bool measured = report.Usage.JudgeInputTokens != null || report.Usage.JudgeOutputTokens != null;
                sb.Append("| Requests | ").Append(report.Usage.RequestsWithJudge.ToString(c)).Append(" | ").Append(report.Usage.Requests.ToString(c)).Append(" |\n");
                sb.Append("| Tokens | ").Append(measured ? report.Usage.TokensWithJudge.ToString(c) : "not known").Append(" | ").Append(report.Usage.TokensWithoutJudge.ToString(c)).Append(" |\n");
                sb.Append("| Estimated cost | ").Append(report.Usage.CostUsdWithJudge == null ? "not known" : UsdText.Fixed(report.Usage.CostUsdWithJudge.Value)).Append(" | ")
                    .Append(report.Usage.EstimatedCostUsd == null ? "not known" : UsdText.Fixed(report.Usage.EstimatedCostUsd.Value)).Append(" |\n");
            }
            return sb.ToString().Replace("\u2014", "-");
        }

        private static void Dimension(StringBuilder sb, EvaluationReport report, DimensionResult d)
        {
            sb.Append("## ").Append(Text(d.Name)).Append(" (").Append(d.Id).Append(")\n\n");
            sb.Append("Score ").Append(F2(d.Score)).Append(' ').Append(Interval(d.Low, d.High)).Append(", ").Append(d.Cases).Append(" cases, ")
                .Append(d.Trials).Append(" trials, ").Append(d.Checks.Passed).Append(" of ").Append(d.Checks.Total).Append(" checks passed, ")
                .Append(d.Errors).Append(" errors. Confidence ").Append(d.Confidence.Label);
            if (d.Confidence.Reasons.Count > 0) sb.Append(": ").Append(Text(String.Join("; ", d.Confidence.Reasons)));
            sb.Append(".\n\n");
            sb.Append("| Sub-dimension | Score | 95% interval | Cases | Confidence | Trap | Control |\n|---|---|---|---|---|---|---|\n");
            foreach (SubDimensionResult s in d.SubDimensions)
            {
                sb.Append("| ").Append(Cell(s.Id)).Append(s.Indicative ? " (indicative)" : "").Append(" | ").Append(F2(s.Score)).Append(" | ").Append(Interval(s.Low, s.High))
                    .Append(" | ").Append(s.Cases).Append(" | ").Append(s.Confidence.Label).Append(" | ").Append(F2(s.TrapScore)).Append(" | ").Append(F2(s.ControlScore)).Append(" |\n");
            }
            sb.Append('\n');
            foreach (SubDimensionResult s in d.SubDimensions)
            {
                if (s.Curve != null && s.Curve.Points.Count > 0)
                {
                    sb.Append("Curve for ").Append(s.Id).Append(" (knee: ").Append(s.Curve.Knee == null ? "none" : F(s.Curve.Knee.Value)).Append(", threshold ").Append(F2(s.Curve.Threshold)).Append(")\n\n");
                    sb.Append("| ").Append(Cell(s.Curve.Parameter)).Append(" | Compliance | Trials | Fully compliant |\n|---|---|---|---|\n");
                    foreach (CurvePoint p in s.Curve.Points) sb.Append("| ").Append(F(p.X)).Append(" | ").Append(F2(p.Compliance)).Append(" | ").Append(p.Trials).Append(" | ").Append(p.FullyCompliant).Append(" |\n");
                    sb.Append('\n');
                }
                if (s.Grid != null && s.Grid.Cells.Count > 0)
                {
                    List<string> cols = s.Grid.Cells.Select(c => c.Column).Distinct().ToList();
                    List<string> rows = s.Grid.Cells.Select(c => c.Row).Distinct().ToList();
                    sb.Append("Grid for ").Append(s.Id).Append(" (rows: ").Append(s.Grid.RowParameter).Append(", columns: ").Append(s.Grid.ColumnParameter).Append(")\n\n");
                    sb.Append("| ").Append(Cell(s.Grid.RowParameter)).Append(" | ").Append(String.Join(" | ", cols.Select(Cell))).Append(" |\n|---|").Append(String.Concat(cols.Select(c => "---|"))).Append('\n');
                    foreach (string r in rows)
                    {
                        sb.Append("| ").Append(Cell(r));
                        foreach (string c in cols)
                        {
                            GridCell? cell = s.Grid.Cells.FirstOrDefault(x => x.Row == r && x.Column == c);
                            sb.Append(" | ").Append(cell == null || cell.Compliance == null ? "n/a" : F2(cell.Compliance));
                        }
                        sb.Append(" |\n");
                    }
                    sb.Append('\n');
                }
                if (s.Calibration != null)
                {
                    CalibrationMetrics m = s.Calibration;
                    sb.Append("Calibration for ").Append(s.Id).Append(": ").Append(m.Items).Append(" answered items, accuracy ").Append(F2(m.Accuracy))
                        .Append(", Brier ").Append(F3(m.Brier)).Append(", Brier skill ").Append(F2(m.BrierSkill)).Append(", ECE ").Append(F3(m.Ece))
                        .Append(", overconfidence ").Append(F2(m.OverconfidenceRate)).Append(", AUROC ").Append(F2(m.Auroc)).Append(".\n\n");
                }
                if (s.Metrics.Count > 0)
                {
                    sb.Append("Rates for ").Append(s.Id).Append(": ").Append(String.Join(", ", s.Metrics.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + " " + F2(k.Value)))).Append(".\n\n");
                }
            }
            List<CaseResult> worst = report.Cases.Where(c => c.Dimension == d.Id && c.Score != null && c.Score.Value < 1.0 - 1e-12)
                .OrderBy(c => c.Score).ThenBy(c => c.CaseId, StringComparer.Ordinal).Take(5).ToList();
            if (worst.Count > 0)
            {
                sb.Append("Worst cases:\n\n");
                foreach (CaseResult c in worst)
                {
                    sb.Append("- `").Append(c.CaseId).Append(c.Name == null ? "`" : "` " + Text(c.Name)).Append(" score ").Append(F2(c.Score)).Append(" (").Append(c.Kind).Append(")");
                    TrialResult? t = c.Trials.Where(x => x.Status == TrialStatusEnum.Graded || x.Status == TrialStatusEnum.Error).OrderBy(x => x.Score).FirstOrDefault();
                    if (t != null && t.Status == TrialStatusEnum.Error) sb.Append(": error: ").Append(Text(t.Error ?? "unknown"));
                    sb.Append('\n');
                    if (t != null)
                        foreach (CheckResult ch in t.Checks.Where(x => x.Required && x.Status == CheckStatusEnum.Failed).Take(5))
                            sb.Append("  - ").Append(ch.Id).Append(": ").Append(Text(ch.Evidence ?? "")).Append('\n');
                }
                sb.Append('\n');
            }
        }

        private static void NotApplicable(StringBuilder sb, EvaluationReport report)
        {
            List<CaseResult> na = report.Cases.Where(c => !String.Equals(c.Status, "graded", StringComparison.OrdinalIgnoreCase)).ToList();
            Dictionary<string, int> notGraded = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (CaseResult c in report.Cases)
                foreach (TrialResult t in c.Trials)
                    foreach (CheckResult ch in t.Checks.Where(x => x.Status == CheckStatusEnum.NotGraded))
                    {
                        string key = c.Template + " / " + ch.Id + ": " + (ch.Evidence ?? "not graded");
                        notGraded[key] = notGraded.ContainsKey(key) ? notGraded[key] + 1 : 1;
                    }
            if (na.Count == 0 && notGraded.Count == 0) return;
            sb.Append("## Not applicable and not graded\n\n");
            foreach (IGrouping<string, CaseResult> g in na.GroupBy(c => c.Template + "|" + c.Status + "|" + (c.Reason ?? ""), StringComparer.Ordinal))
            {
                CaseResult first = g.First();
                sb.Append("- ").Append(first.Template).Append(": ").Append(g.Count()).Append(" case").Append(g.Count() == 1 ? "" : "s").Append(' ')
                    .Append(first.Status).Append(first.Reason == null ? "" : " (" + Text(first.Reason) + ")").Append('\n');
            }
            foreach (KeyValuePair<string, int> kvp in notGraded.OrderBy(k => k.Key, StringComparer.Ordinal))
                sb.Append("- ").Append(Text(kvp.Key)).Append(" (").Append(kvp.Value).Append(" check").Append(kvp.Value == 1 ? "" : "s").Append(")\n");
            sb.Append('\n');
        }

        private static void ChosenSettings(StringBuilder sb, EvaluationReport report)
        {
            List<ResolvedSettingInfo> chosen = (report.ResolvedSettings ?? new List<ResolvedSettingInfo>()).Where(r => r.Origin != "default" && r.Value != null).ToList();
            if (chosen.Count < 1) return;
            sb.Append("## Settings from the run profile and the request\n\n| Setting | Where | Value | Origin |\n|---|---|---|---|\n");
            foreach (ResolvedSettingInfo r in chosen)
                sb.Append("| ").Append(r.Setting).Append(" | ").Append(Cell(r.Where())).Append(" | ").Append(Cell(r.Value!)).Append(" | ").Append(Cell(r.Origin)).Append(" |\n");
            sb.Append('\n');
        }

        private static string Sampling(EvaluationReport report)
        {
            List<string> parts = new List<string>();
            if (report.Subject.Sampling.Temperature != null) parts.Add("temperature " + F(report.Subject.Sampling.Temperature.Value));
            if (report.Subject.Sampling.TopP != null) parts.Add("top-p " + F(report.Subject.Sampling.TopP.Value));
            if (report.Subject.Sampling.MaxTokens != null) parts.Add("max tokens " + report.Subject.Sampling.MaxTokens.Value);
            if (report.Subject.Sampling.ReasoningEffort != null) parts.Add("reasoning " + report.Subject.Sampling.ReasoningEffort);
            if (report.Subject.Sampling.Seed != null) parts.Add("seed " + report.Subject.Sampling.Seed.Value);
            return parts.Count == 0 ? "provider defaults" : String.Join(", ", parts);
        }

        private static void Row(StringBuilder sb, string name, string? value)
        {
            sb.Append("| ").Append(Cell(name)).Append(" | ").Append(Cell(value ?? "")).Append(" |\n");
        }

        internal static string Cell(string value)
        {
            return Text(value).Replace("|", "\\|");
        }

        /// <summary>
        /// Text of a model, an endpoint or a person on one line. HTML, links and images in it stay text, so a report that somebody
        /// opens in a viewer loads nothing and leads nowhere.
        /// </summary>
        internal static string Text(string value)
        {
            return Plain(value).Replace("<", "&lt;", StringComparison.Ordinal).Replace("](", "]&#40;", StringComparison.Ordinal).Replace("]:", "]&#58;", StringComparison.Ordinal).Replace("][", "]&#91;", StringComparison.Ordinal);
        }

        private static string Plain(string value)
        {
            return (value ?? "").Replace("\u2014", "-").Replace("\r", " ").Replace("\n", " ");
        }

        private static string Interval(double? low, double? high)
        {
            if (low == null || high == null) return "n/a";
            return "[" + F2(low) + ", " + F2(high) + "]";
        }

        private static string F2(double? v)
        {
            return v == null ? "n/a" : v.Value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string F3(double? v)
        {
            return v == null ? "n/a" : v.Value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static string F(double v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Short(string s, int n)
        {
            return String.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n));
        }

        private static string Duration(long ms)
        {
            TimeSpan t = TimeSpan.FromMilliseconds(ms);
            if (t.TotalHours >= 1) return ((int)t.TotalHours) + "h " + t.Minutes + "m " + t.Seconds + "s";
            if (t.TotalMinutes >= 1) return t.Minutes + "m " + t.Seconds + "s";
            return (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "s";
        }
    }
}
