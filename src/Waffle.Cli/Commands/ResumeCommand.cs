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
    using Waffle.Cli.Console;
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
            using (FileRunJournal journal = JournalFiles.Create(path))
            {
                // Held until the run ends, so that another resume or a delete at the same moment is refused.
                await journal.OpenAsync(token).ConfigureAwait(false);
                RunJournalPlan plan = (await journal.ReadAsync(token).ConfigureAwait(false))[0].Plan!;
                ParsedArguments all = JournalFiles.Restore(env, journal.Path, plan, a);
                List<string> lost = OutputTargets.Lost(env, all, a);
                if (lost.Count > 0)
                {
                    foreach (string option in lost) await env.Stderr.WriteLineAsync("Warning: " + option + " of the first run cannot be written any more and is left out: " + env.ResolvePath(all.GetString(option))).ConfigureAwait(false);
                    all = JournalFiles.Restore(env, journal.Path, plan, a, lost);
                }
                string? damage = JournalFiles.DamageWarning(journal);
                if (damage != null) await env.Stderr.WriteLineAsync(ConsoleStyle.ForStderr(env, all.GetFlag("--no-color")).Yellow("Warning: ") + damage).ConfigureAwait(false);
                return await RunCommand.ExecuteAsync(env, all, journal, token).ConfigureAwait(false);
            }
        }

        private static async Task<int> ListAsync(CliEnvironment env, CancellationToken token)
        {
            int shown = 0;
            HashSet<string> active = new HashSet<string>(JournalCleaner.List(JournalFiles.Folder(env)).Where(f => f.KeepReason == JournalCleaner.InUse).Select(f => f.Path), StringComparer.Ordinal);
            foreach (string path in JournalFiles.List(env))
            {
                string line;
                if (active.Contains(path))
                {
                    int? process = FileRunJournal.OwnerOf(path);
                    await env.Stdout.WriteLineAsync("STILL RUNNING" + (process == null ? "" : " in process " + process.Value.ToString(CultureInfo.InvariantCulture)) + ", cannot be continued now  " + path).ConfigureAwait(false);
                    shown++;
                    continue;
                }
                try
                {
                    using (FileRunJournal journal = JournalFiles.Create(path))
                    {
                        List<RunJournalEntry> entries = await journal.ReadAsync(token).ConfigureAwait(false);
                        RunJournalPlan plan = entries[0].Plan!;
                        string? model;
                        plan.HostData.TryGetValue(JournalFiles.ModelKey, out model);
                        line = plan.StartedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC  " + (model ?? "?") + "  "
                            + entries.Count(e => e.Kind == RunJournalEntryKindEnum.Trial).ToString(CultureInfo.InvariantCulture) + " of " + plan.Trials.ToString(CultureInfo.InvariantCulture) + " trials";
                        RunJournalSummary summary = new RunJournalSummary(entries);
                        if (summary.EndedByErrors && summary.RepeatableTrials > 0) line += ", " + summary.RepeatableTrials.ToString(CultureInfo.InvariantCulture) + " ended with an error (--retry-errors)";
                        if (journal.DamagedLines > 0) line += ", " + journal.DamagedLines.ToString(CultureInfo.InvariantCulture) + " damaged line(s)";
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
                : "Continue one with 'waffle resume <journal>'. See ages and sizes with 'waffle journal list'. 'waffle journal delete --older-than <age>' deletes old ones.").ConfigureAwait(false);
            return ExitCodes.Success;
        }
    }
}
