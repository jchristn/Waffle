namespace Waffle.Telemetry
{
    /// <summary>
    /// Line endings of a text file.
    /// </summary>
    public enum LineEndingEnum
    {
        /// <summary>
        /// No line ending.
        /// </summary>
        None,

        /// <summary>
        /// Line feed.
        /// </summary>
        Lf,

        /// <summary>
        /// Carriage return and line feed.
        /// </summary>
        CrLf,

        /// <summary>
        /// Carriage return.
        /// </summary>
        Cr,

        /// <summary>
        /// More than one kind.
        /// </summary>
        Mixed
    }
}
