namespace Waffle.Generators.Code.Script
{
    /// <summary>
    /// How a block of statements ended.
    /// </summary>
    internal enum ScriptFlowEnum
    {
        /// <summary>
        /// The next statement follows.
        /// </summary>
        Next,

        /// <summary>
        /// A loop is left.
        /// </summary>
        Break,

        /// <summary>
        /// The next round of a loop follows.
        /// </summary>
        Continue,

        /// <summary>
        /// The function returns.
        /// </summary>
        Return
    }
}
