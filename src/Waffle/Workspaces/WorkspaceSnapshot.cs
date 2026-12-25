namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The files of a workspace at one moment.
    /// </summary>
    public class WorkspaceSnapshot
    {
        private Dictionary<string, WorkspaceFile> _Files = new Dictionary<string, WorkspaceFile>(StringComparer.Ordinal);
        private List<string> _Unreadable = new List<string>();

        /// <summary>
        /// Files by path. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, WorkspaceFile> Files
        {
            get { return _Files; }
            set { _Files = Guard.NotNull(value); }
        }

        /// <summary>
        /// Files and folders that could not be read. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Unreadable
        {
            get { return _Unreadable; }
            set { _Unreadable = Guard.NoNulls(value); }
        }

        /// <summary>
        /// List what changed between this snapshot and a later one, sorted by path.
        /// </summary>
        /// <param name="later">The later snapshot. Not null.</param>
        /// <returns>Changes. A file that became a link, or the reverse, is modified.</returns>
        /// <exception cref="ArgumentNullException">Later is null.</exception>
        public List<WorkspaceChange> ChangesTo(WorkspaceSnapshot later)
        {
            ArgumentNullException.ThrowIfNull(later);
            List<WorkspaceChange> ret = new List<WorkspaceChange>();
            foreach (string path in Files.Keys.Union(later.Files.Keys, StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
            {
                WorkspaceFile? before;
                WorkspaceFile? after;
                Files.TryGetValue(path, out before);
                later.Files.TryGetValue(path, out after);
                if (before != null && after != null && String.Equals(before.Hash, after.Hash, StringComparison.Ordinal) && (before.LinkTarget == null) == (after.LinkTarget == null)) continue;
                ret.Add(new WorkspaceChange
                {
                    Path = path,
                    Kind = before == null ? WorkspaceChangeEnum.Added : after == null ? WorkspaceChangeEnum.Deleted : WorkspaceChangeEnum.Modified,
                    Before = before,
                    After = after
                });
            }
            return ret;
        }
    }
}
