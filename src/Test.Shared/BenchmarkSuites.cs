namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Benchmarks;
    using Touchstone.Core;

    /// <summary>
    /// Suites of the public benchmarks.
    /// </summary>
    public static class BenchmarkSuites
    {
        /// <summary>
        /// All suites of this area.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                BenchmarkScoringTests.Suite(),
                BenchmarkSetTests.Suite(),
                BenchmarkAgreementTests.Suite(),
                BenchmarkRunTests.Suite()
            };
        }
    }
}
