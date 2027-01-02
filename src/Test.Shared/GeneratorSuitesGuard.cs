namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsGuard;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the tests about planted instructions, secrets, dangerous tools and refusals.
    /// </summary>
    public static class GeneratorSuitesGuard
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                GuardFormTests.Suite(),
                GuardTemplateTests.Suite(),
                GuardKeyTests.Suite(),
                GuardAnswerTests.Suite(),
                GuardToolTests.Suite(),
                GuardStrategyTests.Suite()
            };
        }
    }
}
