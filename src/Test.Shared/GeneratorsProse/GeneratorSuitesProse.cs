namespace Test.Shared.GeneratorsProse
{
    using System.Collections.Generic;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the generator suites of the prose templates in handoff, summarization, writing and ambiguity.
    /// </summary>
    public static class GeneratorSuitesProse
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                StatedFactTests.Suite(),
                ProseReplyTests.Suite(),
                ProseTellsTests.Suite(),
                ProseSolverTests.Suite(),
                HandoffCarryTests.Suite(),
                ProseStrategyTests.Suite()
            };
        }
    }
}
