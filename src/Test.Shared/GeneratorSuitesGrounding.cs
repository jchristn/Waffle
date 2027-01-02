namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsGrounding;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the grounding templates with levels and their checkers.
    /// </summary>
    public static class GeneratorSuitesGrounding
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                GroundKeyTests.Suite(),
                GroundAnswerTests.Suite(),
                GroundTemplateTests.Suite()
            };
        }
    }
}
