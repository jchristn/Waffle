namespace Waffle.Cli.Tui
{
    using TUIKit.Widgets;

    /// <summary>
    /// A screen of the Waffle TUI: a title for the header and a root widget bound to the body region.
    /// </summary>
    public interface ITuiScreen
    {
        /// <summary>
        /// Title shown in the header. Never null.
        /// </summary>
        string Title { get; }

        /// <summary>
        /// Root widget bound to the body region. Never null.
        /// </summary>
        IWidget Root { get; }

        /// <summary>
        /// Called on the UI loop after the screen is shown (also when it is shown again after Back).
        /// </summary>
        void OnShown();

        /// <summary>
        /// Called on the UI loop when the user presses Esc. Return true when the screen handled it (for example by
        /// asking to cancel a run); false lets the shell go back to the previous screen.
        /// </summary>
        /// <returns>True when handled.</returns>
        bool OnBack();
    }
}
