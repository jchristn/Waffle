namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <c>warnings</c> of a tried test.
    /// </summary>
    public static class TestWarnings
    {
        /// <summary>
        /// No text uses the value. Parameter: <c>name</c>.
        /// </summary>
        public const string ParameterUnused = "testParameterUnused";

        /// <summary>
        /// Every case is the same, so more cases do not make the score surer.
        /// </summary>
        public const string NothingVaries = "testNothingVaries";

        /// <summary>
        /// The prompt and its other wordings are not used, because there are turns.
        /// </summary>
        public const string PromptUnused = "testPromptUnused";

        /// <summary>
        /// The correct answer or the tool calls of the test are not used, because each turn has its own.
        /// </summary>
        public const string ReferenceUnused = "testReferenceUnused";

        /// <summary>
        /// There is no correct answer. Parameter: <c>turn</c>, from 0.
        /// </summary>
        public const string ReferenceEmpty = "testReferenceEmpty";

        /// <summary>
        /// A tool is named that the model does not get. Parameter: <c>tool</c>.
        /// </summary>
        public const string ToolNotOffered = "testToolNotOffered";

        /// <summary>
        /// Only a judge can decide this check, so it was not tried. Parameter: <c>check</c>.
        /// </summary>
        public const string JudgeNeeded = "testJudgeNeeded";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            ParameterUnused, NothingVaries, PromptUnused, ReferenceUnused, ReferenceEmpty, ToolNotOffered, JudgeNeeded
        };
    }
}
