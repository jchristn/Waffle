namespace Waffle.Cli.Tui.Shell
{
    using System;

    /// <summary>
    /// A top-level place in the TUI, listed in the sidebar. Opening it creates its root screen; details opened from
    /// there stack on top until Esc.
    /// </summary>
    public class ShellRoute
    {
        /// <summary>
        /// Id, for example "reports".
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Title in the sidebar.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Sidebar section heading, or empty for the top entries.
        /// </summary>
        public string Section { get; }

        /// <summary>
        /// Key binding that opens it, for example "g r", or null.
        /// </summary>
        public string? Keys { get; }

        /// <summary>
        /// Creates the root screen.
        /// </summary>
        public Func<ITuiScreen> Factory { get; }

        /// <summary>
        /// Short text shown at the right of the sidebar entry (for example a run count), or null.
        /// </summary>
        public Func<string?>? Badge { get; set; } = null;

        /// <summary>
        /// Create a route.
        /// </summary>
        /// <param name="id">Id.</param>
        /// <param name="title">Title.</param>
        /// <param name="section">Section heading or empty.</param>
        /// <param name="keys">Key binding or null.</param>
        /// <param name="factory">Creates the root screen.</param>
        public ShellRoute(string id, string title, string? section, string? keys, Func<ITuiScreen> factory)
        {
            ArgumentException.ThrowIfNullOrEmpty(id);
            ArgumentException.ThrowIfNullOrEmpty(title);
            ArgumentNullException.ThrowIfNull(factory);
            Id = id;
            Title = title;
            Section = section ?? "";
            Keys = keys;
            Factory = factory;
        }
    }
}
