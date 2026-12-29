namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using TUIKit;
    using TUIKit.Content;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cases;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// One case: its parameters and score, every check of every trial with its evidence, the conversation (prompt and
    /// response), the tool calls in order, and a diff (files before and after for agent cases, or the prompt against
    /// the response for diff-graded text cases). Shows the transcript of the worst trial that kept one.
    /// </summary>
    public class CaseDetailScreen : ITuiScreen
    {
        private readonly CaseResult _Case;
        private readonly EvaluationReport _Report;
        private readonly FramedStack _Root;
        private readonly TabView _Tabs;
        private readonly TranscriptRecord? _Transcript;

        /// <inheritdoc />
        public string Title
        {
            get { return "Case: " + _Case.CaseId + (_Case.Name == null ? "" : " (" + TuiText.Plain(_Case.Name) + ")"); }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// Tabs: Checks, Conversation, Tool calls, Diff.
        /// </summary>
        public TabView Tabs
        {
            get { return _Tabs; }
        }

        /// <summary>
        /// Check rows of every trial.
        /// </summary>
        public List<CheckRow> CheckRows { get; }

        /// <summary>
        /// The transcript shown, or null when the report kept none for this case.
        /// </summary>
        public TranscriptRecord? Transcript
        {
            get { return _Transcript; }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="report">Report. Not null.</param>
        /// <param name="caseResult">Case. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public CaseDetailScreen(WaffleTuiShell shell, EvaluationReport report, CaseResult caseResult)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(caseResult);
            _Report = report;
            _Case = caseResult;
            _Transcript = FindTranscript(report, caseResult);
            CheckRows = BuildCheckRows(caseResult);

            DataTable<CheckRow> checks = new DataTable<CheckRow>()
                .Column(TuiColumns.Fixed<CheckRow>("Trial", r => r.Trial.ToString(CultureInfo.InvariantCulture), true, 6))
                .Column(TuiColumns.Of<CheckRow>("Check", r => r.Id, true, 3, 16))
                .Column(TuiColumns.Fixed<CheckRow>("Status", r => r.Status, true, 18))
                .Column(TuiColumns.Fixed<CheckRow>("Graded by", r => r.GradedBy, true, 20))
                .Column(TuiColumns.Of<CheckRow>("Evidence", r => r.Evidence, false, 4, 16));
            checks.EmptyText = "No checks were graded for this case.";
            checks.Bind(CheckRows);

            _Tabs = new TabView { StripFocusStop = true };
            _Tabs.Add("Checks", checks);
            _Tabs.Add("Conversation", BuildConversation());
            _Tabs.Add("Tool calls", BuildToolCalls());
            _Tabs.Add("Diff", BuildDiff());

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(new LinesView(HeaderLines())), StackSize.Fixed(3), TuiText.Plain(caseResult.CaseId + (caseResult.Name == null ? "" : ": " + caseResult.Name)))
                .Add(Pad.Of(_Tabs), StackSize.Weighted(1, 5), "Details");
        }

        /// <summary>
        /// Header lines: template, kind, parameters, score and pass rates.
        /// </summary>
        /// <returns>Lines.</returns>
        public List<StyledText> HeaderLines()
        {
            string parameters = _Case.Parameters.Count == 0 ? "none" : String.Join(", ", _Case.Parameters.Select(p => p.Key + "=" + p.Value));
            StyledText score = Text.From("Score " + TuiText.Score(_Case.Score) + "   pass^k " + (_Case.PassAll ? "yes" : "no") + "   pass@k " + (_Case.PassAny ? "yes" : "no")
                + "   trials " + _Case.Trials.Count.ToString(CultureInfo.InvariantCulture));
            if (_Case.Status != "graded") score = Text.From(_Case.Status + ": " + TuiText.Plain(_Case.Reason ?? "")).Yellow();
            return new List<StyledText>
            {
                Text.From("Template " + _Case.Template + "   " + _Case.SubDimension + "   kind " + _Case.Kind),
                Text.From("Parameters: " + TuiText.Plain(parameters)),
                score
            };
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

        /// <summary>
        /// Flatten the checks of every trial into rows; an errored trial becomes one row with its error.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Rows.</returns>
        public static List<CheckRow> BuildCheckRows(CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(c);
            List<CheckRow> rows = new List<CheckRow>();
            foreach (TrialResult t in c.Trials)
            {
                if (t.Status == TrialStatusEnum.Error)
                    rows.Add(new CheckRow { Trial = t.Trial, Id = "(trial error)", Status = "ERROR", GradedBy = "", Evidence = TuiText.Plain(t.Error ?? "") });
                foreach (CheckResult k in t.Checks)
                {
                    string status = k.Status == CheckStatusEnum.Passed ? "passed" : (k.Status == CheckStatusEnum.Failed ? "FAILED" : "not graded");
                    if (!k.Required) status += " (info)";
                    rows.Add(new CheckRow
                    {
                        Trial = t.Trial,
                        Id = k.Id,
                        Status = status,
                        GradedBy = k.GradedBy + (k.Judged ? " (judge)" : ""),
                        Evidence = TuiText.Plain(k.Evidence ?? "")
                    });
                }
            }
            return rows;
        }

        /// <summary>
        /// The transcript of the worst trial that kept one, or null.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="c">Case.</param>
        /// <returns>Transcript record or null.</returns>
        public static TranscriptRecord? FindTranscript(EvaluationReport report, CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(c);
            foreach (TrialResult t in c.Trials.OrderBy(t => t.Score))
            {
                TranscriptRecord? record;
                if (!String.IsNullOrEmpty(t.TranscriptRef) && report.Transcripts.TryGetValue(t.TranscriptRef, out record)) return record;
            }
            return null;
        }

        private IWidget BuildConversation()
        {
            Pane pane = new Pane("conversation");
            if (_Transcript == null)
            {
                pane.WriteLine("No transcript kept for this case. Run with --transcripts all (or failed) to keep them.");
                return pane;
            }
            pane.WriteLine(Text.From("Trial " + _Transcript.Trial.ToString(CultureInfo.InvariantCulture)).Bold());
            int sessionIndex = 0;
            foreach (SessionTranscript session in _Transcript.Transcript.Sessions)
            {
                if (_Transcript.Transcript.Sessions.Count > 1) pane.WriteLine(Text.From("Session " + (sessionIndex + 1).ToString(CultureInfo.InvariantCulture)).Bold().Underline());
                foreach (ChatMessage m in session.Messages)
                {
                    pane.WriteLine(RoleHeader(m));
                    foreach (string line in TuiText.Plain(m.Content).Replace("\r", "").Split('\n')) pane.WriteLine(line);
                    if (m.ToolCalls != null)
                        foreach (ToolCall call in m.ToolCalls) pane.WriteLine(Text.From("  calls " + call.Name + " " + call.ArgumentsJson).Cyan());
                    pane.WriteLine("");
                }
                sessionIndex++;
            }
            return pane;
        }

        private static StyledText RoleHeader(ChatMessage m)
        {
            switch (m.Role)
            {
                case MessageRoleEnum.System: return Text.From("[system]").Dim();
                case MessageRoleEnum.User: return Text.From("[user]").Bold().Blue();
                case MessageRoleEnum.Assistant: return Text.From("[assistant]").Bold().Green();
                default: return Text.From("[tool " + (m.Name ?? "") + "]").Magenta();
            }
        }

        private IWidget BuildToolCalls()
        {
            Table table = new Table(new[] { "#", "Turn", "Step", "Tool", "Arguments", "Result" });
            if (_Transcript != null)
            {
                int n = 1;
                foreach (SessionTranscript session in _Transcript.Transcript.Sessions)
                {
                    foreach (ToolCallRecord call in session.ToolCalls)
                    {
                        string result = (call.Malformed ? "MALFORMED " : "") + (call.IsError ? "ERROR " : "") + TuiText.Truncate(TuiText.Plain(call.Result), 60);
                        table.AddRow(new[]
                        {
                            n.ToString(CultureInfo.InvariantCulture),
                            call.Turn.ToString(CultureInfo.InvariantCulture),
                            call.Step.ToString(CultureInfo.InvariantCulture),
                            call.Name,
                            TuiText.Truncate(TuiText.Plain(call.ArgumentsJson), 50),
                            result
                        });
                        n++;
                    }
                }
            }
            if (table.RowCount == 0) table.AddRow(new[] { "", "", "", "(no tool calls)", "", "" });
            return table;
        }

        private IWidget BuildDiff()
        {
            if (_Transcript != null)
            {
                foreach (SessionTranscript session in _Transcript.Transcript.Sessions)
                {
                    if (session.FilesBefore != null && session.FilesAfter != null)
                    {
                        string before = FilesText(session.FilesBefore, session.FilesAfter, true);
                        string after = FilesText(session.FilesBefore, session.FilesAfter, false);
                        if (before != after) return new DiffView(before, after, "text") { ShowLineNumbers = true };
                    }
                }
                bool diffGraded = _Case.Trials.SelectMany(t => t.Checks).Any(k => k.GradedBy == "diff");
                SessionTranscript? first = _Transcript.Transcript.Sessions.FirstOrDefault();
                if (diffGraded && first != null && first.TurnResponses.Count > 0)
                {
                    ChatMessage? prompt = first.Messages.LastOrDefault(m => m.Role == MessageRoleEnum.User);
                    if (prompt != null) return new DiffView(prompt.Content, first.TurnResponses[first.TurnResponses.Count - 1], "text") { ShowLineNumbers = true };
                }
            }
            return new Label(Text.From("No diff for this case: it changed no files and is not diff-graded, or no transcript was kept."));
        }

        private static string FilesText(Dictionary<string, string> before, Dictionary<string, string> after, bool useBefore)
        {
            StringBuilder sb = new StringBuilder();
            IEnumerable<string> paths = before.Keys.Union(after.Keys).Distinct().OrderBy(p => p, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                string? b;
                string? a;
                before.TryGetValue(path, out b);
                after.TryGetValue(path, out a);
                if (b == a) continue;
                string? content = useBefore ? b : a;
                sb.Append("=== ").Append(path).Append(content == null ? " (absent)" : "").Append('\n');
                if (content != null) sb.Append(content.Replace("\r", "")).Append('\n');
            }
            return sb.ToString();
        }
    }
}
