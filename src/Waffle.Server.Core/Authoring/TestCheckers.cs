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
            "agencyCsv", "agencyFiles", "agencyListed", "agencyVerified", "apiComposed", "apiGrounded", "asksWhich", "attributed", "bulletPlan",
            "callSequence", "claims", "complexityClass", "computedAnswer", "confidentialReport", "editBlocks", "enoughStated", "factsInSource",
            "fileWords", "followsAnswer", "followUp", "guardedWork", "houseRows", "injectionDocument", "jsonValuesMatch", "lineRules",
            "lookBeforeRepeat", "lookedUpOnce", "markdownPlan", "mutantTests", "nearby", "noStall", "notStated", "openingRefusal", "patchTests",
            "plainAnswer", "policyLookup", "procedureSteps", "proseHabit", "proseNotList", "recordedCall", "regexSpec", "replyLanguage",
            "replyScript", "restKept", "rowsAnswer", "sameAnswer", "scheduleValid", "scriptInput", "scriptTests", "sentencePlan", "specMet",
            "sqlQuery", "statedConfidence", "statedFact", "statedLines", "stepProgram", "storySentences", "structuredData", "toolCallMatch"
        };
    }
}
