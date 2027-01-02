namespace Test.Nunit
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using NUnit.Framework;
    using Test.Shared;
    using Test.Shared.Server;
    using Touchstone.Core;
    using Touchstone.NunitAdapter;

    /// <summary>
    /// Runs each Waffle case, those of the server included, as its own NUnit test.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    public sealed class WaffleNunitTests
    {
        private static readonly IReadOnlyList<TestSuiteDescriptor> _Suites = WaffleJitSuites.All.Concat(ServerSuites.All).ToList();
        private static readonly SuiteHooks _Hooks = new SuiteHooks(_Suites);

        /// <summary>
        /// Tear down the last suite.
        /// </summary>
        /// <returns>A task that completes when the teardown is done.</returns>
        [OneTimeTearDown]
        public Task Finish()
        {
            return _Hooks.LeaveAsync();
        }

        /// <summary>
        /// Execute one case.
        /// </summary>
        /// <param name="testCase">The case.</param>
        /// <returns>A task that completes when the case passes.</returns>
        [Test]
        [TestCaseSource(nameof(Cases))]
        public async Task Run(TestCaseDescriptor testCase)
        {
            await _Hooks.EnterAsync(testCase, TestContext.CurrentContext.CancellationToken).ConfigureAwait(false);
            await TouchstoneNunit.ExecuteAsync(testCase, null, null, TestContext.CurrentContext.CancellationToken).ConfigureAwait(false);
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            return TouchstoneNunitCases.From(_Suites);
        }
    }
}
