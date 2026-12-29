namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Why a case cannot become a written test.
    /// </summary>
    public static class TestCopyBlocks
    {
        /// <summary>
        /// It is beyond the limits of a written test.
        /// </summary>
        public const string TooLarge = "tooLarge";

        /// <summary>
        /// No such case can be made.
        /// </summary>
        public const string NoCase = "noCase";

        /// <summary>
        /// The stored text cannot be read.
        /// </summary>
        public const string Unreadable = "unreadable";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            TooLarge, NoCase, Unreadable
        };
    }
}
