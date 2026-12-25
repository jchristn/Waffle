namespace Waffle.Workspaces
{
    /// <summary>
    /// One file that differs between two snapshots.
    /// </summary>
    public class WorkspaceChange
    {
        private string _Path = "";
        private WorkspaceChangeEnum _Kind = WorkspaceChangeEnum.Added;

        /// <summary>
        /// Path inside the workspace. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = Guard.NotNull(value); }
        }

        /// <summary>
        /// What happened to the file.
        /// </summary>
        public WorkspaceChangeEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// The file before, or null when it was added.
        /// </summary>
        public WorkspaceFile? Before { get; set; }

        /// <summary>
        /// The file after, or null when it was deleted.
        /// </summary>
        public WorkspaceFile? After { get; set; }
    }
}
