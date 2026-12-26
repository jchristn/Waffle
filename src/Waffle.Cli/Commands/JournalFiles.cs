namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Exceptions;
    using Waffle.Journaling;
    using Waffle.Reporting;

    /// <summary>
    /// The journals the waffle command keeps, and the arguments stored in them so that 'waffle resume' can repeat a run
    /// from its journal alone. Secret values are never stored. Thread safe (stateless).
    /// </summary>
    public static class JournalFiles
    {
        /// <summary>
        /// Name of the journal entry that holds the arguments, as a JSON list.
        /// </summary>
        public const string ArgumentsKey = "waffle.arguments";

        /// <summary>
        /// Name of the journal entry that lists the secret options left out, separated by commas.
        /// </summary>
        public const string LeftOutKey = "waffle.leftOut";

        /// <summary>
        /// Name of the journal entry that holds the model.
        /// </summary>
        public const string ModelKey = "waffle.model";

        // Paths in these options are stored in full, so a run can be resumed from any folder.
        private static readonly string[] _PathOptions = new[] { "--output", "--markdown", "--results-dir", "--suite-dir", "--log-file", "--judge-calibration", "--trace", "--packs-dir", "--workspace-dir" };
        private static readonly string[] _NotStored = new[] { "--journal", "--no-journal", "--dry-run", "--help" };
        // A person gives permission to run commands each time. A journal must not carry it to another day or computer.
        private const string _Permission = "--allow-commands";

        /// <summary>
        /// Folder of the journals kept by default: journals in the configuration folder.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <returns>Full path. The folder may not exist.</returns>
        public static string Folder(CliEnvironment env)
        {
            ArgumentNullException.ThrowIfNull(env);
            return Path.Combine(env.ResolveConfigDirectory(), "journals");
        }

        /// <summary>
        /// A new journal path in the default folder. Creates the folder and checks that it can be written.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="model">Model, for the name.</param>
        /// <param name="label">Label, for the name, or null.</param>
        /// <returns>Full path of a file that does not exist.</returns>
        /// <exception cref="IOException">The folder cannot be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The folder cannot be written.</exception>
        public static string NewPath(CliEnvironment env, string? model, string? label)
        {
            CliGuard.NotNull(env, nameof(env));
            string folder = Folder(env);
            if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
            else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            string id = Guid.NewGuid().ToString("N").Substring(0, 8);
            string probe = Path.Combine(folder, "." + id + ".tmp");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return Path.Combine(folder, ReportFileNames.BaseName(DateTime.UtcNow, model ?? "", label) + "-" + id + ".jsonl");
        }

        /// <summary>
        /// True for a journal in the default folder. Those are deleted once their run is complete.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="path">Journal path. Not null.</param>
        /// <returns>True in the default folder.</returns>
        public static bool IsDefault(CliEnvironment env, string path)
        {
            CliGuard.NotNull(env, nameof(env));
            ArgumentNullException.ThrowIfNull(path);
            return String.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(Folder(env)), StringComparison.Ordinal);
        }

        /// <summary>
        /// Journals in the default folder, oldest name first.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <returns>Full paths.</returns>
        public static List<string> List(CliEnvironment env)
        {
            CliGuard.NotNull(env, nameof(env));
            string folder = Folder(env);
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.jsonl").OrderBy(f => f, StringComparer.Ordinal).ToList() : new List<string>();
        }

        /// <summary>
        /// Find a journal by path, or by its name in the default folder.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="value">Path or name. Not blank.</param>
        /// <returns>Full path. The file may not exist.</returns>
        public static string Find(CliEnvironment env, string value)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            string path = env.ResolvePath(value);
            if (File.Exists(path)) return path;
            foreach (string name in new[] { value, value + ".jsonl" })
            {
                string kept = Path.Combine(Folder(env), Path.GetFileName(name));
                if (File.Exists(kept)) return kept;
            }
            return path;
        }

        /// <summary>
        /// A journal object for a file, set up as the waffle command uses it: it names this process while it is open, and skips
        /// damaged lines when a run continues. The file is not opened yet.
        /// </summary>
        /// <param name="path">Path. Not blank.</param>
        /// <returns>Journal. Dispose it.</returns>
        /// <exception cref="ArgumentException">path is blank.</exception>
        public static FileRunJournal Create(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            return new FileRunJournal(path) { NameOwner = true, SkipDamagedLines = true };
        }

        /// <summary>
        /// What to say about lines of a journal that could not be read, or null when there are none.
        /// </summary>
        /// <param name="journal">Journal, after it was read. Not null.</param>
        /// <returns>One sentence or more, or null.</returns>
        /// <exception cref="ArgumentNullException">journal is null.</exception>
        public static string? DamageWarning(FileRunJournal journal)
        {
            ArgumentNullException.ThrowIfNull(journal);
            if (journal.DamagedLines < 1) return null;
            return journal.DamagedLines.ToString(CultureInfo.InvariantCulture) + (journal.DamagedLines == 1 ? " line" : " lines") + " of the journal " + journal.Path
                + " cannot be read and " + (journal.DamagedLines == 1 ? "is" : "are") + " skipped. Trials whose result was lost run again.";
        }

        /// <summary>
        /// Store the arguments of a run in its journal.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="journal">Journal, before the run starts. Not null.</param>
        /// <param name="a">Arguments of the run. Not null.</param>
        /// <param name="model">Model.</param>
        /// <param name="secrets">Secret values. An option that contains one is left out.</param>
        /// <param name="settled">Options whose value this machine or the settings decided, stored unless they were given.</param>
        public static void Store(CliEnvironment env, FileRunJournal journal, ParsedArguments a, string? model, IEnumerable<string>? secrets, IEnumerable<KeyValuePair<string, string>> settled)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(journal);
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(settled);
            List<string> values = (secrets ?? new List<string>()).Where(s => !String.IsNullOrEmpty(s)).ToList();
            List<string> args = new List<string>();
            List<string> leftOut = new List<string>();
            foreach (OptionDefinition o in OptionTables.Run().Where(x => a.Has(x.Name) && !_NotStored.Contains(x.Name, StringComparer.Ordinal)))
            {
                List<string> given = a.GetStrings(o.Name);
                if (o.Name == _Permission)
                {
                    leftOut.Add(o.Name);
                    continue;
                }
                if (o.Secret || given.Any(v => values.Any(s => v.Contains(s, StringComparison.Ordinal))))
                {
                    leftOut.Add(o.Name);
                    continue;
                }
                if (o.Kind == OptionKindEnum.Flag) args.Add(o.Name);
                else args.AddRange(given.Select(v => o.Name + "=" + FullPath(env, o.Name, v)));
            }
            args.AddRange(settled.Where(s => !a.Has(s.Key)).Select(s => s.Key + "=" + s.Value));
            journal.HostData[ArgumentsKey] = JsonSerializer.Serialize(args, CliJsonContext.Default.ListString);
            if (leftOut.Count > 0) journal.HostData[LeftOutKey] = String.Join(",", leftOut);
            string name = model ?? "";
            foreach (string s in values) name = name.Replace(s, "***", StringComparison.Ordinal);
            journal.HostData[ModelKey] = name;
        }

        /// <summary>
        /// The arguments to resume a run with: the stored ones, with each option given now in place of the stored one.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="path">Journal path, for messages.</param>
        /// <param name="plan">Plan of the journal. Not null.</param>
        /// <param name="now">Arguments given to resume. Not null.</param>
        /// <param name="leaveOut">Names of stored options to leave out, or null for none.</param>
        /// <returns>Arguments for the run command.</returns>
        /// <exception cref="CliUsageException">The journal has no arguments, or a secret must be given again.</exception>
        public static ParsedArguments Restore(CliEnvironment env, string path, RunJournalPlan plan, ParsedArguments now, IReadOnlyCollection<string>? leaveOut = null)
        {
            CliGuard.NotNull(path, nameof(path));
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentNullException.ThrowIfNull(now);
            string? json;
            if (!plan.HostData.TryGetValue(ArgumentsKey, out json))
                throw new CliUsageException("The journal " + path + " was not written by the waffle command, so its options are unknown. Resume it with the program that started it.");
            List<string> args;
            try
            {
                args = JsonSerializer.Deserialize(json, CliJsonContext.Default.ListString) ?? new List<string>();
            }
            catch (JsonException e)
            {
                throw new CliUsageException("The options stored in the journal " + path + " cannot be read: " + e.Message);
            }
            HashSet<string> replaced = new HashSet<string>(now.Given, StringComparer.Ordinal);
            if (replaced.Contains("--api-key") || replaced.Contains("--api-key-env"))
            {
                replaced.Add("--api-key");
                replaced.Add("--api-key-env");
            }
            string? leftOut;
            if (plan.HostData.TryGetValue(LeftOutKey, out leftOut))
            {
                List<string> missing = leftOut.Split(',').Where(o => !replaced.Contains(o) && !(o == "--api-key" && !String.IsNullOrEmpty(env.GetEnvironmentVariable("WAFFLE_API_KEY")))).ToList();
                if (missing.Remove(_Permission))
                    throw new CliUsageException("The run was started with " + _Permission + ". Journals do not keep that permission, so give it again. The commands are printed before anything runs."
                        + (missing.Count > 0 ? " Also give " + String.Join(" and ", missing) + " again: secret values are not kept in journals either." : ""));
                if (missing.Count > 0)
                    throw new CliUsageException("The run was started with " + String.Join(" and ", missing) + ". Secret values are not kept in journals, so give " + (missing.Count == 1 ? "it" : "them") + " again.");
            }
            List<OptionDefinition> table = OptionTables.Run();
            // Never stored: it is a choice for this one time.
            table.Add(OptionTables.RetryErrors());
            ParsedArguments stored = ArgumentParser.Parse(args, table, 0);
            List<string> merged = new List<string>();
            foreach (OptionDefinition o in table)
            {
                ParsedArguments from = replaced.Contains(o.Name) ? now : stored;
                if (!from.Has(o.Name) || (leaveOut != null && leaveOut.Contains(o.Name, StringComparer.Ordinal))) continue;
                if (o.Kind == OptionKindEnum.Flag) merged.Add(o.Name);
                else merged.AddRange(from.GetStrings(o.Name).Select(v => o.Name + "=" + v));
            }
            return ArgumentParser.Parse(merged, table, 0);
        }

        private static string FullPath(CliEnvironment env, string option, string value)
        {
            if (option == "--pack") return PackSelection.FullName(env, value);
            if (option == "--run-profile") return RunProfileFiles.FindFile(env, value) ?? value;
            if (value.Length < 1 || value == "-" || !_PathOptions.Contains(option, StringComparer.Ordinal)) return value;
            return env.ResolvePath(value);
        }

        /// <summary>
        /// The command that continues the run of a journal, with a place for each option that the journal does not keep.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="journal">Journal of the run. Not null.</param>
        /// <returns>Command to paste.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<string> ResumeLineAsync(CliEnvironment env, FileRunJournal journal)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(journal);
            string? leftOut = null;
            try
            {
                // Also after Ctrl+C, so without the token of the run.
                (await journal.ReadAsync(CancellationToken.None).ConfigureAwait(false))[0].Plan!.HostData.TryGetValue(LeftOutKey, out leftOut);
            }
            catch (Exception e) when (e is WaffleConfigurationException || e is IOException || e is UnauthorizedAccessException)
            {
                leftOut = null;
            }
            string line = "waffle resume " + CliText.Quote(journal.Path);
            foreach (string option in (leftOut ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (option == "--api-key" && !String.IsNullOrEmpty(env.GetEnvironmentVariable("WAFFLE_API_KEY"))) continue;
                line += " " + option + (option == _Permission ? "" : " <value>");
            }
            return line;
        }

        /// <summary>
        /// Text for a run that errors ended.
        /// </summary>
        /// <param name="journal">Journal of the run. Not null.</param>
        /// <returns>One line, or null when something else ended the run or the journal cannot be read.</returns>
        public static async Task<string?> RetryHintAsync(FileRunJournal journal)
        {
            ArgumentNullException.ThrowIfNull(journal);
            try
            {
                // Also after Ctrl+C, so without the token of the run.
                RunJournalSummary summary = new RunJournalSummary(await journal.ReadAsync(CancellationToken.None).ConfigureAwait(false));
                if (!summary.EndedByErrors || summary.RepeatableTrials < 1) return null;
                return "Errors ended this run. Add --retry-errors to run the " + summary.RepeatableTrials.ToString(CultureInfo.InvariantCulture) + " trial(s) again that failed; otherwise they stay failed.";
            }
            catch (Exception e) when (e is WaffleConfigurationException || e is IOException || e is UnauthorizedAccessException)
            {
                // The report is written already, and resuming would show the problem.
                return null;
            }
        }
    }
}
