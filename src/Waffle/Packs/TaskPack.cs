namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Exceptions;
    using Waffle.Workspaces;

    /// <summary>
    /// A pack held in memory. Its files are read once, so what runs is exactly what the content hash covers even when the
    /// folder changes later. Thread safe as long as nobody changes the manifest.
    /// </summary>
    public class TaskPack
    {
        /// <summary>
        /// Name of the manifest file.
        /// </summary>
        public const string ManifestFileName = "waffle-pack.json";

        private readonly Dictionary<string, byte[]> _Files;

        /// <summary>
        /// The manifest. When the file was missing or was not JSON, this is an empty manifest and the pack is invalid.
        /// Never null.
        /// </summary>
        public TaskPackManifest Manifest { get; }

        /// <summary>
        /// Pack id, or the folder name when the manifest has none. Never null.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Folder the pack was read from, or null when it came from memory.
        /// </summary>
        public string? Directory { get; }

        /// <summary>
        /// SHA-256 over the path and content of every file, as sha256: and 64 hexadecimal digits. Any change to any file
        /// changes it. File permissions and dates do not count.
        /// </summary>
        public string ContentHash { get; }

        /// <summary>
        /// Everything wrong with the pack. Never null.
        /// </summary>
        public IReadOnlyList<PackProblem> Problems { get; }

        /// <summary>
        /// Paths of all files, sorted. Never null.
        /// </summary>
        public IReadOnlyList<string> Files { get; }

        /// <summary>
        /// True when no problem was found.
        /// </summary>
        public bool IsValid
        {
            get { return Problems.Count < 1; }
        }

        /// <summary>
        /// True when validating or grading any part of the pack runs commands.
        /// </summary>
        public bool RunsCommands
        {
            get { return Commands().Count > 0; }
        }

        internal TaskPack(TaskPackManifest manifest, string fallbackId, string? directory, Dictionary<string, byte[]> files, List<PackProblem> problems)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            ArgumentNullException.ThrowIfNull(fallbackId);
            ArgumentNullException.ThrowIfNull(files);
            ArgumentNullException.ThrowIfNull(problems);
            Manifest = manifest;
            Id = manifest.Id.Length > 0 ? manifest.Id : fallbackId;
            Directory = directory;
            _Files = files;
            Files = files.Keys.OrderBy(p => p, StringComparer.Ordinal).ToList();
            ContentHash = PackFileReader.Hash(files);
            List<PackProblem> kept = problems.Take(PackLimits.Problems).ToList();
            if (problems.Count > kept.Count) kept.Add(PackProblem.Of(".", PackProblemCodes.More, "and " + (problems.Count - kept.Count) + " more problems", "count", (problems.Count - kept.Count).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Problems = kept;
        }

        /// <summary>
        /// Find a task.
        /// </summary>
        /// <param name="id">Task id, or null.</param>
        /// <returns>The task, or null.</returns>
        public PackTask? FindTask(string? id)
        {
            return Manifest.Tasks.FirstOrDefault(t => String.Equals(t.Id, id, StringComparison.Ordinal));
        }

        /// <summary>
        /// Read a file of the pack.
        /// </summary>
        /// <param name="path">Path inside the pack.</param>
        /// <returns>A copy of its bytes.</returns>
        /// <exception cref="WorkspacePathException">The path is not a relative path inside the pack.</exception>
        /// <exception cref="WaffleConfigurationException">There is no such file.</exception>
        public byte[] ReadFile(string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            byte[]? content;
            if (!_Files.TryGetValue(WorkspacePath.Normalize(path), out content)) throw new WaffleConfigurationException("Pack '" + Id + "' has no file '" + path + "'.");
            return content.ToArray();
        }

        /// <summary>
        /// List the files under a folder of the pack.
        /// </summary>
        /// <param name="folder">Folder inside the pack.</param>
        /// <returns>Paths relative to the folder, sorted.</returns>
        /// <exception cref="WorkspacePathException">The path is not a relative path inside the pack.</exception>
        public List<string> FilesIn(string folder)
        {
            ArgumentNullException.ThrowIfNull(folder);
            string prefix = WorkspacePath.Normalize(folder) + "/";
            return Files.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).Select(f => f.Substring(prefix.Length)).ToList();
        }

        /// <summary>
        /// The tools a task needs.
        /// </summary>
        /// <param name="task">Task. Not null.</param>
        /// <returns>Tools.</returns>
        /// <exception cref="ArgumentNullException">Task is null.</exception>
        public List<PackTool> ToolsFor(PackTask task)
        {
            ArgumentNullException.ThrowIfNull(task);
            return Manifest.Toolchain.Where(t => task.Toolchain == null || task.Toolchain.Contains(t.Name)).ToList();
        }

        /// <summary>
        /// Every command the pack can run, as text for a person who decides whether to allow it.
        /// </summary>
        /// <returns>Distinct commands: tool probes, checks, then graders in task order.</returns>
        public List<string> Commands()
        {
            List<PackCommand> all = new List<PackCommand>();
            all.AddRange(Manifest.Toolchain.Select(t => t.Probe));
            all.AddRange(Manifest.Checks.Build);
            all.AddRange(Manifest.Checks.Test);
            foreach (PackTask t in Manifest.Tasks) all.AddRange(t.Grader.Commands);
            return all.Select(c => c.ToString()).Distinct(StringComparer.Ordinal).ToList();
        }
    }
}
