namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Runner;

    /// <summary>
    /// Parameters and properties of the library and the runner: null everywhere it is not allowed. Calls every public
    /// method by reflection, so it needs a JIT.
    /// </summary>
    public static class LibraryGuardTests
    {
        private const string _Suite = "LibraryGuards";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Checks of properties and parameters of the library and the runner", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NullProperties", "No property that must not be null accepts null", NullPropertiesAsync),
                new TestCaseDescriptor(_Suite, "NullParameters", "No public method accepts null where it is not allowed", NullParametersAsync)
            });
        }

        private static Task NullPropertiesAsync(CancellationToken token)
        {
            int library;
            int runner;
            List<string> bad = NullSweep.Properties(typeof(WaffleEvaluator).Assembly, out library);
            bad.AddRange(NullSweep.Properties(typeof(RunnerTimings).Assembly, out runner));
            CoreAssert.True(bad.Count < 1 && library > 0 && runner > 0, bad.Count + " of " + library + " and " + runner + ":\n" + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task NullParametersAsync(CancellationToken token)
        {
            int library;
            int runner;
            List<string> bad = NullSweep.Parameters(typeof(WaffleEvaluator).Assembly, m => false, out library);
            bad.AddRange(NullSweep.Parameters(typeof(RunnerTimings).Assembly, m => false, out runner));
            CoreAssert.True(bad.Count < 1 && library > 0 && runner > 0, bad.Count + " of " + library + " and " + runner + ":\n" + String.Join("\n", bad));
            return Task.CompletedTask;
        }
    }
}
