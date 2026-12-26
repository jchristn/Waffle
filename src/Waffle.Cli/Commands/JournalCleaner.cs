namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security;
    using System.Text;
    using System.Text.Json;
    using Waffle.Exceptions;
    using Waffle.Journaling;

    /// <summary>
    /// Looks at the journals in a folder and deletes single ones. A file is only ever deleted while this class holds it open
    /// for itself alone, has read a plan of a run in its first line, and has seen that no link leads to it. Thread safe
    /// (stateless).
    /// </summary>
    public static class JournalCleaner
    {
        /// <summary>
        /// The reason for a file that a run has open, or that cannot be read.
        /// </summary>
        public const string InUse = "it is in use, so its run may be active";

        // The first line holds the plan. It names the suites and settings, which take far less.
        private const int _MaxPlanBytes = 16 * 1024 * 1024;

        /// <summary>
        /// Why nothing may be deleted in a folder, or null.
        /// </summary>
        /// <param name="folder">Folder. Not blank.</param>
        /// <returns>Reason, or null when it is a real folder or does not exist.</returns>
        /// <exception cref="ArgumentException">folder is blank.</exception>
        public static string? FolderProblem(string folder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            string? parent = Path.GetDirectoryName(full);
            foreach (string path in new string?[] { full, parent }.OfType<string>())
                if (IsLink(new DirectoryInfo(path))) return path + " is a symbolic link";
            return null;
        }

        /// <summary>
        /// The *.jsonl files directly in a folder, oldest write first. Changes nothing.
        /// </summary>
        /// <param name="folder">Folder. Not blank. It may not exist.</param>
        /// <returns>Files.</returns>
        /// <exception cref="ArgumentException">folder is blank.</exception>
        public static List<JournalFileInfo> List(string folder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            if (!Directory.Exists(folder)) return new List<JournalFileInfo>();
            return new DirectoryInfo(folder).EnumerateFileSystemInfos("*.jsonl").Select(i => Look(i.FullName)).OrderBy(i => i.WrittenUtc).ThenBy(i => i.Path, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Delete a journal if it is still one that may be deleted and is old enough. Everything is checked again.
        /// </summary>
        /// <param name="path">File. Not blank.</param>
        /// <param name="writtenBeforeUtc">The file must have been written before this time, in UTC. Any value is valid.</param>
        /// <returns>Null when it was deleted, otherwise why it stays.</returns>
        /// <exception cref="ArgumentException">path is blank.</exception>
        public static string? Delete(string path, DateTime writtenBeforeUtc)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            string? problem = FolderProblem(Path.GetDirectoryName(Path.GetFullPath(path))!);
            if (problem != null) return problem;
            string model;
            return Inspect(path, writtenBeforeUtc, out model);
        }

        private static JournalFileInfo Look(string path)
        {
            FileInfo file = new FileInfo(path);
            string model;
            string? keep = Inspect(path, null, out model);
            return new JournalFileInfo(path, file.Exists ? file.LastWriteTimeUtc : DateTime.UnixEpoch, file.Exists && file.LinkTarget == null ? file.Length : 0, model, keep);
        }

        // Checks a file while nobody else can use it, and deletes it before letting go when a time is given.
        private static string? Inspect(string path, DateTime? deleteBeforeUtc, out string model)
        {
            model = "";
            try
            {
                FileInfo file = new FileInfo(path);
                if (IsLink(file)) return "it is a symbolic link";
                if (Directory.Exists(path)) return "it is a folder";
                if (!file.Exists) return "it is gone";
                // A run keeps its journal open for writing, and resume holds it from the start. On Unix only asking for the
                // file alone conflicts with that. On Windows any opening that does not share writing does, and sharing
                // deletion lets this process delete what it holds.
                FileShare share = OperatingSystem.IsWindows() ? FileShare.Delete : FileShare.None;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, share))
                {
                    RunJournalPlan? plan = Plan(stream);
                    if (plan == null) return "it is not a run journal";
                    string? name;
                    if (plan.HostData.TryGetValue(JournalFiles.ModelKey, out name)) model = name ?? "";
                    if (deleteBeforeUtc == null) return null;
                    file.Refresh();
                    if (file.LastWriteTimeUtc >= deleteBeforeUtc.Value) return "it was written a moment ago";
                    // The path may lead elsewhere by now. Deleting a link would only remove the link, but it is not ours.
                    if (IsLink(file)) return "it is a symbolic link";
                    File.Delete(path);
                    // Left by a run that was killed.
                    File.Delete(FileRunJournal.OwnerPath(path));
                    return null;
                }
            }
            catch (FileNotFoundException)
            {
                return "it is gone";
            }
            catch (UnauthorizedAccessException)
            {
                return "it cannot be opened for writing";
            }
            catch (IOException)
            {
                return InUse;
            }
            catch (SecurityException)
            {
                return "it cannot be opened for writing";
            }
        }

        private static RunJournalPlan? Plan(FileStream stream)
        {
            using (MemoryStream line = new MemoryStream())
            {
                byte[] buffer = new byte[65536];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    int end = Array.IndexOf(buffer, (byte)'\n', 0, read);
                    line.Write(buffer, 0, end < 0 ? read : end);
                    if (line.Length > _MaxPlanBytes) return null;
                    if (end < 0) continue;
                    try
                    {
                        RunJournalEntry entry = RunJournalJson.Deserialize(Encoding.UTF8.GetString(line.ToArray()));
                        return entry.Kind == RunJournalEntryKindEnum.Plan ? entry.Plan : null;
                    }
                    catch (Exception e) when (e is JsonException || e is ArgumentException || e is WaffleException)
                    {
                        return null;
                    }
                }
            }
            return null;
        }

        private static bool IsLink(FileSystemInfo item)
        {
            return item.LinkTarget != null || (item.Exists && (item.Attributes & FileAttributes.ReparsePoint) != 0);
        }
    }
}
