namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Server.Support;
    using Touchstone.Core;

    /// <summary>
    /// Every server suite. Suites that need a database exist once for each database.
    /// </summary>
    public static class ServerSuites
    {
        /// <summary>
        /// All suites, with fresh descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                List<TestSuiteDescriptor> ret = new List<TestSuiteDescriptor> { SecurityTests.Suite(), SettingsTests.Suite(), PartsTests.Suite(), ServerGuardTests.Suite(), CodeListTests.Suite(), TelemetryTests.Suite(), GrafanaTests.Suite(), DeploymentTests.Suite(), DocumentTests.Suite(), SettingsDocumentTests.Suite(), DefaultsTests.Suite(), StartTests.Suite(), RequestTests.Suite(), TestEditorTests.Suite(), PackEditorTests.Suite(), LogTests.Files() };
                foreach (TestDatabaseEnum kind in new TestDatabaseEnum[] { TestDatabaseEnum.Sqlite, TestDatabaseEnum.Postgresql })
                {
                    ret.Add(DatabaseTests.Suite(kind));
                    ret.Add(IdentityApiTests.Suite(kind));
                    ret.Add(TenantApiTests.Suite(kind));
                    ret.Add(AccessApiTests.Suite(kind));
                    ret.Add(LogTests.Suite(kind));
                    ret.Add(LiveTests.Suite(kind));
                    ret.Add(SecretKeyTests.Suite(kind));
                    ret.Add(ResourceApiTests.Suite(kind));
                    ret.Add(TestEditorApiTests.Suite(kind));
                    ret.Add(TestCasesApiTests.Suite(kind));
                    ret.Add(TestRunnerApiTests.Suite(kind));
                    ret.Add(PackEditorApiTests.Suite(kind));
                    ret.Add(RunApiTests.Suite(kind));
                    ret.Add(ExecutorApiTests.Suite(kind));
                    ret.Add(LiveScoreApiTests.Suite(kind));
                    ret.Add(PerformanceApiTests.Suite(kind));
                    ret.Add(ResultApiTests.Suite(kind));
                    ret.Add(EventApiTests.Suite(kind));
                    ret.Add(McpToolTests.Suite(kind));
                    ret.Add(McpManageTests.Suite(kind));
                    ret.Add(McpApiTests.Suite(kind));
                    ret.Add(TraceApiTests.Suite(kind));
                    ret.Add(RunnerApiTests.Suite(kind));
                    ret.Add(RunnerLinkApiTests.Suite(kind));
                    ret.Add(RunnerRunApiTests.Suite(kind));
                    ret.Add(RunnerTraceApiTests.Suite(kind));
                    ret.Add(RunNumbersApiTests.Suite(kind));
                    ret.Add(RunnerPackApiTests.Suite(kind));
                    ret.Add(RunnerResumeApiTests.Suite(kind));
                    ret.Add(RunnerOfferApiTests.Suite(kind));
                }
                return ret;
            }
        }

        /// <summary>
        /// A test case.
        /// </summary>
        /// <param name="suite">Suite id.</param>
        /// <param name="id">Case id.</param>
        /// <param name="name">What it proves.</param>
        /// <param name="run">Test.</param>
        /// <param name="skip">Reason to skip it, or null.</param>
        /// <returns>Case.</returns>
        internal static TestCaseDescriptor Case(string suite, string id, string name, Func<CancellationToken, Task> run, string? skip = null)
        {
            return new TestCaseDescriptor(suite, id, name, run, null, skip);
        }

        /// <summary>
        /// Why suites for a database cannot run here.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Reason or null.</returns>
        internal static string? Skip(TestDatabaseEnum kind)
        {
            return kind == TestDatabaseEnum.Postgresql ? PostgresContainer.SkipReason : null;
        }
    }
}
