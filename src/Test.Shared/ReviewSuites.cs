namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Review;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites of the review dimension: grader, matching, generators and flawed models.
    /// </summary>
    public static class ReviewSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                ReviewGraderTests.Suite(),
                ReviewMatchingTests.Suite(),
                ReviewGeneratorTests.Suite(),
                ReviewLinkedTests.Suite(),
                ReviewDimensionTests.Suite()
            };
        }
    }
}
