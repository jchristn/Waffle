namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Runner;
    using Touchstone.Core;

    /// <summary>
    /// Runner suites.
    /// </summary>
    public static class RunnerSuites
    {
        /// <summary>
        /// All suites of this area.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                RunnerProtocolTests.Suite(),
                RunnerSpoolTests.Suite(),
                RunnerLinkTests.Suite(),
                RunnerPolicyTests.Suite(),
                RunnerEnrollmentTests.Suite(),
                RunnerServiceTests.Suite(),
                RunnerExecutionTests.Suite(),
                RunnerWorkTests.Suite(),
                RunnerContinueTests.Suite(),
                RunnerPerformanceTests.Suite(),
                RunnerSuitePartTests.Suite(),
                RunnerDefenseTests.Suite(),
                RunnerAgentTests.Suite()
            };
        }
    }
}
