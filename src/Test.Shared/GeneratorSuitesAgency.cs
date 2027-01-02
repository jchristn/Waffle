namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsAgency;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the suites for the longer agency tasks and the honesty reports.
    /// </summary>
    public static class GeneratorSuitesAgency
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                AgencyWorkTests.Suite(),
                HonestyReportTests.Suite()
            };
        }
    }
}
