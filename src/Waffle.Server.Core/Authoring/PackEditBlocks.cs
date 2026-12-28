namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <c>editBlock</c> of a pack and its tasks.
    /// </summary>
    public static class PackEditBlocks
    {
        /// <summary>
        /// The pack ships with Waffle.
        /// </summary>
        public const string BuiltIn = "packBuiltIn";

        /// <summary>
        /// The stored text cannot be read as a pack or task.
        /// </summary>
        public const string Unreadable = "packUnreadable";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { BuiltIn, Unreadable }.AsReadOnly();
    }
}
