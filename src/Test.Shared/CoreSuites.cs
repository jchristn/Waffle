namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Compat;
    using Test.Shared.Configuration;
    using Test.Shared.Core;
    using Test.Shared.Fixes;
    using Test.Shared.Hosting;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Ranking;
    using Test.Shared.Subjects;
    using Test.Shared.Telemetry;
    using Test.Shared.Runs;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the core library suites: catalog, hashing, suites, generators, tool loop, library, provenance,
    /// known-flaw models and source guards.
    /// </summary>
    public static class CoreSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                CatalogTests.Suite(),
                RankingStatisticsTests.Suite(),
                ModelRankerTests.Suite(),
                TestQualityTests.Suite(),
                HashingTests.Suite(),
                SuiteValidationTests.Suite(),
                SuiteFieldTests.Suite(),
                OwnCaseTests.Suite(),
                OwnCaseCopyTests.Suite(),
                SuiteChangesTests.Suite(),
                SuitePhraseTests.Suite(),
                FixedReplyTests.Suite(),
                CaseTargetTests.Suite(),
                GeneratorDeterminismTests.Suite(),
                ToolLoopTests.Suite(),
                ToolActionTests.Suite(),
                LibraryTests.Suite(),
                ProvenanceTests.Suite(),
                KnownFlawTests.Suite(),
                CiGateTests.Suite(),
                UserTestingLibTests.Suite(),
                SourceGuardTests.Suite(),
                TestHostTests.Suite(),
                HostileInputTests.Suite(),
                CompatTests.Suite(),
                GuardTests.Suite(),
                RunProfileTests.Suite(),
                RunSettingsTests.Suite(),
                RunLimitsTests.Suite(),
                BudgetTests.Suite(),
                BudgetWaitTests.Suite(),
                JudgeVoteTests.Suite(),
                JudgeUsageTests.Suite(),
                JudgeLimitTests.Suite(),
                ReportMessageTests.Suite(),
                ReplayTests.Suite(),
                JournalTests.Suite(),
                ContextWindowRunTests.Suite(),
                ReportSettingsTests.Suite(),
                LimiterTests.Suite(),
                LimiterScopeTests.Suite(),
                RequestContextTests.Suite(),
                HostSurfaceTests.Suite(),
                StreamingTests.Suite(),
                ReasoningTests.Suite(),
                SandboxLinkTests.Suite(),
                PerformanceMathTests.Suite(),
                PerformanceTests.Suite(),
                PerformanceStopTests.Suite(),
                PerformanceTimingTests.Suite(),
                ContextDiscoveryTests.Suite(),
                WorkspaceTests.Suite(),
                PackFormatTests.Suite(),
                PackGraderTests.Suite(),
                PackRunTests.Suite(),
                UnavailableTests.Suite(),
                PackExtensionTests.Suite(),
                WorkspacePartTests.Suite(),
                TelemetryCatalogTests.Suite(),
                TelemetryRecorderTests.Suite(),
                TelemetryDeliveryTests.Suite(),
                TelemetryRedactionTests.Suite(),
                TelemetryMappingTests.Suite(),
                TelemetryDiagnosticsTests.Suite(),
                TelemetryRunTests.Suite(),
                TrialTimesTests.Suite(),
                HostTelemetryTests.Suite(),
                RunStepTests.Suite(),
                TelemetryVolumeTests.Suite()
            };
        }
    }
}
