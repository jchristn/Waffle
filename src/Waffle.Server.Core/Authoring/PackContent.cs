namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Packs;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Workspaces;

    /// <summary>
    /// A pack with its files. Never changes: a change gives a new one. Nothing here runs a command.
    /// </summary>
    internal sealed class PackContent
    {
        private readonly Lazy<PackText?> _Text;
        private readonly Lazy<TaskPack> _Loaded;
        private readonly Lazy<List<PackIssue>> _Issues;
        private readonly Lazy<Dictionary<int, PackTaskDefinition>> _Definitions;
        private readonly Lazy<Dictionary<string, int>> _Users;

        /// <summary>
        /// Record.
        /// </summary>
        internal Pack Pack { get; }

        /// <summary>
        /// Files.
        /// </summary>
        internal FileSet Files { get; }

        /// <summary>
        /// Id of the record of each file by path. Empty for files that are not stored.
        /// </summary>
        internal IReadOnlyDictionary<string, string> Ids { get; }

        /// <summary>
        /// The document, or null when it cannot be read.
        /// </summary>
        internal PackText? Text
        {
            get { return _Text.Value; }
        }

        /// <summary>
        /// The pack as <c>waffle</c> and a runner read it.
        /// </summary>
        internal TaskPack Loaded
        {
            get { return _Loaded.Value; }
        }

        /// <summary>
        /// What is wrong with it.
        /// </summary>
        internal IReadOnlyList<PackIssue> Issues
        {
            get { return _Issues.Value; }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="pack">Record.</param>
        /// <param name="files">Files.</param>
        /// <param name="ids">Id of the record of each file by path, or null.</param>
        internal PackContent(Pack pack, FileSet files, IReadOnlyDictionary<string, string>? ids = null)
        {
            Pack = Require.NotNull(pack, nameof(pack));
            Files = Require.NotNull(files, nameof(files));
            Ids = ids ?? new Dictionary<string, string>();
            _Text = new Lazy<PackText?>(() => files.Files.TryGetValue(TaskPack.ManifestFileName, out byte[]? content) ? PackText.Parse(content) : null);
            _Loaded = new Lazy<TaskPack>(() => TaskPackLoader.FromFiles(files.Files));
            _Issues = new Lazy<List<PackIssue>>(() => Loaded.Problems.Select(p => new PackIssue(p)).ToList());
            _Definitions = new Lazy<Dictionary<int, PackTaskDefinition>>(ReadTasks);
            _Users = new Lazy<Dictionary<string, int>>(CountUsers);
        }

        /// <summary>
        /// The same record with other files.
        /// </summary>
        /// <param name="files">Files.</param>
        /// <returns>Pack.</returns>
        internal PackContent With(FileSet files)
        {
            return new PackContent(Pack, files, Ids);
        }

        /// <summary>
        /// The same pack with another document.
        /// </summary>
        /// <param name="text">Document.</param>
        /// <returns>Pack.</returns>
        internal PackContent With(PackText text)
        {
            Require.NotNull(text, nameof(text));
            return With(Files.With(TaskPack.ManifestFileName, text.Bytes));
        }

        /// <summary>
        /// Id of a task as the document says it.
        /// </summary>
        /// <param name="index">Place, 0 or more.</param>
        /// <returns>Id, or null when it has none.</returns>
        internal string? TaskId(int index)
        {
            Require.Range(index, 0, int.MaxValue, nameof(index));
            return Text != null && index < Text.Tasks.Count ? TestText.Plain(Text.Tasks[index], "id") : null;
        }

        /// <summary>
        /// Place of a task.
        /// </summary>
        /// <param name="id">Task id.</param>
        /// <returns>Place, or -1.</returns>
        internal int IndexOf(string id)
        {
            Require.NotNull(id, nameof(id));
            for (int i = 0; Text != null && i < Text.Tasks.Count; i++) if (TaskId(i) == id) return i;
            return -1;
        }

        /// <summary>
        /// Files of the pack that a task names, or that are in a folder it names.
        /// </summary>
        /// <param name="task">Task.</param>
        /// <returns>Paths, sorted.</returns>
        internal List<string> FilesOf(PackTaskDefinition task)
        {
            Require.NotNull(task, nameof(task));
            SortedSet<string> ret = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string? folder in new string?[] { task.Setup, task.Grader?.Overlay, task.Reference?.Overlay }) ret.UnionWith(Inside(folder));
            List<string?> names = new List<string?>(task.Attachments ?? new List<string>()) { task.Grader?.Rubric, task.Reference?.Output };
            names.AddRange((task.Grader?.Files ?? new List<PackFilePair>()).Select(f => f.Expected));
            foreach (string? name in names)
            {
                string? path = Path(name);
                if (path != null && Files.Files.ContainsKey(path)) ret.Add(path);
            }
            return ret.ToList();
        }

        /// <summary>
        /// Every task that can be read, by place.
        /// </summary>
        internal IReadOnlyDictionary<int, PackTaskDefinition> Definitions
        {
            get { return _Definitions.Value; }
        }

        /// <summary>
        /// Files of a task that neither another task nor the starting files have.
        /// </summary>
        /// <param name="index">Place of the task, 0 or more.</param>
        /// <returns>Paths, sorted.</returns>
        internal List<string> OwnFilesOf(int index)
        {
            // Of a task that cannot be read nobody knows what it uses.
            if (Text == null || !Definitions.TryGetValue(Require.Range(index, 0, int.MaxValue, nameof(index)), out PackTaskDefinition? task) || Definitions.Count < Text.Tasks.Count) return new List<string>();
            return FilesOf(task).Where(f => _Users.Value.GetValueOrDefault(f) == 1).ToList();
        }

        private Dictionary<int, PackTaskDefinition> ReadTasks()
        {
            Dictionary<int, PackTaskDefinition> ret = new Dictionary<int, PackTaskDefinition>();
            for (int i = 0; Text != null && i < Text.Tasks.Count; i++)
            {
                PackTaskDefinition task = PackJson.Read<PackTaskDefinition>(Text.Tasks[i], out string? error);
                if (error == null) ret[i] = task;
            }
            return ret;
        }

        // How many tasks use a file. The starting files and the document belong to all of them.
        private Dictionary<string, int> CountUsers()
        {
            Dictionary<string, int> ret = new Dictionary<string, int>(StringComparer.Ordinal) { { TaskPack.ManifestFileName, 2 } };
            foreach (string path in Inside(Loaded.Manifest.Fixture.Path)) ret[path] = 2;
            foreach (PackTaskDefinition task in Definitions.Values) foreach (string path in FilesOf(task)) ret[path] = ret.GetValueOrDefault(path) + 1;
            return ret;
        }

        /// <summary>
        /// A file, described for people.
        /// </summary>
        /// <param name="path">Path of a file.</param>
        /// <returns>Description.</returns>
        internal PackFileInfo Info(string path)
        {
            byte[] content = Files.Files[Require.NotBlank(path, nameof(path))];
            string? text = Decode(content);
            int lone = 0;
            int pairs = 0;
            for (int i = 0; text != null && i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                if (i > 0 && text[i - 1] == '\r') pairs++;
                else lone++;
            }
            return new PackFileInfo
            {
                Id = Ids.TryGetValue(path, out string? id) ? id : "", Path = path, SizeBytes = content.LongLength, Hash = FileSet.HashOf(content), Text = text != null, ByteOrderMark = text != null && text.StartsWith('\uFEFF'),
                LineEnding = lone > 0 && pairs > 0 ? PackLineEndings.Mixed : pairs > 0 ? PackLineEndings.Crlf : lone > 0 ? PackLineEndings.Lf : PackLineEndings.None
            };
        }

        /// <summary>
        /// Decode a file as text.
        /// </summary>
        /// <param name="content">Bytes.</param>
        /// <returns>Text with its byte order mark, or null when it is no text.</returns>
        internal static string? Decode(byte[] content)
        {
            Require.NotNull(content, nameof(content));
            if (Array.IndexOf(content, (byte)0) >= 0) return null;
            try
            {
                return new UTF8Encoding(false, true).GetString(content);
            }
            catch (DecoderFallbackException)
            {
                return null;
            }
        }

        private List<string> Inside(string? folder)
        {
            string? path = Path(folder);
            return path == null ? new List<string>() : Files.Files.Keys.Where(f => f.StartsWith(path + "/", StringComparison.Ordinal)).ToList();
        }

        private static string? Path(string? value)
        {
            return value == null || WorkspacePath.Problem(value) != null ? null : WorkspacePath.Normalize(value);
        }
    }
}
