namespace Waffle.Cli.Tui
{
    using System.Collections.Generic;

    /// <summary>
    /// A screen that lists its own keys for the help overlay.
    /// </summary>
    public interface IScreenKeys
    {
        /// <summary>
        /// The screen's keys and what they do, for example ("d", "Delete the selected report").
        /// </summary>
        /// <returns>Key and description pairs, in display order.</returns>
        List<KeyValuePair<string, string>> ScreenKeys();
    }
}
