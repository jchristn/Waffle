namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the text-dimension generators and checkers (reasoning, output, instructions,
    /// context, code).
    /// </summary>
    public static class GeneratorSuitesText
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                TextCheckerTests.Suite(),
                KeyRecomputationTests.Suite(),
                ReplyTests.Suite(),
                TextGeneratorTests.Suite(),
                TextFlawTests.Suite(),
                CodeGeneratorTests.Suite(),
                CodeTaskTests.Suite(),
                CodeRepairTests.Suite(),
                CodeKeyTests.Suite(),
                CodeEditingTests.Suite(),
                CodeProgrammingTests.Suite(),
                TemporalGeneratorTests.Suite(),
                LanguageGeneratorTests.Suite()
            };
        }
    }
}
