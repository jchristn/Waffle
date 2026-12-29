namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// How a changed test differs from the original.
    /// </summary>
    public static class TestDifferences
    {
        /// <summary>
        /// Runs do not use the test.
        /// </summary>
        public const string Off = "off";

        /// <summary>
        /// Only its written cases run.
        /// </summary>
        public const string CasesOnly = "casesOnly";

        /// <summary>
        /// The description differs.
        /// </summary>
        public const string Description = "description";

        /// <summary>
        /// A number of its generator differs.
        /// </summary>
        public const string Options = "options";

        /// <summary>
        /// Cases were added.
        /// </summary>
        public const string CasesAdded = "casesAdded";

        /// <summary>
        /// Generated cases were changed.
        /// </summary>
        public const string CasesChanged = "casesChanged";

        /// <summary>
        /// Generated cases are left out.
        /// </summary>
        public const string CasesRemoved = "casesRemoved";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Off, CasesOnly, Description, Options, CasesAdded, CasesChanged, CasesRemoved
        };
    }
}
