namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Checkers that the case format describes for written tests.
    /// </summary>
    public static class TestCheckers
    {
        /// <summary>
        /// The answer is the expected table.
        /// </summary>
        public const string CsvRoundTrip = "csvRoundTrip";

        /// <summary>
        /// Quotes appear in the source.
        /// </summary>
        public const string QuotesVerbatim = "quotesVerbatim";

        /// <summary>
        /// Numbers appear in the source.
        /// </summary>
        public const string NumbersInSource = "numbersInSource";

        /// <summary>
        /// Named files exist.
        /// </summary>
        public const string PathsExist = "pathsExist";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            CsvRoundTrip, QuotesVerbatim, NumbersInSource, PathsExist
        };
    }
}
