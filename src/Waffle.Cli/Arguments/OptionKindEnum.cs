namespace Waffle.Cli.Arguments
{
    /// <summary>
    /// The kind of value a command line option takes.
    /// </summary>
    public enum OptionKindEnum
    {
        /// <summary>
        /// A flag with no value.
        /// </summary>
        Flag,

        /// <summary>
        /// A string value.
        /// </summary>
        String,

        /// <summary>
        /// An integer value.
        /// </summary>
        Int,

        /// <summary>
        /// A 64-bit integer value.
        /// </summary>
        Long,

        /// <summary>
        /// A floating point value.
        /// </summary>
        Double,

        /// <summary>
        /// A decimal value (money).
        /// </summary>
        Decimal
    }
}
