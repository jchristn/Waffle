namespace Test.Shared
{
    using System.Collections.Generic;
    using Touchstone.Core;

    /// <summary>
    /// Every Waffle suite: the library suites plus the CLI and TUI suites, which run only under JIT because the CLI is
    /// an executable. Consumed by Test.Automated and Test.Xunit3.
    /// </summary>
    public sealed class WaffleJitSuites : ITestSuiteProvider
    {
        /// <summary>
        /// All suites, with fresh descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> all = new List<TestSuiteDescriptor>(WaffleSuites.All);
                all.AddRange(CliSuites.All());
                all.AddRange(TuiSuites.All());
                return all;
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<TestSuiteDescriptor> Suites
        {
            get { return All; }
        }
    }
}
