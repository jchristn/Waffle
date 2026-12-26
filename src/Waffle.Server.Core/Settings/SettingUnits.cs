namespace Waffle.Server.Core.Settings
{
    using System.Collections.Generic;

    /// <summary>
    /// Units of the numbers in the settings. A stored value is always a whole number of its unit.
    /// </summary>
    public static class SettingUnits
    {
        /// <summary>
        /// Bytes.
        /// </summary>
        public const string Bytes = "bytes";

        /// <summary>
        /// Hundredths of a whole.
        /// </summary>
        public const string Percent = "percent";

        /// <summary>
        /// Seconds.
        /// </summary>
        public const string Seconds = "seconds";

        /// <summary>
        /// Minutes.
        /// </summary>
        public const string Minutes = "minutes";

        /// <summary>
        /// Hours.
        /// </summary>
        public const string Hours = "hours";

        /// <summary>
        /// Days.
        /// </summary>
        public const string Days = "days";

        /// <summary>
        /// Every unit.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { Bytes, Percent, Seconds, Minutes, Hours, Days };
    }
}
