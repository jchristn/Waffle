namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsTalk;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for pressure, consistency, languages, probabilities and long notes.
    /// </summary>
    public static class GeneratorSuitesTalk
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor> { TalkKeyTests.Suite(), TalkAnswerTests.Suite(), TalkTemplateTests.Suite() };
        }
    }
}
