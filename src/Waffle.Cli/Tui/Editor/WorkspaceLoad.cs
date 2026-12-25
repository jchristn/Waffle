namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using Waffle.Suites;

    /// <summary>
    /// The built-in suites and the suite folders, loaded without stopping at the first error, so a folder with a broken
    /// file can still be browsed and fixed.
    /// </summary>
    public class WorkspaceLoad
    {
        private LoadedSuites _Suites = new LoadedSuites();
        private List<string> _Errors = new List<string>();
        private List<string> _Folders = new List<string>();

        /// <summary>
        /// Every suite that parsed, built-in first, then the folders in order.
        /// Not null.
        /// </summary>
        public LoadedSuites Suites
        {
            get { return _Suites; }
            set { _Suites = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Parse and validation errors, as <c>waffle validate</c> prints them (source: path: template: message).
        /// Not null, and without null items.
        /// </summary>
        public List<string> Errors
        {
            get { return _Errors; }
            set { _Errors = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// The suite folders, as full paths.
        /// Not null, and without null items.
        /// </summary>
        public List<string> Folders
        {
            get { return _Folders; }
            set { _Folders = CliGuard.NoNulls(value); }
        }
    }
}
