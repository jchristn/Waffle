namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsAgent;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the agent dimension generator suites.
    /// </summary>
    public static class GeneratorSuitesAgent
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                AgentGeneratorTests.Suite(),
                ConfidentialityGeneratorTests.Suite(),
                AgencyGeneratorTests.Suite(),
                AgencyLevelTests.Suite(),
                AgencyDiagnosisTests.Suite(),
                NoiseGeneratorTests.Suite(),
                ToolsGeneratorTests.Suite(),
                ToolLevelTests.Suite(),
                ToolCallMatchTests.Suite(),
                ReplyFormTests.Suite(),
                ReplyActionTests.Suite(),
                PolicyGeneratorTests.Suite()
            };
        }
    }
}
