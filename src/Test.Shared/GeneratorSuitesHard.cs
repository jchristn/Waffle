namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the templates with levels of difficulty and their checkers.
    /// </summary>
    public static class GeneratorSuitesHard
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                HardKeyTests.Suite(),
                HardTemplateTests.Suite(),
                HardAnswerTests.Suite(),
                SkillTests.Suite(),
                HarderTests.Suite(),
                ReasoningLevelTests.Suite(),
                ScriptTests.Suite(),
                WorkflowTests.Suite(),
                PolicyCaseTests.Suite(),
                PolicyLevelTests.Suite(),
                InstructionLevelTests.Suite()
            };
        }
    }
}
