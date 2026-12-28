namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Loads packs from folders. A malformed pack is returned with its problems instead of an exception, so a list of packs
    /// can show all of them. Loading runs nothing. Thread safe (stateless).
    /// </summary>
    public static class TaskPackLoader
    {
        /// <summary>
        /// Load one pack.
        /// </summary>
        /// <param name="directory">Folder with a waffle-pack.json. Not blank.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The pack. Check <see cref="TaskPack.IsValid"/>.</returns>
        /// <exception cref="ArgumentException">Directory is null or blank.</exception>
        /// <exception cref="WaffleConfigurationException">The folder does not exist.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public static async Task<TaskPack> LoadAsync(string directory, CancellationToken token)
        {
            Guard.NotBlank(directory, nameof(directory));
            string full = Path.GetFullPath(directory);
            if (!Directory.Exists(full)) throw new WaffleConfigurationException("Pack folder '" + full + "' does not exist.");
            List<PackProblem> problems = new List<PackProblem>();
            Dictionary<string, byte[]> files = await PackFileReader.ReadAsync(full, problems, token).ConfigureAwait(false);
            return Build(files, Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), full, problems);
        }

        /// <summary>
        /// Load every pack directly under a folder, sorted by folder name. Folders without a manifest are ignored.
        /// </summary>
        /// <param name="root">Folder that holds pack folders. Not blank.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Packs, including invalid ones. Empty when the folder does not exist.</returns>
        /// <exception cref="ArgumentException">Root is null or blank.</exception>
        /// <exception cref="OperationCanceledException">Canceled.</exception>
        public static async Task<List<TaskPack>> LoadAllAsync(string root, CancellationToken token)
        {
            Guard.NotBlank(root, nameof(root));
            List<TaskPack> ret = new List<TaskPack>();
            if (!Directory.Exists(root)) return ret;
            foreach (string directory in Directory.EnumerateDirectories(root).OrderBy(d => Path.GetFileName(d), StringComparer.Ordinal))
            {
                if (File.Exists(Path.Combine(directory, TaskPack.ManifestFileName))) ret.Add(await LoadAsync(directory, token).ConfigureAwait(false));
            }
            return ret;
        }

        /// <summary>
        /// Build a pack from files in memory, for a host that keeps packs somewhere other than a folder.
        /// </summary>
        /// <param name="files">Content by path inside the pack. Copied. Not null.</param>
        /// <returns>The pack. Check <see cref="TaskPack.IsValid"/>.</returns>
        /// <exception cref="ArgumentNullException">Files or one of its values is null.</exception>
        public static TaskPack FromFiles(IReadOnlyDictionary<string, byte[]> files)
        {
            ArgumentNullException.ThrowIfNull(files);
            Dictionary<string, byte[]> copy = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            List<PackProblem> problems = new List<PackProblem>();
            foreach (string path in files.Keys)
            {
                // Left out here as in a folder, or an uploaded folder would have another hash than the same folder on a disk.
                if (path.Split('/').Any(PackFileReader.IsClutter)) continue;
                byte[] content = files[path] ?? throw new ArgumentNullException(nameof(files), "File '" + path + "' has no content.");
                copy[path] = content.ToArray();
            }
            if (copy.Count > PackLimits.Files || copy.Values.Sum(c => (long)c.Length) > PackLimits.TotalBytes)
                problems.Add(PackProblem.Of(".", PackProblemCodes.PackTooLarge, "the pack has too many files or bytes"));
            return Build(copy, "pack", null, problems);
        }

        private static TaskPack Build(Dictionary<string, byte[]> files, string fallbackId, string? directory, List<PackProblem> problems)
        {
            PackFileReader.CheckNames(files.Keys, problems);
            byte[]? manifest;
            TaskPackManifest? parsed = null;
            if (!files.TryGetValue(TaskPack.ManifestFileName, out manifest)) problems.Add(PackProblem.Of(TaskPack.ManifestFileName, PackProblemCodes.ManifestMissing, "is missing"));
            else parsed = new PackManifestReader(problems).Read(manifest);
            if (parsed != null) new PackManifestValidator(files, problems).Check(parsed);
            return new TaskPack(parsed ?? new TaskPackManifest(), fallbackId, directory, files, problems);
        }
    }
}
