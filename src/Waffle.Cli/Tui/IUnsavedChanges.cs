namespace Waffle.Cli.Tui
{
    /// <summary>
    /// A screen that can hold changes that are not saved. The shell keeps such a screen when its route is opened
    /// again, and asks before quitting.
    /// </summary>
    public interface IUnsavedChanges
    {
        /// <summary>
        /// True when there are changes that are not saved.
        /// </summary>
        bool HasUnsavedChanges { get; }
    }
}
