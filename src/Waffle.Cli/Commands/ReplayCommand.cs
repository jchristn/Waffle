namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Reporting;

    /// <summary>
    /// waffle replay: re-grade stored transcripts with the current graders, without calling the model.
    /// </summary>
    public class ReplayCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "replay"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Re-grade stored transcripts with the current graders, without calling the model."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "replay <report.json> [--output <file>] [--markdown <file>] [judge options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Replay();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (a.Positionals.Count != 1) throw new CliUsageException("replay needs exactly one report path.");
            OutputTargets.Check(env, a, "--output", "--markdown");
            List<string> secrets = new List<string>();
            SubjectJudge? judge = null;
            try
            {
                EvaluationReport source = await ReportLoader.ReadAsync(env, a.Positionals[0], token).ConfigureAwait(false);
                judge = SubjectResolver.BuildJudge(env, a, source.Subject.Model, secrets);
                EvaluationReport replayed = await new WaffleEvaluator().ReplayAsync(source, judge, token).ConfigureAwait(false);
                string? markdown = a.GetString("--markdown");
                if (!String.IsNullOrEmpty(markdown))
                    await env.Stderr.WriteLineAsync("Wrote " + await OutputFiles.WriteAsync(env, markdown, MarkdownReportWriter.Render(replayed), token).ConfigureAwait(false)).ConfigureAwait(false);
                string where = await OutputFiles.WriteAsync(env, a.GetString("--output"), JsonReportWriter.Serialize(replayed), token).ConfigureAwait(false);
                if (where != "stdout") await env.Stderr.WriteLineAsync("Wrote " + where).ConfigureAwait(false);
                return ExitCodes.Success;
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
            finally
            {
                if (judge != null) judge.Dispose();
            }
        }
    }
}
