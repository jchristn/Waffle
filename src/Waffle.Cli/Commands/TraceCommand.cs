namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Telemetry;

    /// <summary>
    /// waffle trace: summarize, filter, export and check a telemetry trace.
    /// </summary>
    public class TraceCommand : ICliCommand
    {
        private static readonly string[] _Modes = new string[] { "summary", "list", "export", "check" };
        private static readonly string[] _Selecting = new string[] { "--kind", "--status", "--failed", "--dimension", "--case", "--trial", "--below" };

        /// <inheritdoc />
        public string Name
        {
            get { return "trace"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Summarize, filter, export or check a telemetry trace."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "trace [summary|list|export|check] <trace.jsonl.gz | report.json> [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 2; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Trace();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (a.Positionals.Count < 1) throw new CliUsageException("trace needs the path of a trace or of its report.");
            string mode = a.Positionals.Count == 1 ? "summary" : a.Positionals[0];
            if (!_Modes.Contains(mode)) throw new CliUsageException("'" + mode + "' is not summary, list, export or check.");
            string format = Format(mode, a);
            if (mode != "list" && (a.Has("--slowest") || a.Has("--limit"))) throw new CliUsageException("--slowest and --limit are for list.");
            if (mode == "check" && (_Selecting.Any(a.Has) || a.Has("--output"))) throw new CliUsageException("check reads the whole trace and takes no options.");
            if (a.Has("--fields") && (mode != "list" && format != "csv" || format == "jsonl")) throw new CliUsageException("--fields is for tables and csv.");
            List<string> fields = Fields(a);
            TraceFilter filter = Filter(a);

            string path = Find(env, a.Positionals[a.Positionals.Count - 1]);
            string? output = a.GetString("--output");
            if (output != null && output != "-" && String.Equals(env.ResolvePath(output), path, PathComparison())) throw new CliUsageException("--output is the trace itself.");
            using (TraceReader reader = TraceReader.Open(path))
            {
                switch (mode)
                {
                    case "summary": return await SummarizeAsync(env, a, reader, filter, format, output, token).ConfigureAwait(false);
                    case "list": return await ListAsync(env, a, reader, filter, format, fields, output, token).ConfigureAwait(false);
                    case "export": return await ExportAsync(env, reader, filter, format, fields, output, token).ConfigureAwait(false);
                    default: return await CheckAsync(env, reader, token).ConfigureAwait(false);
                }
            }
        }

        private static StringComparison PathComparison()
        {
            return OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        }

        private static string Format(string mode, ParsedArguments a)
        {
            string? given = a.GetString("--format");
            if (given == null) return mode == "export" ? "jsonl" : "table";
            string[] allowed = mode == "summary" ? new string[] { "table", "json" } : mode == "list" ? new string[] { "table", "jsonl", "csv" } : mode == "export" ? new string[] { "jsonl", "csv" } : Array.Empty<string>();
            if (!allowed.Contains(given)) throw new CliUsageException(allowed.Length == 0 ? "check takes no --format." : mode + " can write " + String.Join(" or ", allowed) + ", not " + given + ".");
            return given;
        }

        private static List<string> Fields(ParsedArguments a)
        {
            List<string> ret = (a.GetString("--fields") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            foreach (string f in ret)
                if (!TelemetryCatalog.Kinds.Any(k => TelemetryCatalog.Find(k.Kind, f) != null)) throw new CliUsageException("no record has a field named '" + f + "'; docs/TELEMETRY.md lists them.");
            return ret;
        }

        private static TraceFilter Filter(ParsedArguments a)
        {
            return new TraceFilter
            {
                Kinds = a.GetStrings("--kind").Select(k => Enum.Parse<TelemetryRecordKindEnum>(k, true)).ToList(),
                Statuses = a.GetStrings("--status").Select(s => Enum.Parse<TelemetryStatusEnum>(s, true)).ToList(),
                Dimensions = a.GetStrings("--dimension"),
                CaseId = a.GetString("--case"),
                Trial = a.GetInt("--trial"),
                Below = a.GetString("--below"),
                FailedOnly = a.GetFlag("--failed")
            };
        }

        private static string Find(CliEnvironment env, string given)
        {
            string path = env.ResolvePath(given);
            string beside = JsonLinesTelemetrySink.PathFor(path);
            if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(beside)) return beside;
                throw new FileNotFoundException(File.Exists(path) ? "This report has no trace next to it (" + beside + ")." : "No such file: " + path, beside);
            }
            if (File.Exists(path)) return path;
            if (File.Exists(beside)) return beside;
            throw new FileNotFoundException("No such file: " + path, path);
        }

        private static async IAsyncEnumerable<TelemetryRecord> SelectAsync(TraceReader reader, TraceFilter filter, bool raw, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token)
        {
            await foreach (TelemetryRecord r in (raw ? reader.ReadRawAsync(token) : reader.ReadAsync(token)).ConfigureAwait(false))
                if (filter.Matches(r, Dimension(reader, r))) yield return r;
        }

        private static string? Dimension(TraceReader reader, TelemetryRecord r)
        {
            string? dimension;
            return r.CaseId != null && reader.Dimensions.TryGetValue(r.CaseId, out dimension) ? dimension : null;
        }

        private static async Task<int> SummarizeAsync(CliEnvironment env, ParsedArguments a, TraceReader reader, TraceFilter filter, string format, string? output, CancellationToken token)
        {
            TraceSummarizer totals = new TraceSummarizer();
            await foreach (TelemetryRecord r in SelectAsync(reader, filter, false, token).ConfigureAwait(false)) totals.Add(r, Dimension(reader, r));
            TraceSummary summary = totals.Finish(reader);
            string text = format == "json" ? JsonSerializer.Serialize(summary, TelemetryJsonContext.Default.TraceSummary) + "\n" : TraceTables.Summary(summary, Options(env, a, output));
            await WriteAsync(env, output, async w => await w.WriteAsync(text.AsMemory(), token).ConfigureAwait(false), token).ConfigureAwait(false);
            return await EndAsync(env, reader, summary.Records).ConfigureAwait(false);
        }

        private static async Task<int> ListAsync(CliEnvironment env, ParsedArguments a, TraceReader reader, TraceFilter filter, string format, List<string> fields, string? output, CancellationToken token)
        {
            int? slowest = a.GetInt("--slowest");
            int limit = Math.Min(a.GetInt("--limit") ?? (slowest ?? 50), slowest ?? Int32.MaxValue);
            long matched = 0;
            List<TelemetryRecord> shown = new List<TelemetryRecord>();
            PriorityQueue<TelemetryRecord, double> longest = new PriorityQueue<TelemetryRecord, double>();
            await foreach (TelemetryRecord r in SelectAsync(reader, filter, false, token).ConfigureAwait(false))
            {
                if (slowest != null && r.DurationMs == null) continue;
                matched++;
                if (slowest == null)
                {
                    if (shown.Count < limit) shown.Add(r);
                    continue;
                }
                longest.Enqueue(r, r.DurationMs!.Value);
                if (longest.Count > limit) longest.Dequeue();
            }
            while (longest.Count > 0) shown.Insert(0, longest.Dequeue());

            if (fields.Count == 0) fields = TraceTables.DefaultFields(filter.Kinds);
            await WriteAsync(env, output, async w =>
            {
                if (format == "table") await w.WriteAsync(TraceTables.List(shown, fields, Options(env, a, output)).AsMemory(), token).ConfigureAwait(false);
                else
                {
                    if (format == "csv") await w.WriteAsync((TraceTables.CsvHeader(fields) + "\n").AsMemory(), token).ConfigureAwait(false);
                    foreach (TelemetryRecord r in shown) await w.WriteAsync(((format == "csv" ? TraceTables.Csv(r, fields) : TelemetryJson.ToText(r)) + "\n").AsMemory(), token).ConfigureAwait(false);
                }
            }, token).ConfigureAwait(false);
            if (matched > shown.Count && slowest == null) await env.Stderr.WriteLineAsync("Showing " + shown.Count + " of " + matched + " records. Use --limit to see more.").ConfigureAwait(false);
            return await EndAsync(env, reader, matched).ConfigureAwait(false);
        }

        private static async Task<int> ExportAsync(CliEnvironment env, TraceReader reader, TraceFilter filter, string format, List<string> fields, string? output, CancellationToken token)
        {
            TraceCounter counter = new TraceCounter();
            if (fields.Count == 0) fields = TraceTables.ExportFields(filter.Kinds);

            // JSON lines are a trace again, with the records of work that had begun, which readers need to place the others.
            // A choice by status is about how work ended.
            bool raw = format == "jsonl" && !filter.FailedOnly && filter.Statuses.Count == 0;
            await WriteAsync(env, output, async w =>
            {
                if (format == "csv") await w.WriteAsync((TraceTables.CsvHeader(fields) + "\n").AsMemory(), token).ConfigureAwait(false);
                await foreach (TelemetryRecord r in SelectAsync(reader, filter, raw, token).ConfigureAwait(false))
                {
                    counter.Add(r);
                    await w.WriteAsync(((format == "csv" ? TraceTables.Csv(r, fields) : TelemetryJson.ToText(r)) + "\n").AsMemory(), token).ConfigureAwait(false);
                }
            }, token).ConfigureAwait(false);
            if (!String.IsNullOrEmpty(output) && output != "-") await env.Stderr.WriteLineAsync("Wrote " + counter.Describe() + " to " + env.ResolvePath(output)).ConfigureAwait(false);
            return await EndAsync(env, reader, counter.Records).ConfigureAwait(false);
        }

        private static async Task<int> CheckAsync(CliEnvironment env, TraceReader reader, CancellationToken token)
        {
            TraceValidator check = new TraceValidator();
            TraceCounter counter = new TraceCounter();
            await foreach (TelemetryRecord r in reader.ReadRawAsync(token).ConfigureAwait(false))
            {
                counter.Add(r);
                check.Add(r);
            }
            check.Finish(reader.RunFinished);
            foreach (string p in check.Problems) await env.Stderr.WriteLineAsync("  " + TraceTables.OneLine(p)).ConfigureAwait(false);
            if (check.ProblemCount > check.Problems.Count) await env.Stderr.WriteLineAsync("  and " + (check.ProblemCount - check.Problems.Count) + " more").ConfigureAwait(false);
            await EndAsync(env, reader, counter.Records).ConfigureAwait(false);
            bool good = check.ProblemCount == 0 && reader.DamagedLines == 0 && !reader.Truncated && reader.RunFinished;
            await env.Stdout.WriteLineAsync((good ? "VALID: " : "INVALID: ") + counter.Describe() + ", " + check.ProblemCount + " problem(s)" + (reader.RunFinished ? "" : ", the run did not finish")).ConfigureAwait(false);
            await env.Stdout.FlushAsync(token).ConfigureAwait(false);
            return good ? ExitCodes.Success : ExitCodes.Failure;
        }

        private static async Task<int> EndAsync(CliEnvironment env, TraceReader reader, long count)
        {
            if (reader.DamagedLines > 0) await env.Stderr.WriteLineAsync("Warning: " + reader.DamagedLines + " line(s) could not be read.").ConfigureAwait(false);
            if (reader.UnknownRecords > 0) await env.Stderr.WriteLineAsync("Warning: " + reader.UnknownRecords + " record(s) are from a newer version of Waffle.").ConfigureAwait(false);
            if (reader.Truncated) await env.Stderr.WriteLineAsync("Warning: the trace was cut short.").ConfigureAwait(false);
            if (count > 0 || reader.RunFinished) return ExitCodes.Success;
            await env.Stderr.WriteLineAsync("Error: no records were found.").ConfigureAwait(false);
            return ExitCodes.Failure;
        }

        private static TableRenderOptions Options(CliEnvironment env, ParsedArguments a, string? output)
        {
            bool file = !String.IsNullOrEmpty(output) && output != "-";
            ConsoleStyle style = new ConsoleStyle(!file && !env.StdoutRedirected && !env.NoColor && !a.GetFlag("--no-color"));
            TableRenderOptions ret = TableRenderOptions.For(env, env.Stdout, style);
            if (file || env.StdoutRedirected) ret.Width = 400;
            return ret;
        }

        private static async Task WriteAsync(CliEnvironment env, string? output, Func<TextWriter, Task> write, CancellationToken token)
        {
            if (String.IsNullOrEmpty(output) || output == "-")
            {
                await write(env.Stdout).ConfigureAwait(false);
                await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                return;
            }
            string path = env.ResolvePath(output);
            string? folder = Path.GetDirectoryName(path);
            if (!String.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            FileStream file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            await using (file.ConfigureAwait(false))
            {
                Stream target = path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? new GZipStream(file, CompressionLevel.Optimal, true) : file;
                StreamWriter writer = new StreamWriter(target, new UTF8Encoding(false), 65536, true);
                await write(writer).ConfigureAwait(false);
                await writer.DisposeAsync().ConfigureAwait(false);
                if (!ReferenceEquals(target, file)) await target.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
