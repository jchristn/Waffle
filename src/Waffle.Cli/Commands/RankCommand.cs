namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Catalog;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Ranking;
    using Waffle.Reporting;

    /// <summary>
    /// waffle rank: rank the models of several reports, with ties, or check the quality of the tests by them.
    /// </summary>
    public class RankCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "rank"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Rank the models of several reports, with ties for those that cannot be told apart."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "rank <report.json> <report.json> ... [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1000; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Rank();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count < 2) throw new CliUsageException("rank needs at least two reports.");
            string? dimension = a.GetString("--dimension");
            if (!String.IsNullOrEmpty(dimension) && DimensionCatalog.Get(dimension) == null) throw new CliUsageException("Unknown dimension: " + dimension + ". See waffle list dimensions.");
            List<RankingRun> runs = new List<RankingRun>();
            foreach (string path in a.Positionals)
            {
                try
                {
                    runs.Add(RankingRun.From(await ReportLoader.ReadAsync(env, path, token).ConfigureAwait(false)));
                }
                catch (Exception ex) when (ex is WaffleConfigurationException || ex is ReportFormatException)
                {
                    await env.Stderr.WriteLineAsync("Error: " + ex.Message).ConfigureAwait(false);
                    return ExitCodes.Failure;
                }
            }
            bool json = a.GetString("--format") == "json";
            string text;
            if (a.GetFlag("--tests"))
            {
                List<TestQualityRow> tests = TestQuality.Compute(runs).Where(t => String.IsNullOrEmpty(dimension) || t.Dimension == dimension).ToList();
                text = json ? RankingWriter.ToJson(tests) : RankingWriter.ToMarkdown(tests);
            }
            else
            {
                RankingOptions options = new RankingOptions();
                if (!String.IsNullOrEmpty(dimension)) options.Dimensions = new List<string> { dimension };
                RankingResult ranking = ModelRanker.Rank(runs, options);
                text = json ? RankingWriter.ToJson(ranking) : RankingWriter.ToMarkdown(ranking);
            }
            string written = await OutputFiles.WriteAsync(env, a.GetString("--output"), text, token).ConfigureAwait(false);
            if (written != "stdout") await env.Stderr.WriteLineAsync("Wrote " + written).ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
