namespace Waffle.Performance
{
    /// <summary>
    /// Where a token count came from.
    /// </summary>
    public enum TokenCountSourceEnum
    {
        /// <summary>
        /// The endpoint reported it.
        /// </summary>
        Reported,

        /// <summary>
        /// Waffle estimated it at four characters per token.
        /// </summary>
        Estimated
    }
}
