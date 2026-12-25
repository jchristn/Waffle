namespace Waffle.Generators.Review
{
    /// <summary>
    /// What a change does with a line.
    /// </summary>
    public enum ReviewLineEnum
    {
        /// <summary>
        /// The line is in the file before and after.
        /// </summary>
        Context,

        /// <summary>
        /// The change adds the line.
        /// </summary>
        Added,

        /// <summary>
        /// The change removes the line.
        /// </summary>
        Removed
    }
}
