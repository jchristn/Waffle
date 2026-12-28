namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Server.Core.Requests;

    /// <summary>
    /// Gives a copied task files of its own. Files in a folder that is named after the task go into a folder that is named
    /// after the copy. Files elsewhere stay shared.
    /// </summary>
    internal sealed class PackTaskFiles
    {
        private readonly PackContent _Content;
        private readonly string _Old;
        private readonly string _New;

        /// <summary>
        /// Files to copy.
        /// </summary>
        internal List<PackFileEdit> Edits { get; } = new List<PackFileEdit>();

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="content">Pack.</param>
        /// <param name="index">Task that is copied.</param>
        /// <param name="id">Id of the copy.</param>
        internal PackTaskFiles(PackContent content, int index, string id)
        {
            _Content = Require.NotNull(content, nameof(content));
            _Old = "/" + content.TaskId(Require.Range(index, 0, int.MaxValue, nameof(index))) + "/";
            // A folder that is left from a deleted task keeps its files.
            string root = "/" + Require.NotBlank(id, nameof(id));
            string folder = root;
            for (int i = 2; content.Files.Files.Keys.Any(f => ("/" + f).Contains(folder + "/", StringComparison.OrdinalIgnoreCase)); i++) folder = root + "-files-" + i;
            _New = folder + "/";
        }

        /// <summary>
        /// Let a task use the new files.
        /// </summary>
        /// <param name="task">The copy, with the paths of the task it comes from.</param>
        internal void Move(PackTaskDefinition task)
        {
            Require.NotNull(task, nameof(task));
            foreach (string path in _Content.FilesOf(task).Where(p => Moved(p) != p)) Edits.Add(new PackFileEdit { Path = Moved(path), From = path });
            HashSet<string> copied = new HashSet<string>(Edits.Select(e => e.From!), StringComparer.Ordinal);
            task.Setup = Folder(task.Setup, copied);
            task.Attachments = task.Attachments?.ConvertAll(f => File(f, copied)!);
            if (task.Reference != null)
            {
                task.Reference.Overlay = Folder(task.Reference.Overlay, copied);
                task.Reference.Output = File(task.Reference.Output, copied);
            }
            if (task.Grader == null) return;
            task.Grader.Overlay = Folder(task.Grader.Overlay, copied);
            task.Grader.Rubric = File(task.Grader.Rubric, copied);
            foreach (PackFilePair file in task.Grader.Files ?? new List<PackFilePair>()) file.Expected = File(file.Expected, copied);
        }

        private string Moved(string path)
        {
            string full = "/" + path;
            int at = full.IndexOf(_Old, StringComparison.Ordinal);
            return at < 0 ? path : (full.Substring(0, at) + _New + full.Substring(at + _Old.Length)).Substring(1);
        }

        private string? File(string? path, HashSet<string> copied)
        {
            return path != null && copied.Contains(path) ? Moved(path) : path;
        }

        private string? Folder(string? path, HashSet<string> copied)
        {
            if (path == null) return null;
            string folder = path.TrimEnd('/') + "/";
            return copied.Any(f => f.StartsWith(folder, StringComparison.Ordinal)) ? Moved(folder).TrimEnd('/') : path;
        }
    }
}
