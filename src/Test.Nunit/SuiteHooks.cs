namespace Test.Nunit
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Touchstone.Core;

    /// <summary>
    /// Runs the setup of a suite before its first case and its teardown after its last one. Cases must come suite by suite, one at a time.
    /// </summary>
    internal sealed class SuiteHooks
    {
        private readonly Dictionary<string, TestSuiteDescriptor> _Suites;
        private TestSuiteDescriptor? _Current = null;
        private Exception? _SetupFailure = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="suites">All suites.</param>
        public SuiteHooks(IReadOnlyList<TestSuiteDescriptor> suites)
        {
            ArgumentNullException.ThrowIfNull(suites);
            _Suites = suites.ToDictionary(s => s.SuiteId, StringComparer.Ordinal);
        }

        /// <summary>
        /// Make the suite of a case the current one.
        /// </summary>
        /// <param name="testCase">The case that runs next.</param>
        /// <param name="token">Cancellation.</param>
        /// <returns>A task that completes when the suite is set up.</returns>
        public async Task EnterAsync(TestCaseDescriptor testCase, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(testCase);
            if (_Current?.SuiteId != testCase.SuiteId)
            {
                await LeaveAsync().ConfigureAwait(false);
                _Current = _Suites[testCase.SuiteId];
                try
                {
                    if (_Current.BeforeSuiteAsync != null) await _Current.BeforeSuiteAsync(token).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    // Every case of the suite fails with it, and the setup is not tried again for each.
                    _SetupFailure = e;
                }
            }
            if (_SetupFailure != null) throw new InvalidOperationException("The setup of the suite " + testCase.SuiteId + " failed: " + _SetupFailure.Message, _SetupFailure);
        }

        /// <summary>
        /// Tear down the current suite, if there is one.
        /// </summary>
        /// <returns>A task that completes when the teardown is done.</returns>
        public async Task LeaveAsync()
        {
            TestSuiteDescriptor? suite = _Current;
            _Current = null;
            _SetupFailure = null;
            if (suite?.AfterSuiteAsync == null) return;
            try
            {
                await suite.AfterSuiteAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                throw new InvalidOperationException("The teardown of the suite " + suite.SuiteId + " failed: " + e.Message, e);
            }
        }
    }
}
