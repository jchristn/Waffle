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
        /// <summary>
        /// Every suite that parsed, built-in first, then the folders in order.
        /// </summary>
        public LoadedSuites Suites { get; set; } = new LoadedSuites();

        /// <summary>
        /// Parse and validation errors, as <c>waffle validate</c> prints them (source: path: template: message).
        /// </summary>
        public List<string> Errors { get; set; } = new List<string>();

        /// <summary>
        /// The suite folders, as full paths.
        /// </summary>
        public List<string> Folders { get; set; } = new List<string>();
    }
}
