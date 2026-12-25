namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// waffle compare: paired, significance-tested comparison of two reports. Exits 1 on regression.
    /// </summary>
    public class CompareCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "compare"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Paired comparison of two reports with significance; exits 1 on regression."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "compare --baseline <a.json> --candidate <b.json> [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Compare();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            string? baselinePath = a.GetString("--baseline");
            string? candidatePath = a.GetString("--candidate");
            if (String.IsNullOrEmpty(baselinePath) || String.IsNullOrEmpty(candidatePath))
                throw new CliUsageException("compare needs --baseline and --candidate.");

            ComparisonOptions options = new ComparisonOptions();
            if (a.Has("--tolerance")) options.Tolerance = a.GetDouble("--tolerance") ?? options.Tolerance;
            if (a.Has("--resamples")) options.BootstrapResamples = a.GetInt("--resamples") ?? options.BootstrapResamples;
            if (a.Has("--seed")) options.Seed = a.GetInt("--seed") ?? options.Seed;
            options.AllowPartial = a.GetFlag("--allow-partial");

            ComparisonReport comparison;
            try
            {
                EvaluationReport baseline = await ReportLoader.ReadAsync(env, baselinePath, token).ConfigureAwait(false);
                EvaluationReport candidate = await ReportLoader.ReadAsync(env, candidatePath, token).ConfigureAwait(false);
                comparison = await new WaffleEvaluator().CompareAsync(baseline, candidate, options, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            catch (ReportFormatException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }

            string md = ComparisonWriter.ToMarkdown(comparison);
            string json = ComparisonWriter.ToJson(comparison);
            string? output = a.GetString("--output");
            if (!String.IsNullOrEmpty(output))
            {
                string baseName = output;
                if (baseName.EndsWith(".md", StringComparison.OrdinalIgnoreCase) || baseName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    baseName = baseName.Substring(0, baseName.LastIndexOf('.'));
                string mdPath = await OutputFiles.WriteAsync(env, baseName + ".md", md, token).ConfigureAwait(false);
                string jsonPath = await OutputFiles.WriteAsync(env, baseName + ".json", json, token).ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("Wrote " + mdPath).ConfigureAwait(false);
                await env.Stderr.WriteLineAsync("Wrote " + jsonPath).ConfigureAwait(false);
            }
            string format = TerminalTables.Format(env, a, null);
            string printed = format == "json" ? json : format == "table" ? TerminalTables.Comparison(env, a, comparison) : md;
            await OutputFiles.WriteAsync(env, null, printed, token).ConfigureAwait(false);
            return comparison.Regression ? ExitCodes.Failure : ExitCodes.Success;
        }
    }
}
