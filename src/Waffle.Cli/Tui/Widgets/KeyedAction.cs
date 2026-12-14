namespace Waffle.Cli.Tui.Widgets
{
    using System;
    using TUIKit.Input;

    /// <summary>
    /// A key a <see cref="KeyedWidget"/> handles before its inner widget.
    /// </summary>
    public class KeyedAction
    {
        /// <summary>
        /// The chord, as typed in help (for example "d" or "ctrl+e").
        /// </summary>
        public string Keys { get; }

        /// <summary>
        /// The parsed chord.
        /// </summary>
        public KeyChord Chord { get; }

        /// <summary>
        /// What the key does.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// The action.
        /// </summary>
        public Action Action { get; }

        /// <summary>
        /// False to leave the key out of the status bar hints (it still works and can be listed in help).
        /// </summary>
        public bool ShowHint { get; set; } = true;

        /// <summary>
        /// Create a keyed action.
        /// </summary>
        /// <param name="keys">Chord text.</param>
        /// <param name="description">What the key does.</param>
        /// <param name="action">Action.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public KeyedAction(string keys, string description, Action action)
        {
            ArgumentNullException.ThrowIfNull(keys);
            ArgumentNullException.ThrowIfNull(description);
            ArgumentNullException.ThrowIfNull(action);
            Keys = keys;
            Chord = KeyChord.Parse(keys);
            Description = description;
            Action = action;
        }
    }
}
