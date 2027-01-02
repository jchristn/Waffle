namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsCoding;
    using Test.Shared.Review;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the code and review templates that version 0.2.0 added late: queries, security, tests,
    /// types, asynchronous code, logs and repairs of a reviewed change.
    /// </summary>
    public static class GeneratorSuitesCoding
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                SqlSandboxTests.Suite(),
                SqlTests.Suite(),
                SecurityTests.Suite(),
                CodeTestsTests.Suite(),
                AsyncTests.Suite(),
                TypesTests.Suite(),
                LogsTests.Suite(),
                ReviewFixTests.Suite(),
                LabeledReviewTests.Suite()
            };
        }
    }
}
