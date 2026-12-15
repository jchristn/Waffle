namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsMixed;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the generator suites of the grounding, writing, summarization, calibration and ambiguity
    /// dimensions.
    /// </summary>
    public static class GeneratorSuitesMixed
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                MixedGeneratorTests.Suite(),
                MixedCheckerTests.Suite(),
                MixedFlawTests.Suite(),
                RefusalGeneratorTests.Suite(),
                SourceConflictTests.Suite()
            };
        }
    }
}
