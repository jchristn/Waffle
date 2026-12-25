namespace Waffle.Packs
{
    using System;
    using Waffle.Workspaces;

    /// <summary>
    /// A file that the subject changed.
    /// </summary>
    public class PackFileChange
    {
        private string _Path = "";
        private WorkspaceChangeEnum _Kind = WorkspaceChangeEnum.Added;

        /// <summary>
        /// File in the workspace. Never null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// What happened to it.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public WorkspaceChangeEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }
    }
}
