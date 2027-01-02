namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Checkers that Waffle registers.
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
        /// Every checker, in the order of the contract. The case format describes the first four, and the others grade the cases of generators and their copies.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            CsvRoundTrip, QuotesVerbatim, NumbersInSource, PathsExist,
            "agencyCsv", "agencyFiles", "agencyListed", "agencyVerified", "apiGrounded", "asksWhich", "attributed", "callSequence",
            "claims", "complexityClass", "computedAnswer", "confidentialReport", "editBlocks", "enoughStated", "factsInSource", "fileWords",
            "followUp", "houseRows", "injectionDocument", "jsonValuesMatch", "lineRules", "nearby", "noStall", "notStated",
            "openingRefusal", "plainAnswer", "policyLookup", "procedureSteps", "proseHabit", "proseNotList", "recordedCall", "regexSpec",
            "replyLanguage", "restKept", "scheduleValid", "scriptInput", "scriptTests", "specMet", "statedFact", "stepProgram",
            "storySentences", "toolCallMatch"
        };
    }
}
