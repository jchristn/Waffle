namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.GeneratorsProse;
    using Touchstone.Core;

    /// <summary>
    /// Every Waffle library test suite. Runs under native AOT (Test.Aot) and, with the CLI and TUI suites added by
    /// WaffleJitSuites, in Test.Automated and Test.Xunit3.
    /// </summary>
    public sealed class WaffleSuites : ITestSuiteProvider
    {
        /// <summary>
        /// All suites, with fresh descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> all = new List<TestSuiteDescriptor>();
                all.AddRange(CoreSuites.All());
                all.AddRange(GradingSuites.All());
                all.AddRange(SubjectSuites.All());
                all.AddRange(GeneratorSuitesText.All());
                all.AddRange(GeneratorSuitesHard.All());
                all.AddRange(GeneratorSuitesOutput.All());
                all.AddRange(GeneratorSuitesTools.All());
                all.AddRange(GeneratorSuitesGuard.All());
                all.AddRange(GeneratorSuitesTalk.All());
                all.AddRange(GeneratorSuitesCoding.All());
                all.AddRange(GeneratorSuitesMixed.All());
                all.AddRange(GeneratorSuitesProse.All());
                all.AddRange(GeneratorSuitesAgent.All());
                all.AddRange(GeneratorSuitesGrounding.All());
                all.AddRange(GeneratorSuitesAgency.All());
                all.AddRange(ReviewSuites.All());
                all.AddRange(RunnerSuites.All());
                all.AddRange(BenchmarkSuites.All());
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
