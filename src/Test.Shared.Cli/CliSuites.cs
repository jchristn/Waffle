namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Cli;
    using Test.Shared.Docs;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the CLI test suites.
    /// </summary>
    public static class CliSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                CliArgumentsTests.Suite(),
                CliOutputTests.Suite(),
                CliExitCodesTests.Suite(),
                CliProfileTests.Suite(),
                CliUserTestingTests.Suite(),
                CliOwnCaseTests.Suite(),
                CliPerfTests.Suite(),
                CliBenchmarkTests.Suite(),
                CliPackTests.Suite(),
                CliProfileStepTests.Suite(),
                CliJournalTests.Suite(),
                CliTargetsTests.Suite(),
                CliProcessTests.Suite(),
                CliGuardTests.Suite(),
                LibraryGuardTests.Suite(),
                CliTraceTests.Suite(),
                SafeFileTests.Suite(),
                CliTelemetryTests.Suite(),
                CliRunSettingsTests.Suite(),
                CliRunnerTests.Suite(),
                DocumentTests.Suite()
            };
        }
    }
}
