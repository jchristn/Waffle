namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Why a case cannot become a written test.
    /// </summary>
    public static class TestCopyBlocks
    {
        /// <summary>
        /// The case has several conversations.
        /// </summary>
        public const string SeveralSessions = "severalSessions";

        /// <summary>
        /// Its tools change the simulated files by rules.
        /// </summary>
        public const string ToolActions = "toolActions";

        /// <summary>
        /// A correct run calls tools in a test with several turns.
        /// </summary>
        public const string ToolCallsInTurns = "toolCallsInTurns";

        /// <summary>
        /// It allows more rounds of tool calls than a written test.
        /// </summary>
        public const string ToolIterations = "toolIterations";

        /// <summary>
        /// It is beyond the limits of a written test.
        /// </summary>
        public const string TooLarge = "tooLarge";

        /// <summary>
        /// The correct answer does not pass the checks of the copy.
        /// </summary>
        public const string SelfTestFails = "selfTestFails";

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
            SeveralSessions, ToolActions, ToolCallsInTurns, ToolIterations, TooLarge, SelfTestFails, NoCase, Unreadable
        };
    }
}
