namespace Waffle.Cli.Tui.Screens
{
    using System;
    using Waffle.Cli.Tui.Shell;

    /// <summary>
    /// A labelled action in a list of quick actions, with the global shortcut shown next to it.
    /// </summary>
    public class QuickAction
    {
        /// <summary>
        /// Label.
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// The global shortcut, or null.
        /// </summary>
        public string? Keys { get; }

        /// <summary>
        /// The action.
        /// </summary>
        public Action Action { get; }

        /// <summary>
        /// Create a quick action.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <param name="keys">Global shortcut, or null.</param>
        /// <param name="action">Action.</param>
        /// <exception cref="ArgumentNullException">Label or action is null.</exception>
        public QuickAction(string label, string? keys, Action action)
        {
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(action);
            Label = label;
            Keys = keys;
            Action = action;
        }

        /// <summary>
        /// The label with the shortcut, for a list.
        /// </summary>
        /// <returns>Text.</returns>
        public string Display()
        {
            if (String.IsNullOrEmpty(Keys)) return Label;
            return Label.PadRight(18) + ShellCommand.Label(Keys);
        }
    }
}
