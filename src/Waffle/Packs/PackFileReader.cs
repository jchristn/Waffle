namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Workspaces;

    /// <summary>
    /// Reads every file of a pack folder into memory and hashes it. Links are never followed. Thread safe (stateless).
    /// </summary>
    internal static class PackFileReader
    {
        internal static async Task<Dictionary<string, byte[]>> ReadAsync(string directory, List<PackProblem> problems, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(directory);
            ArgumentNullException.ThrowIfNull(problems);
            Dictionary<string, byte[]> ret = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            long total = 0;
            Stack<string> folders = new Stack<string>();
            folders.Push("");
            while (folders.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string folder = folders.Pop();
                List<FileSystemInfo> entries;
                try
                {
                    entries = new DirectoryInfo(Path.Combine(directory, folder)).EnumerateFileSystemInfos().ToList();
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    problems.Add(PackProblem.Of(folder.Length < 1 ? "." : folder, PackProblemCodes.FileUnreadable, "could not be read: " + ex.Message));
                    continue;
                }
                foreach (FileSystemInfo entry in entries)
                {
                    token.ThrowIfCancellationRequested();
                    if (IsClutter(entry.Name)) continue;
                    string rel = folder.Length < 1 ? entry.Name : folder + "/" + entry.Name;
                    if (entry.LinkTarget != null)
                    {
                        problems.Add(PackProblem.Of(rel, PackProblemCodes.Link, "is a link; a pack may not contain links"));
                        continue;
                    }
                    if (entry is DirectoryInfo)
                    {
                        if (IsReserved(entry.Name)) problems.Add(PackProblem.Of(rel, PackProblemCodes.ReservedName, "is a reserved folder name"));
                        else if (rel.Count(c => c == '/') + 1 >= PackLimits.Depth) problems.Add(PackProblem.Of(rel, PackProblemCodes.TooDeep, "is nested deeper than " + PackLimits.Depth + " folders", "limit", PackLimits.Depth.ToString(CultureInfo.InvariantCulture)));
                        else folders.Push(rel);
                        continue;
                    }
                    try
                    {
                        long length = ((FileInfo)entry).Length;
                        if (length > PackLimits.FileBytes)
                        {
                            problems.Add(PackProblem.Of(rel, PackProblemCodes.FileTooLarge, "has " + length.ToString(CultureInfo.InvariantCulture) + " bytes; the most allowed is " + PackLimits.FileBytes.ToString(CultureInfo.InvariantCulture), "limit", PackLimits.FileBytes.ToString(CultureInfo.InvariantCulture)));
                            continue;
                        }
                        total += length;
                        if (ret.Count >= PackLimits.Files || total > PackLimits.TotalBytes)
                        {
                            problems.Add(PackProblem.Of(".", PackProblemCodes.PackTooLarge, "the pack has more than " + PackLimits.Files + " files or " + PackLimits.TotalBytes.ToString(CultureInfo.InvariantCulture) + " bytes"));
                            return ret;
                        }
                        // A pipe or device reports no length and could block when opened, so nothing without a length is opened.
                        ret[rel] = length < 1 ? Array.Empty<byte>() : await File.ReadAllBytesAsync(entry.FullName, token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        problems.Add(PackProblem.Of(rel, PackProblemCodes.FileUnreadable, "could not be read: " + ex.Message));
                    }
                }
            }
            return ret;
        }

        internal static void CheckNames(IEnumerable<string> paths, List<PackProblem> problems)
        {
            ArgumentNullException.ThrowIfNull(paths);
            ArgumentNullException.ThrowIfNull(problems);
            Dictionary<string, string> seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths.OrderBy(p => p, StringComparer.Ordinal))
            {
                string? problem = WorkspacePath.Problem(path);
                if (problem == null && (path.Contains('\\') || path.Contains(':'))) problem = "contains a backslash or colon, which other systems do not allow";
                if (problem == null && WorkspacePath.Normalize(path) != path) problem = "is not a plain relative path";
                if (problem == null && path.Split('/').Any(IsReserved)) problem = "is in a reserved folder";
                if (problem != null) problems.Add(PackProblem.Of(path, PackProblemCodes.PathUnsafe, problem, "value", path));
                string? other;
                if (seen.TryGetValue(path, out other)) problems.Add(PackProblem.Of(path, PackProblemCodes.CaseConflict, "differs from " + other + " only in case", "other", other));
                else seen[path] = path;
            }
        }

        internal static string Hash(IReadOnlyDictionary<string, byte[]> files)
        {
            ArgumentNullException.ThrowIfNull(files);
            using (IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                foreach (string path in files.Keys.OrderBy(p => p, StringComparer.Ordinal))
                {
                    // Path, a zero byte that no path contains, then a hash of fixed length: no two packs give the same input.
                    hash.AppendData(Encoding.UTF8.GetBytes(path));
                    hash.AppendData(new byte[] { 0 });
                    hash.AppendData(SHA256.HashData(files[path]));
                }
                return "sha256:" + Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            }
        }

        internal static bool IsClutter(string name)
        {
            return name == ".DS_Store" || name == "Thumbs.db";
        }

        private static bool IsReserved(string name)
        {
            // Version control settings can run commands, and .waffle belongs to the workspace.
            return String.Equals(name, ".git", StringComparison.OrdinalIgnoreCase) || String.Equals(name, LocalWorkspace.WaffleFolder, StringComparison.OrdinalIgnoreCase);
        }
    }
}
