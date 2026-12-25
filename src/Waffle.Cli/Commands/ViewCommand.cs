namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Reporting;
    using Waffle.Exceptions;

    /// <summary>
    /// waffle view: open a report in the TUI. When the terminal is not interactive it prints the Markdown report.
    /// </summary>
    public class ViewCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "view"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Open a report in the TUI (prints Markdown when not interactive)."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "view <report.json>"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Tui();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count != 1) throw new CliUsageException("view needs exactly one report path.");
            string full = env.ResolvePath(a.Positionals[0]);
            if (!File.Exists(full)) throw new WaffleConfigurationException("Report not found: " + full);
            EvaluationReport report = await ReportLoader.ReadAsync(env, full, token).ConfigureAwait(false);
            if (!env.Interactive)
            {
                await OutputFiles.WriteAsync(env, null, MarkdownReportWriter.Render(report), token).ConfigureAwait(false);
                return ExitCodes.Success;
            }
            TuiLaunchOptions options = TuiCommand.BuildOptions(env, a);
            options.ReportPath = full;
            return await TuiCommand.LaunchAsync(env, options, token).ConfigureAwait(false);
        }
    }
}
