namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Results of a check in a trial of a test.
    /// </summary>
    public static class TestResults
    {
        /// <summary>
        /// It passed.
        /// </summary>
        public const string Passed = "passed";

        /// <summary>
        /// It failed.
        /// </summary>
        public const string Failed = "failed";

        /// <summary>
        /// It could not be graded without a judge, or at all.
        /// </summary>
        public const string NotGraded = "notGraded";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Passed, Failed, NotGraded
        };
    }
}
