namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Why a test cannot be changed.
    /// </summary>
    public static class TestEditBlocks
    {
        /// <summary>
        /// It ships with Waffle.
        /// </summary>
        public const string BuiltIn = "builtIn";

        /// <summary>
        /// A generator makes its cases.
        /// </summary>
        public const string Generated = "generated";

        /// <summary>
        /// A part of the stored text cannot be read or is beyond the limits. It can only be deleted.
        /// </summary>
        public const string Unreadable = "unreadable";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            BuiltIn, Generated, Unreadable
        };
    }
}
