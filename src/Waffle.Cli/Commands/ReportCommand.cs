namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// waffle report: re-render a report as Markdown or JSON.
    /// </summary>
    public class ReportCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "report"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Re-render a report as a table, Markdown or JSON."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "report <report.json> [--format table|md|json] [--output <file>]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Report();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count != 1) throw new CliUsageException("report needs exactly one report path.");
            EvaluationReport report;
            try
            {
                report = await ReportLoader.ReadAsync(env, a.Positionals[0], token).ConfigureAwait(false);
            }
            catch (ReportFormatException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            string? output = a.GetString("--output");
            string format = TerminalTables.Format(env, a, output);
            string text;
            if (format == "json") text = JsonReportWriter.Serialize(report);
            else if (format == "table") text = TerminalTables.Report(env, a, output, report);
            else text = MarkdownReportWriter.Render(report);
            await OutputFiles.WriteAsync(env, output, text, token).ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
