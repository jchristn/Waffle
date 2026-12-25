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

    /// <summary>
    /// waffle journal list|delete: the journals of unfinished runs, with age and size, and deleting old ones.
    /// </summary>
    public class JournalCommand : ICliCommand
    {
        /// <summary>
        /// Smallest age for --older-than.
        /// </summary>
        public static readonly TimeSpan MinAge = TimeSpan.FromHours(1);

        /// <summary>
        /// Largest age for --older-than.
        /// </summary>
        public static readonly TimeSpan MaxAge = TimeSpan.FromDays(3650);

        /// <inheritdoc />
        public string Name
        {
            get { return "journal"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "List the journals of unfinished runs with age and size, or delete old ones."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "journal list | delete --older-than <age> [--dry-run] [--yes]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Journal();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            string action = a.Positionals.Count < 1 ? "" : a.Positionals[0];
            if (action != "list" && action != "delete") throw new CliUsageException(action.Length < 1 ? "journal needs one of: list, delete." : "Unknown journal action '" + action + "'. Use list or delete.");
            string? given = a.GetString("--older-than");
            TimeSpan? age = given == null ? null : ParseAge(given);
            if (action == "list")
            {
                if (a.GetFlag("--dry-run") || a.GetFlag("--yes")) throw new CliUsageException("journal list deletes nothing, so it takes neither --dry-run nor --yes.");
                return await ListAsync(env, age).ConfigureAwait(false);
            }
            if (age == null) throw new CliUsageException("journal delete needs --older-than <age>, for example --older-than 30d.");
            return await DeleteAsync(env, age.Value, a.GetFlag("--dry-run"), a.GetFlag("--yes"), token).ConfigureAwait(false);
        }

        /// <summary>
        /// Read an age such as 30d or 12h.
        /// </summary>
        /// <param name="text">A whole number followed by d for days or h for hours. Not null.</param>
        /// <returns>Age between 1 hour and 3650 days.</returns>
        /// <exception cref="ArgumentNullException">text is null.</exception>
        /// <exception cref="CliUsageException">text is no age, or out of range.</exception>
        public static TimeSpan ParseAge(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            int number;
            char unit = text.Length < 2 ? ' ' : text[text.Length - 1];
            if ((unit != 'd' && unit != 'h') || !Int32.TryParse(text.AsSpan(0, text.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out number))
                throw new CliUsageException("--older-than needs a whole number of days or hours, such as 30d or 12h, not '" + text + "'.");
            double hours = unit == 'd' ? number * 24.0 : number;
            if (hours < MinAge.TotalHours || hours > MaxAge.TotalHours) throw new CliUsageException("--older-than must be between 1h and 3650d.");
            return TimeSpan.FromHours(hours);
        }

        private static async Task<int> ListAsync(CliEnvironment env, TimeSpan? age)
        {
            string folder = JournalFiles.Folder(env);
            DateTime now = DateTime.UtcNow;
            List<JournalFileInfo> files = JournalCleaner.List(folder).Where(f => age == null || f.Age(now) > age.Value).ToList();
            foreach (JournalFileInfo f in files) await env.Stdout.WriteLineAsync(Line(f, now)).ConfigureAwait(false);
            await env.Stderr.WriteLineAsync(files.Count < 1 ? "No journals" + (age == null ? "" : " that old") + " in " + folder + "."
                : Total(files) + " in " + folder + ". Continue a run with 'waffle resume <journal>', or delete old journals with 'waffle journal delete --older-than <age>'.").ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static async Task<int> DeleteAsync(CliEnvironment env, TimeSpan age, bool dryRun, bool yes, CancellationToken token)
        {
            string folder = JournalFiles.Folder(env);
            string? problem = JournalCleaner.FolderProblem(folder);
            if (problem != null)
            {
                await env.Stderr.WriteLineAsync("Nothing was deleted: " + problem + ", and journals are never deleted through a link.").ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            DateTime now = DateTime.UtcNow;
            DateTime before = now - age;
            List<JournalFileInfo> old = JournalCleaner.List(folder).Where(f => f.WrittenUtc < before).ToList();
            List<JournalFileInfo> wanted = old.Where(f => f.KeepReason == null).ToList();
            foreach (JournalFileInfo f in old.Where(f => f.KeepReason != null)) await env.Stderr.WriteLineAsync("Kept " + CliText.Printable(f.Path) + ": " + f.KeepReason + ".").ConfigureAwait(false);
            if (wanted.Count < 1)
            {
                await env.Stderr.WriteLineAsync("No journals to delete in " + folder + ".").ConfigureAwait(false);
                return ExitCodes.Success;
            }
            foreach (JournalFileInfo f in wanted) await env.Stdout.WriteLineAsync(Line(f, now)).ConfigureAwait(false);
            if (dryRun)
            {
                await env.Stderr.WriteLineAsync("Dry run: " + Total(wanted) + " would be deleted. Nothing was deleted.").ConfigureAwait(false);
                return ExitCodes.Success;
            }
            if (!yes)
            {
                if (env.StdinRedirected) throw new CliUsageException("The runs of these journals could not be resumed any more. Pass --yes to delete them when not interactive, or --dry-run to only list them.");
                await env.Stderr.WriteAsync("Delete " + Total(wanted) + "? Their runs cannot be resumed any more. [y/N] ").ConfigureAwait(false);
                await env.Stderr.FlushAsync(token).ConfigureAwait(false);
                string answer = ((await env.Stdin.ReadLineAsync(token).ConfigureAwait(false)) ?? "").Trim();
                if (!String.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) && !String.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    await env.Stderr.WriteLineAsync("Nothing was deleted.").ConfigureAwait(false);
                    return ExitCodes.Failure;
                }
            }
            List<JournalFileInfo> deleted = new List<JournalFileInfo>();
            foreach (JournalFileInfo f in wanted)
            {
                token.ThrowIfCancellationRequested();
                string? kept = JournalCleaner.Delete(f.Path, before);
                if (kept == null) deleted.Add(f);
                else await env.Stderr.WriteLineAsync("Kept " + CliText.Printable(f.Path) + ": " + kept + ".").ConfigureAwait(false);
            }
            await env.Stderr.WriteLineAsync("Deleted " + Total(deleted) + ".").ConfigureAwait(false);
            return deleted.Count == wanted.Count ? ExitCodes.Success : ExitCodes.Failure;
        }

        private static string Line(JournalFileInfo file, DateTime now)
        {
            return AgeText(file.Age(now)).PadLeft(8) + Size(file.Bytes).PadLeft(10) + "  " + CliText.Printable(file.Model.Length < 1 ? "?" : file.Model) + "  " + CliText.Printable(Path.GetFileName(file.Path))
                + (file.KeepReason == null ? "" : "  (" + file.KeepReason + ")");
        }

        private static string Total(List<JournalFileInfo> files)
        {
            return files.Count.ToString(CultureInfo.InvariantCulture) + (files.Count == 1 ? " journal" : " journals") + ", " + Size(files.Sum(f => f.Bytes));
        }

        private static string AgeText(TimeSpan age)
        {
            if (age.TotalHours < 1) return ((int)age.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " min";
            return age.TotalDays < 2 ? ((int)age.TotalHours).ToString(CultureInfo.InvariantCulture) + " h" : ((int)age.TotalDays).ToString(CultureInfo.InvariantCulture) + " days";
        }

        private static string Size(long bytes)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            if (bytes < 1024) return bytes.ToString(c) + " B";
            return bytes < 1024 * 1024 ? (bytes / 1024.0).ToString("0.0", c) + " KB" : (bytes / 1048576.0).ToString("0.0", c) + " MB";
        }
    }
}
