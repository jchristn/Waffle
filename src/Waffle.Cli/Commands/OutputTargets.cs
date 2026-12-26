namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;

    /// <summary>
    /// Finds out before a command sends its first request whether the files it will write can be written. Leaves nothing behind
    /// and does not change a file that exists. Thread safe (stateless).
    /// </summary>
    public static class OutputTargets
    {
        /// <summary>
        /// Options that say where the reports of a run go.
        /// </summary>
        public static IReadOnlyList<string> Reports { get; } = new string[] { "--output", "--markdown", "--results-dir" };

        // Enough to notice a full disk.
        private const int _ProbeBytes = 4096;

        /// <summary>
        /// Check the files that options name.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments. Not null.</param>
        /// <param name="options">Names of the options. One that was not given is skipped. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="CliUsageException">Two options name the same file.</exception>
        /// <exception cref="WaffleConfigurationException">A file cannot be written. The message names the option.</exception>
        public static void Check(CliEnvironment env, ParsedArguments a, params string[] options)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(options);
            Dictionary<string, string> seen = new Dictionary<string, string>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
            foreach (string option in options)
            {
                string? path = Path(env, a, option);
                if (path == null) continue;
                string? other;
                // Devices such as /dev/null take everything.
                if (seen.TryGetValue(path, out other) && !path.StartsWith("/dev/", StringComparison.Ordinal)) throw new CliUsageException(other + " and " + option + " name the same file.");
                seen[path] = option;
                string? problem = Problem(path, IsFolder(option));
                if (problem != null) throw new WaffleConfigurationException(option + (option == "--trace" ? ": the trace file" : "") + " cannot be written: " + path + ": " + problem);
            }
        }

        /// <summary>
        /// The report options of a run that is resumed. When the person names a new place for a report, a place stored in the
        /// journal that cannot be written any more is left out instead of ending the command.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="all">Stored and given options together. Not null.</param>
        /// <param name="now">Options given now. Not null.</param>
        /// <returns>Names of stored options to leave out.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<string> Lost(CliEnvironment env, ParsedArguments all, ParsedArguments now)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(all);
            ArgumentNullException.ThrowIfNull(now);
            if (!Reports.Any(now.Has)) return new List<string>();
            return Reports.Where(o => !now.Has(o) && Path(env, all, o) != null && Problem(Path(env, all, o)!, IsFolder(o)) != null).ToList();
        }

        /// <summary>
        /// Why a file cannot be written, or null when nothing speaks against it.
        /// </summary>
        /// <param name="path">Full path. Not blank.</param>
        /// <param name="folder">True when files will be created in the folder path, false when path itself will be written.</param>
        /// <returns>Reason, or null.</returns>
        /// <exception cref="ArgumentException">path is blank.</exception>
        public static string? Problem(string path, bool folder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            try
            {
                if (folder)
                {
                    if (File.Exists(path)) return "it is a file, not a folder.";
                    Probe(System.IO.Path.Combine(path, ".waffle-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp"));
                    return null;
                }
                if (Directory.Exists(path) || System.IO.Path.EndsInDirectorySeparator(path)) return "it is a folder, not a file.";
                FileInfo file = new FileInfo(path);
                if (file.LinkTarget != null) file = new FileInfo(file.ResolveLinkTarget(true)?.FullName ?? path);
                if (!file.Exists)
                {
                    Probe(file.FullName);
                    return null;
                }
                if (file.IsReadOnly) return "the file is read-only.";
                // Opening a pipe for a moment would tell its reader that everything was sent. Pipes and devices have no length.
                if (file.Length > 0) using (new FileStream(file.FullName, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException || ex is ArgumentException || ex is NotSupportedException)
            {
                return ex.Message;
            }
        }

        private static string? Path(CliEnvironment env, ParsedArguments a, string option)
        {
            string? value = a.GetString(option);
            return String.IsNullOrEmpty(value) || value == "-" ? null : env.ResolvePath(value);
        }

        private static bool IsFolder(string option)
        {
            return option == "--results-dir";
        }

        // Create the file, with its folders, and remove what was created.
        private static void Probe(string path)
        {
            List<string> created = new List<string>();
            for (string? dir = System.IO.Path.GetDirectoryName(path); !String.IsNullOrEmpty(dir) && !Directory.Exists(dir); dir = System.IO.Path.GetDirectoryName(dir)) created.Add(dir);
            try
            {
                if (created.Count > 0) Directory.CreateDirectory(created[0]);
                using (FileStream stream = new FileStream(path, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.Delete, BufferSize = 0, Options = FileOptions.DeleteOnClose }))
                    stream.Write(new byte[_ProbeBytes]);
            }
            finally
            {
                foreach (string dir in created) RemoveEmpty(dir);
            }
        }

        private static void RemoveEmpty(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Something else uses it by now.
            }
        }
    }
}
