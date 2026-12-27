namespace Waffle.Generators.Code.Script
{
    /// <summary>
    /// Kinds of tokens.
    /// </summary>
    internal enum ScriptTokenEnum
    {
        /// <summary>
        /// Name or keyword.
        /// </summary>
        Word,

        /// <summary>
        /// Whole number or decimal number.
        /// </summary>
        Number,

        /// <summary>
        /// Text in quotes, without them.
        /// </summary>
        Text,

        /// <summary>
        /// Operator or bracket.
        /// </summary>
        Sign,

        /// <summary>
        /// End of a statement line.
        /// </summary>
        Line,

        /// <summary>
        /// Start of a deeper block.
        /// </summary>
        Indent,

        /// <summary>
        /// End of a block.
        /// </summary>
        Dedent,

        /// <summary>
        /// End of the source.
        /// </summary>
        End
    }
}
