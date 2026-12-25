namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Journaling;

    /// <summary>
    /// waffle resume: continue a run that was interrupted, from its journal. Without a journal, list the unfinished runs.
    /// </summary>
    public class ResumeCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "resume"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Continue an interrupted run from its journal; without one, list the unfinished runs."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "resume [<journal>] [options that differ from the first run]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Resume();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (a.Positionals.Count < 1) return await ListAsync(env, token).ConfigureAwait(false);
            if (String.IsNullOrWhiteSpace(a.Positionals[0])) throw new CliUsageException("resume needs the path of a journal.");
            string path = JournalFiles.Find(env, a.Positionals[0]);
            using (FileStream? held = JournalFiles.Hold(path))
            using (FileRunJournal journal = new FileRunJournal(path))
            {
                RunJournalPlan plan = (await journal.ReadAsync(token).ConfigureAwait(false))[0].Plan!;
                return await RunCommand.ExecuteAsync(env, JournalFiles.Restore(env, journal.Path, plan, a), journal, token).ConfigureAwait(false);
            }
        }

        private static async Task<int> ListAsync(CliEnvironment env, CancellationToken token)
        {
            int shown = 0;
            foreach (string path in JournalFiles.List(env))
            {
                string line;
                try
                {
                    using (FileRunJournal journal = new FileRunJournal(path))
                    {
                        List<RunJournalEntry> entries = await journal.ReadAsync(token).ConfigureAwait(false);
                        RunJournalPlan plan = entries[0].Plan!;
                        string? model;
                        plan.HostData.TryGetValue(JournalFiles.ModelKey, out model);
                        line = plan.StartedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC  " + (model ?? "?") + "  "
                            + entries.Count(e => e.Kind == RunJournalEntryKindEnum.Trial).ToString(CultureInfo.InvariantCulture) + " of " + plan.Trials.ToString(CultureInfo.InvariantCulture) + " trials";
                        RunJournalSummary summary = new RunJournalSummary(entries);
                        if (summary.EndedByErrors && summary.RepeatableTrials > 0) line += ", " + summary.RepeatableTrials.ToString(CultureInfo.InvariantCulture) + " ended with an error (--retry-errors)";
                    }
                }
                catch (WaffleConfigurationException e)
                {
                    line = "unreadable: " + e.Message;
                }
                catch (IOException e)
                {
                    line = "unreadable: " + e.Message;
                }
                await env.Stdout.WriteLineAsync(line + "  " + path).ConfigureAwait(false);
                shown++;
            }
            await env.Stderr.WriteLineAsync(shown < 1 ? "No unfinished runs in " + JournalFiles.Folder(env) + "."
                : "Continue one with 'waffle resume <journal>'. A run that is still going is listed too. See ages and sizes with 'waffle journal list'. 'waffle journal delete --older-than <age>' deletes old ones.").ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
