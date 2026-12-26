namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Console;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Reporting;

    /// <summary>
    /// A report in tabs: Summary (dimension table with compliance bars and confidence badges, strengths and
    /// weaknesses), one tab per dimension (sub-dimension table, capacity curve, needle grid, worst cases), Performance and Packs when those steps ran, Usage and
    /// Provenance. Enter on a dimension row opens its tab.
    /// </summary>
    public class ReportScreen : ITuiScreen
    {
        private readonly WaffleTuiShell _Shell;
        private readonly EvaluationReport _Report;
        private readonly FramedStack _Root;
        private readonly TabView _Tabs;
        private readonly DataTable<DimensionResult> _Dimensions;

        /// <summary>
        /// The report shown. Never null.
        /// </summary>
        public EvaluationReport Report
        {
            get { return _Report; }
        }

        /// <summary>
        /// Path the report was read from, or null.
        /// </summary>
        public string? Path { get; }

        /// <summary>
        /// The tab view (Summary, dimensions, Usage, Provenance).
        /// </summary>
        public TabView Tabs
        {
            get { return _Tabs; }
        }

        /// <inheritdoc />
        public string Title
        {
            get { return "Report: " + _Report.Subject.Model + (String.IsNullOrEmpty(_Report.Settings.Label) ? "" : " (" + _Report.Settings.Label + ")"); }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="report">Report. Not null.</param>
        /// <param name="path">Path the report came from, or null.</param>
        /// <exception cref="ArgumentNullException">Shell or report is null.</exception>
        public ReportScreen(WaffleTuiShell shell, EvaluationReport report, string? path)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(report);
            _Shell = shell;
            _Report = report;
            Path = path;

            _Dimensions = new DataTable<DimensionResult>()
                .Column("Dimension", d => d.Id, true)
                .Column(TuiColumns.Fixed<DimensionResult>("Compliance", d => TuiText.Bar(d.Score, 12) + " " + TuiText.Score(d.Score), true, 18))
                .Column("95% interval", d => TuiText.Interval(d.Low, d.High), false)
                .Column("Cases", d => d.Cases.ToString(CultureInfo.InvariantCulture), true)
                .Column("Confidence", d => "[" + ConfidenceBadge.TextFor(d.Confidence.Label) + "]", true)
                .Column("Stability", d => TuiText.Score(d.Stability.TrialAgreement), false);
            _Dimensions.EmptyText = "No dimensions were evaluated.";
            _Dimensions.Bind(report.Dimensions);

            _Tabs = new TabView { StripFocusStop = true };
            _Tabs.Add("Summary", BuildSummary());
            foreach (DimensionResult dim in report.Dimensions)
                _Tabs.Add(dim.Id, new DimensionDetailScreen(shell, report, dim).Root);
            if (report.Performance != null) _Tabs.Add("Performance", BuildText(PerformanceText.Result(report.Performance)));
            if (report.Packs != null) _Tabs.Add("Packs", BuildText(PackResultText.Result(report.Packs)));
            _Tabs.Add("Usage", BuildUsage());
            _Tabs.Add("Provenance", BuildProvenance());

            _Dimensions.RowActivated += i =>
            {
                if (i >= 0 && i < report.Dimensions.Count) _Tabs.Activate(i + 1);
            };

            _Root = new FramedStack(SplitOrientation.Vertical).Add(Pad.Of(_Tabs), StackSize.Weighted(1, 5), TuiText.Plain(Title));
        }

        /// <summary>
        /// The overall line: score, interval and dimension count.
        /// </summary>
        /// <returns>Text.</returns>
        public string OverallText()
        {
            return "Overall " + TuiText.Score(_Report.Overall.Score) + " " + TuiText.Interval(_Report.Overall.Low, _Report.Overall.High)
                + " across " + _Report.Overall.Dimensions.ToString(CultureInfo.InvariantCulture) + " dimension(s). The average hides the point: read the weakest dimensions first.";
        }

        /// <inheritdoc />
        public void OnShown()
        {
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            return false;
        }

        private IWidget BuildSummary()
        {
            FramedStack stack = new FramedStack(SplitOrientation.Vertical);
            if (!_Report.Complete)
            {
                stack.Add(Pad.Of(new Label(Text.From("INCOMPLETE RUN: " + TuiText.Plain(_Report.IncompleteReason ?? "unknown reason")).Bold().Red())), StackSize.Fixed(1), null);
            }
            Label overall = new Label(ComplianceBar.ToStyledText(_Report.Overall.Score, _Report.Overall.Low, _Report.Overall.High, 20, 0.9, 0.6));
            stack.Add(Pad.Of(overall), StackSize.Fixed(1), "Overall");
            stack.Add(Pad.Of(_Dimensions), StackSize.Weighted(2, 4), "Dimensions (Enter opens one)");
            stack.Add(Pad.Of(new MarkdownView(StrengthsMarkdown())), StackSize.Weighted(1, 3), "Strengths and weaknesses");
            return stack;
        }

        private string StrengthsMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(OverallText());
            sb.AppendLine();
            if (_Report.Strengths.Count < 1 && _Report.Weaknesses.Count < 1) sb.AppendLine("No strengths or weaknesses at Medium or High confidence.");
            foreach (string s in _Report.Strengths) sb.AppendLine("- " + TuiText.Plain(s.StartsWith("Strong: ", StringComparison.Ordinal) ? s : "Strong: " + s));
            foreach (string w in _Report.Weaknesses) sb.AppendLine("- " + TuiText.Plain(w.StartsWith("Weak: ", StringComparison.Ordinal) ? w : "Weak: " + w));
            foreach (string w in _Report.Warnings) sb.AppendLine("- Warning: " + TuiText.Plain(w));
            return sb.ToString();
        }

        private static IWidget BuildText(string text)
        {
            StringBuilder sb = new StringBuilder("This step never enters a score.\n\n```\n");
            foreach (string line in text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')) sb.Append(TuiText.Plain(line).Replace("```", "` ` `", StringComparison.Ordinal)).Append('\n');
            return Pad.Of(new MarkdownView(sb.Append("```\n").ToString()));
        }

        private IWidget BuildUsage()
        {
            DefinitionList list = new DefinitionList();
            UsageSummary u = _Report.Usage;
            list.Set("Input tokens", TuiText.Count(u.InputTokens) + (u.TokensEstimated ? " (some estimated)" : ""));
            list.Set("Output tokens", TuiText.Count(u.OutputTokens));
            list.Set("Requests", TuiText.Count(u.Requests));
            list.Set("Retries", TuiText.Count(u.Retries));
            list.Set("Judge requests", TuiText.Count(u.JudgeRequests));
            if (u.JudgeInputTokens != null || u.JudgeOutputTokens != null)
            {
                list.Set("Judge input tokens", TuiText.Count(u.JudgeInputTokens ?? 0) + (u.JudgeTokensEstimated ? " (some estimated)" : ""));
                list.Set("Judge output tokens", TuiText.Count(u.JudgeOutputTokens ?? 0));
                list.Set("Judge cost", u.JudgeCostUsd == null ? "not estimated (no prices given)" : CliText.Usd(u.JudgeCostUsd.Value));
            }
            list.Set("Estimated cost", u.EstimatedCostUsd == null ? "not estimated (no prices given)" : CliText.Usd(u.EstimatedCostUsd.Value));
            if (u.JudgeRequests > 0)
            {
                list.Set("Requests with judge", TuiText.Count(u.RequestsWithJudge));
                if (u.JudgeInputTokens != null || u.JudgeOutputTokens != null)
                {
                    list.Set("Tokens with judge", TuiText.Count(u.TokensWithJudge));
                    list.Set("Tokens without judge", TuiText.Count(u.TokensWithoutJudge));
                }
                list.Set("Cost with judge", u.CostUsdWithJudge == null ? "not known (prices of the model or the judge are missing)" : CliText.Usd(u.CostUsdWithJudge.Value));
            }
            list.Set("Duration", TimeSpan.FromMilliseconds(_Report.DurationMs).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture));
            return list;
        }

        private IWidget BuildProvenance()
        {
            DefinitionList list = new DefinitionList();
            list.AddSection("Run");
            list.Set("Waffle", _Report.Tool.Version + (String.IsNullOrEmpty(_Report.Tool.Commit) ? "" : " (" + _Report.Tool.Commit + ")"));
            list.Set("Run id", _Report.RunId);
            list.Set("Started (UTC)", TuiText.Date(_Report.StartedUtc));
            list.Set("Complete", _Report.Complete ? "yes" : "no: " + TuiText.Plain(_Report.IncompleteReason));
            string? steps = ReportSteps.WithoutCases(_Report);
            list.Set(steps == null ? "Selection" : "Steps", steps ?? _Report.Selection.Requested);
            list.Set("Seed", _Report.Settings.Seed.ToString(CultureInfo.InvariantCulture));
            list.Set("Cases", _Report.Settings.DescribeCases());
            list.Set("Trials per case", _Report.Settings.Trials.ToString(CultureInfo.InvariantCulture));
            list.Set("Configuration hash", _Report.ConfigurationHash);
            list.AddSection("Subject");
            list.Set("Access", _Report.Subject.Access);
            list.Set("Provider", _Report.Subject.Provider ?? "");
            list.Set("Endpoint", _Report.Subject.Endpoint ?? "");
            list.Set("Model", _Report.Subject.Model);
            list.Set("Served model", _Report.Subject.ServedModel ?? "");
            list.Set("Auth", _Report.Subject.Auth == null ? "" : _Report.Subject.Auth.Mode + " " + (_Report.Subject.Auth.Source ?? ""));
            list.Set("Judge", _Report.Judge == null ? "none" : _Report.Judge.Model);
            list.AddSection("Machine");
            if (_Report.Provenance.Machine.Length > 0) list.Set("Machine", _Report.Provenance.Machine);
            list.Set("OS", _Report.Provenance.Os);
            list.Set("CPU", _Report.Provenance.Cpu);
            list.Set("Runtime", _Report.Provenance.Runtime);
            list.Set("Command line", _Report.Provenance.CommandLine ?? "");
            list.AddSection("Suites");
            foreach (SuiteInfo suite in _Report.Suites)
                list.Set(suite.Id, "v" + suite.Version.ToString(CultureInfo.InvariantCulture) + " " + TuiText.Truncate(suite.Sha256, 16));
            return list;
        }
    }
}
