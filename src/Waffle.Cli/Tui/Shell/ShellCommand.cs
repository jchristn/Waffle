namespace Waffle.Cli.Tui.Shell
{
    using System;

    /// <summary>
    /// A command of the TUI. One list of commands feeds the menu bar, the command palette, the key help and the key
    /// bindings, so they never disagree.
    /// </summary>
    public class ShellCommand
    {
        /// <summary>
        /// Unique id, for example "go.reports".
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Title shown in menus and the palette, for example "Reports".
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Menu the command is listed under (File, Evaluate, Results, Catalog, View, Help), or null for palette only.
        /// </summary>
        public string? Menu { get; }

        /// <summary>
        /// Key binding in TUIKit syntax ("ctrl+n", "g r", "f5"), or null.
        /// </summary>
        public string? Keys { get; }

        /// <summary>
        /// The action. Runs on the UI thread.
        /// </summary>
        public Action Action { get; }

        /// <summary>
        /// When it returns false the command is shown disabled and does nothing. Null means always enabled.
        /// </summary>
        public Func<bool>? Enabled { get; set; } = null;

        /// <summary>
        /// Leave the command out of the palette, for menu entries that only open a route (the palette lists every route
        /// as "Go to ...").
        /// </summary>
        public bool HideFromPalette { get; set; } = false;

        /// <summary>
        /// Create a command.
        /// </summary>
        /// <param name="id">Unique id.</param>
        /// <param name="title">Title.</param>
        /// <param name="menu">Menu, or null for palette only.</param>
        /// <param name="keys">Key binding, or null.</param>
        /// <param name="action">Action.</param>
        public ShellCommand(string id, string title, string? menu, string? keys, Action action)
        {
            ArgumentException.ThrowIfNullOrEmpty(id);
            ArgumentException.ThrowIfNullOrEmpty(title);
            ArgumentNullException.ThrowIfNull(action);
            Id = id;
            Title = title;
            Menu = menu;
            Keys = keys;
            Action = action;
        }

        /// <summary>
        /// True when the command can run now.
        /// </summary>
        public bool IsEnabled
        {
            get { return Enabled == null || Enabled(); }
        }

        /// <summary>
        /// Keys as shown to people: "Ctrl+N", "g r", "F5".
        /// </summary>
        public string KeysLabel
        {
            get { return Label(Keys); }
        }

        /// <summary>
        /// Format a TUIKit key binding for display.
        /// </summary>
        /// <param name="keys">Binding such as "ctrl+shift+k" or "g r".</param>
        /// <returns>Display text such as "Ctrl+Shift+K" or "g r"; empty for null.</returns>
        public static string Label(string? keys)
        {
            if (String.IsNullOrEmpty(keys)) return "";
            string[] steps = keys.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int s = 0; s < steps.Length; s++)
            {
                string[] parts = steps[s].Split('+');
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i];
                    if (p.Length == 1 && i < parts.Length - 1) continue;
                    if (p.Length == 1) { parts[i] = parts.Length > 1 ? p.ToUpperInvariant() : p; continue; }
                    if (p.Equals("pgup", StringComparison.OrdinalIgnoreCase)) { parts[i] = "PgUp"; continue; }
                    if (p.Equals("pgdn", StringComparison.OrdinalIgnoreCase)) { parts[i] = "PgDn"; continue; }
                    parts[i] = Char.ToUpperInvariant(p[0]) + p.Substring(1);
                }
                steps[s] = String.Join("+", parts);
            }
            return String.Join(" ", steps);
        }
    }
}
