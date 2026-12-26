namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using TUIKit;
    using TUIKit.Widgets;
    using Waffle.Telemetry;

    /// <summary>
    /// Shows traces as tables and CSV. Traces hold text from models, so control characters never reach the terminal. Thread
    /// safe (stateless).
    /// </summary>
    public static class TraceTables
    {
        private const int _MaxCell = 60;
        private static readonly string[] _Common = new string[] { "id", "kind", "status", "offsetMs", "durationMs" };
        private static readonly Dictionary<TelemetryRecordKindEnum, string> _Columns = new Dictionary<TelemetryRecordKindEnum, string>
        {
            { TelemetryRecordKindEnum.Run, "id,status,requestedModel,durationMs,trials,attempts,totalTokens,costUsd,score" },
            { TelemetryRecordKindEnum.Phase, "id,status,durationMs,itemsPlanned,itemsCompleted,itemsFailed" },
            { TelemetryRecordKindEnum.Case, "caseId,dimension,status,durationMs,trialsPlanned,promptTokens,applicabilityReason" },
            { TelemetryRecordKindEnum.Trial, "caseId,trial,status,durationMs,requestWaitMs,modelMs,gradingMs,score,totalTokens,error" },
            { TelemetryRecordKindEnum.Session, "id,status,durationMs,turns" },
            { TelemetryRecordKindEnum.Turn, "id,status,durationMs,modelMs,toolMs,toolCalls,outputBytes" },
            { TelemetryRecordKindEnum.Request, "id,status,purpose,durationMs,attempts,inputTokens,outputTokens,finishReason" },
            { TelemetryRecordKindEnum.Attempt, "id,status,durationMs,limiterWaitMs,firstOutputMs,outputTokensPerSecond,statusCode,errorClass" },
            { TelemetryRecordKindEnum.ToolCall, "id,name,status,durationMs,argumentsBytes,resultBytes,repeatedCalls" },
            { TelemetryRecordKindEnum.WorkspaceCommand, "id,executable,status,durationMs,exitCode,timedOut" },
            { TelemetryRecordKindEnum.FileChange, "id,path,operation,linesAdded,linesRemoved" },
            { TelemetryRecordKindEnum.Harness, "id,adapter,status,durationMs,events,exitCode" },
            { TelemetryRecordKindEnum.HarnessEvent, "id,type,eventOffsetMs,toolName,bytes" },
            { TelemetryRecordKindEnum.Check, "caseId,trial,checkId,grader,status,required,evidence" },
            { TelemetryRecordKindEnum.JudgeVote, "id,judgeModel,passed,agreesWithResult,attempts,parseFailures,durationMs" },
            { TelemetryRecordKindEnum.PerformanceSample, "id,probe,workload,concurrency,firstOutputMs,totalMs,outputTokensPerSecond" },
            { TelemetryRecordKindEnum.Event, "parentId,offsetMs,eventType,limit,delayMs,message" },
            { TelemetryRecordKindEnum.Scoring, "scope,target,score,low,high,weight,confidence,cases,trials" }
        };

        /// <summary>
        /// Columns of a list when none are chosen.
        /// </summary>
        /// <param name="kinds">Kinds that are listed. Not null.</param>
        /// <returns>Field names.</returns>
        public static List<string> DefaultFields(IReadOnlyList<TelemetryRecordKindEnum> kinds)
        {
            ArgumentNullException.ThrowIfNull(kinds);
            return (kinds.Count == 1 ? _Columns[kinds[0]].Split(',') : _Common).ToList();
        }

        /// <summary>
        /// Columns of a CSV export when none are chosen: every field of the kind, or the common ones for several kinds.
        /// </summary>
        /// <param name="kinds">Kinds that are exported. Not null.</param>
        /// <returns>Field names.</returns>
        public static List<string> ExportFields(IReadOnlyList<TelemetryRecordKindEnum> kinds)
        {
            ArgumentNullException.ThrowIfNull(kinds);
            IEnumerable<TelemetryField> fields = TelemetryCatalog.Common.Where(f => f.Name != "missing" && f.Name != "origins" && f.Name != "content");
            if (kinds.Count == 1) fields = fields.Concat(TelemetryCatalog.Fields(kinds[0]));
            return fields.Select(f => f.Name).ToList();
        }

        /// <summary>
        /// A table of records. A value that is missing is shown as its reason in parentheses.
        /// </summary>
        /// <param name="records">Records. Not null.</param>
        /// <param name="fields">Columns. Not null.</param>
        /// <param name="options">Rendering options. Not null.</param>
        /// <returns>Text ending with a newline.</returns>
        public static string List(IReadOnlyList<TelemetryRecord> records, IReadOnlyList<string> fields, TableRenderOptions options)
        {
            ArgumentNullException.ThrowIfNull(records);
            ArgumentNullException.ThrowIfNull(fields);
            ArgumentNullException.ThrowIfNull(options);
            if (records.Count == 0) return "No records.\n";
            Table table = ResultTables.NewTable(options, fields.ToArray());
            for (int i = 0; i < fields.Count; i++)
                if (records.Any(r => IsNumber(TelemetryAccess.Get(r, fields[i])))) table.SetAlignment(i, CellAlignment.Right);
            foreach (TelemetryRecord r in records) table.AddRow(fields.Select(f => Cell(r, f)).ToArray());
            return ResultTables.Render(table, options);
        }

        /// <summary>
        /// The totals of a trace.
        /// </summary>
        /// <param name="s">Summary. Not null.</param>
        /// <param name="options">Rendering options. Not null.</param>
        /// <returns>Text ending with a newline.</returns>
        public static string Summary(TraceSummary s, TableRenderOptions options)
        {
            ArgumentNullException.ThrowIfNull(s);
            ArgumentNullException.ThrowIfNull(options);
            StringBuilder sb = new StringBuilder();
            sb.Append("Run ").Append(OneLine(s.RunId.Length == 0 ? "unknown" : s.RunId));
            if (s.Model != null) sb.Append("  ").Append(OneLine(s.Model));
            sb.Append("  ").Append(s.Status == null ? "no run record" : s.Status.ToString());
            if (s.DurationMs != null) sb.Append("  ").Append(Number(s.DurationMs.Value / 1000)).Append(" s");
            if (s.Score != null) sb.Append("  score ").Append(SummaryTable.Score(s.Score));
            sb.Append('\n');
            Line(sb, "Records", s.Records + " (" + Counts(s.Kinds) + ")");
            Line(sb, "Trials", Counts(s.Trials));
            Line(sb, "Checks", Counts(s.Checks));
            Line(sb, "Requests", Counts(s.Requests));
            Line(sb, "Attempts", s.Attempts + ", " + s.Retries + " repeated" + (s.Errors.Count > 0 ? ", errors: " + Counts(s.Errors) : ""));
            Line(sb, "Tool calls", s.ToolCalls.ToString(CultureInfo.InvariantCulture));
            Line(sb, "Tokens", s.InputTokens + " in, " + s.OutputTokens + " out" + (s.CostUsd > 0 ? ", " + s.CostUsd.ToString("0.0000", CultureInfo.InvariantCulture) + " USD" : ""));
            if (s.Events.Count > 0) Line(sb, "Events", Counts(s.Events));
            Line(sb, "Telemetry", s.TelemetryComplete == null ? "unknown, the run did not finish" : s.TelemetryComplete.Value ? "complete" : "incomplete, " + s.DroppedRecords + " record(s) and the content of " + s.DroppedContent + " lost");

            if (s.StageMs.Count > 0)
            {
                Table stages = ResultTables.NewTable(options, "Stage", "Total s", "Share");
                stages.SetAlignment(1, CellAlignment.Right);
                stages.SetAlignment(2, CellAlignment.Right);
                double sum = s.StageMs.Values.Sum();
                foreach (KeyValuePair<string, double> p in s.StageMs.OrderByDescending(p => p.Value))
                    stages.AddRow(Text.From(p.Key), Text.From(Number(p.Value / 1000)), Text.From(sum > 0 ? Number(p.Value / sum * 100) + "%" : "-"));
                sb.Append('\n').Append(ResultTables.Render(stages, options));
            }
            if (s.Timings.Count > 0)
            {
                Table timings = ResultTables.NewTable(options, "Per attempt", "Count", "Median", "p95", "Max");
                for (int i = 1; i < 5; i++) timings.SetAlignment(i, CellAlignment.Right);
                foreach (KeyValuePair<string, TraceStatistic> p in s.Timings)
                    timings.AddRow(Text.From(p.Key), Text.From(p.Value.Count.ToString(CultureInfo.InvariantCulture)), Text.From(Number(p.Value.Median)), Text.From(Number(p.Value.P95)), Text.From(Number(p.Value.Max)));
                sb.Append('\n').Append(ResultTables.Render(timings, options));
            }
            if (s.Dimensions.Count > 0)
            {
                Table dimensions = ResultTables.NewTable(options, "Dimension", "Cases", "Trials", "Passed", "Failed", "Errors", "Trial s", "Tokens in", "Tokens out");
                for (int i = 1; i < 9; i++) dimensions.SetAlignment(i, CellAlignment.Right);
                foreach (TraceDimensionSummary d in s.Dimensions)
                    dimensions.AddRow(new long[] { d.Cases, d.Trials, d.Passed, d.Failed, d.Errors }.Select(n => Text.From(n.ToString(CultureInfo.InvariantCulture))).Prepend(Text.From(OneLine(d.Dimension)))
                        .Append(Text.From(Number(d.DurationMs / 1000))).Append(Text.From(d.InputTokens.ToString(CultureInfo.InvariantCulture))).Append(Text.From(d.OutputTokens.ToString(CultureInfo.InvariantCulture))).ToArray());
                sb.Append('\n').Append(ResultTables.Render(dimensions, options));
            }
            return sb.ToString();
        }

        /// <summary>
        /// The first line of a CSV file.
        /// </summary>
        /// <param name="fields">Columns. Not null.</param>
        /// <returns>Line without a line break.</returns>
        public static string CsvHeader(IReadOnlyList<string> fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            return String.Join(",", fields);
        }

        /// <summary>
        /// A record as a line of CSV. Missing values are empty. Text that a spreadsheet would take for a formula gets an
        /// apostrophe in front.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="fields">Columns. Not null.</param>
        /// <returns>Line without a line break at the end.</returns>
        public static string Csv(TelemetryRecord record, IReadOnlyList<string> fields)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(fields);
            return String.Join(",", fields.Select(f =>
            {
                string text = TelemetryAccess.GetText(record, f) ?? "";
                if (text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal) && !IsNumber(TelemetryAccess.Get(record, f))) text = "'" + text;
                return text.IndexOfAny(new char[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
            }));
        }

        /// <summary>
        /// Text without line breaks or other control characters.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Text on one line.</returns>
        public static string OneLine(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length);
            foreach (char c in text) sb.Append(Char.IsControl(c) || Char.GetUnicodeCategory(c) == UnicodeCategory.Format ? ' ' : c);
            return sb.ToString();
        }

        private static StyledText Cell(TelemetryRecord r, string field)
        {
            object? value = TelemetryAccess.Get(r, field);
            if (value == null)
            {
                TelemetryMissingEnum reason;
                if (TelemetryCatalog.Find(r.Kind, field) == null) return Text.Empty;
                return r.Missing != null && r.Missing.TryGetValue(field, out reason) ? Text.From("(" + reason + ")").Dim() : Text.From("-").Dim();
            }
            string text = value is double d ? Number(d) : OneLine(TelemetryAccess.GetText(r, field));
            if (field != "id" && field != "parentId" && text.Length > _MaxCell) text = text.Substring(0, _MaxCell - 3) + "...";
            StyledText ret = Text.From(text);
            if (!(value is TelemetryStatusEnum status)) return ret;
            if (status == TelemetryStatusEnum.Ok) return ret.Green();
            return status == TelemetryStatusEnum.Skipped || status == TelemetryStatusEnum.NotGraded ? ret.Yellow() : ret.Red();
        }

        private static bool IsNumber(object? value)
        {
            return value is long || value is double || value is decimal;
        }

        private static string Number(double value)
        {
            return value.ToString(Math.Abs(value) >= 100 ? "0" : "0.##", CultureInfo.InvariantCulture);
        }

        private static string Counts(SortedDictionary<string, long> counts)
        {
            return counts.Count == 0 ? "none" : String.Join(", ", counts.Select(c => c.Value.ToString(CultureInfo.InvariantCulture) + " " + c.Key));
        }

        private static void Line(StringBuilder sb, string label, string text)
        {
            sb.Append(label.PadRight(12)).Append(text).Append('\n');
        }
    }
}
