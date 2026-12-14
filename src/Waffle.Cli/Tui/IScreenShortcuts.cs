namespace Waffle.Cli.Tui
{
    using TUIKit.Input;

    /// <summary>
    /// A screen with shortcuts that work from any of its panes, before the focused widget sees the key. Use it only
    /// for Ctrl or function-key chords, so typing is never taken.
    /// </summary>
    public interface IScreenShortcuts
    {
        /// <summary>
        /// Handle a key before the focused widget.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <returns>True when handled.</returns>
        bool HandleShortcut(KeyEvent key);
    }
}
