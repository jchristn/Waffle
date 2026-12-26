namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Packs;

    /// <summary>
    /// The packs and tasks that a command line names. Shared by 'waffle pack run' and 'waffle run'.
    /// </summary>
    public sealed class PackSelection
    {
        /// <summary>
        /// Packs, each once. Never null.
        /// </summary>
        public List<TaskPack> Packs { get; } = new List<TaskPack>();

        /// <summary>
        /// Tasks as pack/task, or empty for every task of every pack. Never null.
        /// </summary>
        public List<string> Tasks { get; } = new List<string>();

        /// <summary>
        /// Whether a selected task runs commands on this computer, which needs --allow-commands.
        /// </summary>
        public bool RunsCommands
        {
            get { return Packs.Any(p => p.Manifest.Tasks.Any(t => t.RunsCommands && (Tasks.Count < 1 || Tasks.Contains(p.Id + "/" + t.Id)))); }
        }

        /// <summary>
        /// Load the packs that names refer to. Nothing in them is run.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments, for --packs-dir. Not null.</param>
        /// <param name="names">Pack names or folders, each with an optional /task. Not null and without blanks.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The selection.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">A name is blank.</exception>
        /// <exception cref="WaffleConfigurationException">A pack or task does not exist, or a pack is invalid.</exception>
        public static async Task<PackSelection> LoadAsync(CliEnvironment env, ParsedArguments a, IReadOnlyList<string> names, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(names);
            PackSelection ret = new PackSelection();
            List<string> whole = new List<string>();
            foreach (string name in names)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(names));
                string? task = null;
                string packName = name;
                int slash = name.LastIndexOf('/');
                bool folder = IsPackFolder(env, name) || TaskPackCommand.Roots(env, a).Any(r => Directory.Exists(Path.Combine(r, name)));
                if (!folder && slash > 0)
                {
                    task = name.Substring(slash + 1);
                    packName = name.Substring(0, slash);
                }
                TaskPack pack = await TaskPackCommand.FindAsync(env, a, packName, token).ConfigureAwait(false);
                if (!pack.IsValid) throw new WaffleConfigurationException("Pack '" + pack.Id + "' is invalid. See 'waffle pack validate " + packName + "'.");
                TaskPack? same = ret.Packs.FirstOrDefault(p => p.Id == pack.Id);
                if (same != null && same.ContentHash != pack.ContentHash) throw new WaffleConfigurationException("Two different packs are named '" + pack.Id + "'.");
                if (same == null) ret.Packs.Add(pack);
                if (task == null) whole.Add(pack.Id);
                else if (pack.FindTask(task) == null) throw new WaffleConfigurationException("Pack '" + pack.Id + "' has no task '" + task + "'. Tasks: " + String.Join(", ", pack.Manifest.Tasks.Select(t => t.Id)) + ".");
                else ret.Tasks.Add(pack.Id + "/" + task);
            }
            if (ret.Tasks.Count > 0) foreach (TaskPack p in ret.Packs.Where(p => whole.Contains(p.Id))) ret.Tasks.AddRange(p.Manifest.Tasks.Select(t => p.Id + "/" + t.Id));
            return ret;
        }

        /// <summary>
        /// A name as it can be used from any folder: a pack folder gets its full path, other names stay as they are.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="name">Name, folder, or either with a /task. Not null.</param>
        /// <returns>Name.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static string FullName(CliEnvironment env, string name)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(name);
            if (IsPackFolder(env, name)) return env.ResolvePath(name);
            int slash = name.LastIndexOf('/');
            return slash > 0 && IsPackFolder(env, name.Substring(0, slash)) ? env.ResolvePath(name.Substring(0, slash)) + name.Substring(slash) : name;
        }

        private static bool IsPackFolder(CliEnvironment env, string name)
        {
            return File.Exists(Path.Combine(env.ResolvePath(name), TaskPack.ManifestFileName));
        }
    }
}
