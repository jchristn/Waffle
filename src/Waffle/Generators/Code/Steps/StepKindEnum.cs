namespace Waffle.Generators.Code.Steps
{
    /// <summary>
    /// The operations of the step language of code.program.
    /// </summary>
    public enum StepKindEnum
    {
        /// <summary>
        /// Keeps the rows that meet a condition.
        /// </summary>
        Keep,

        /// <summary>
        /// Computes a column.
        /// </summary>
        Derive,

        /// <summary>
        /// Sorts the rows.
        /// </summary>
        Sort,

        /// <summary>
        /// Keeps the first rows.
        /// </summary>
        Take,

        /// <summary>
        /// Makes one row per value of a column.
        /// </summary>
        Group,

        /// <summary>
        /// Adds the columns of another table.
        /// </summary>
        Join
    }
}
